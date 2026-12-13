using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》V3.1 统一总卷局部类：原生实现「行囊」「神通」「游记（影神图 · 任务志 · 舆图影集）」三大完整 3A 页签。
    /// - 零旧 OnGUI 黑框弹窗，全线接入 48 张 Sanctum 写实装备/丹药图标、6 张水墨神通意境画卷与 13/13 宋代工笔水墨《影神图》立绘；
    /// - [B] 行囊 / [V] 神通 / [K] 影神图 / [L] 任务志 全部无缝直达对应页签。
    /// </summary>
    public sealed partial class NineHeavenUnifiedHubUI
    {
        // ═════════════════════════════════════════════════════════════════
        //  1. 行囊页状态与控件
        // ═════════════════════════════════════════════════════════════════
        static readonly string[] BagFilterNames = { "全 部", "丹 药", "披 挂", "灵 材" };
        const int BagGridCols = 5;
        const int BagGridRows = 4;
        const int BagGridCells = BagGridCols * BagGridRows;

        int bagFilter;
        int bagPageIndex;
        int selectedBagSlotIdx = -1;
        readonly List<int> filteredBagIndices = new List<int>(32);

        readonly Text[] bagFilterTexts = new Text[4];
        readonly Image[] bagFilterLines = new Image[4];
        Text bagCapTxt;
        Text bagPageTxt;
        readonly Image[] bagCellBgs = new Image[BagGridCells];
        readonly Image[] bagCellRarityBars = new Image[BagGridCells];
        readonly RawImage[] bagCellIcons = new RawImage[BagGridCells];
        readonly Text[] bagCellCounts = new Text[BagGridCells];
        readonly Image[] bagCellSelFrames = new Image[BagGridCells];

        RawImage bagDetailIcon;
        Text bagDetailRarityTxt;
        Text bagDetailNameTxt;
        Text bagDetailStatsTxt;
        Text bagDetailDescTxt;
        Text bagDetailPerkTitleTxt;
        Text bagDetailPerkBodyTxt;
        Button bagPrimaryBtn;
        Text bagPrimaryBtnTxt;
        Button bagSecondaryBtn;
        Text bagSecondaryBtnTxt;

        // ═════════════════════════════════════════════════════════════════
        //  2. 神通页状态与控件（六脉主招 6 · 西游奇术 5 · 如意棍法 3境）
        //     「金缮破墨 · 四境影画」原生 URP 14 HLSL Shader：
        //     每点亮一境，以 0.65s 实时破墨显色 + 熔金裂脉点亮对应象限；4/4 圆满自动落「化境」朱砂大印！
        // ═════════════════════════════════════════════════════════════════
        static readonly string[] SkillSubNames = { "六脉主招 (6)", "西游奇术 (5)", "如意棍法 (3境)" };
        static readonly string[] QuadNumeralGlyphs = { "壹", "贰", "叁", "肆" };

        struct ClassicSkillMeta
        {
            public string saveKey;
            public string seal;
            public string keyLabel;
            public string name;
            public string subtitle;
            public string stats;
            public string desc;
            public string artRes;
            public string caption;
            public string unlockHint;
            public SpellTalentId n0, n1, n2, n3;
        }

        static readonly ClassicSkillMeta[] ClassicAbilities =
        {
            new ClassicSkillMeta
            {
                saveKey = "immobilize", seal = "定", keyLabel = "[Z]", name = "定身法",
                subtitle = "常驻奇术 · [Z] 键控场破招",
                stats = "快捷键 [Z]    ·    基础耗蓝 22    ·    基础冷却 11s    ·    施法距离 14.5m",
                desc = "凝古金符篆定住前方妖邪（小怪 4.0s / 秘境异兽 2.6s / 妖王 1.8s）。定身期间重击可触发「破定碎金」额外真伤。",
                artRes = "UI3A/Mindscape/MS_Classic_Immobilize",
                caption = "「一指金篆落，万邪皆凝息」",
                unlockHint = "随九重天主线灵脉解封，或按 [F8] 演武沙盒即时解封体验。",
                n0 = SpellTalentId.ImmDuration, n1 = SpellTalentId.ImmShatter, n2 = SpellTalentId.ImmQuick, n3 = SpellTalentId.ImmFocus
            },
            new ClassicSkillMeta
            {
                saveKey = "fieryEyes", seal = "妄", keyLabel = "[X]", name = "火眼破妄",
                subtitle = "常驻奇术 · [X] 键勘隐察微",
                stats = "快捷键 [X]    ·    基础耗蓝 14    ·    基础冷却 13s    ·    持续 9.0s",
                desc = "运转老君炉真瞳，显露隐秘石缝、天书残页、导雷法桩与妖魔破绽；点亮「辨煞」「真瞳诛心」后更可增伤蓄势。",
                artRes = "UI3A/Mindscape/MS_Classic_FieryEyes",
                caption = "「炉火炼真瞳，九重无遁形」",
                unlockHint = "随九重天主线灵脉解封，或按 [F8] 演武沙盒即时解封体验。",
                n0 = SpellTalentId.EyeSight, n1 = SpellTalentId.EyeBane, n2 = SpellTalentId.EyeFlow, n3 = SpellTalentId.EyePierce
            },
            new ClassicSkillMeta
            {
                saveKey = "ironBody", seal = "刚", keyLabel = "[T]", name = "铜头铁臂",
                subtitle = "常驻奇术 · [T] 键化铁弹反",
                stats = "快捷键 [T]    ·    基础耗蓝 16    ·    基础冷却 9.0s    ·    弹反窗口 0.65s",
                desc = "瞬息化古铜锻铁之身，完美弹开敌方重击免伤回蓝并触发 2.5s 破防硬直（易伤 1.6×），顺势蓄力反杀。",
                artRes = "UI3A/Mindscape/MS_Classic_IronBody",
                caption = "「金石震响，一架破万钧」",
                unlockHint = "随九重天主线灵脉解封，或按 [F8] 演武沙盒即时解封体验。",
                n0 = SpellTalentId.IronWindow, n1 = SpellTalentId.IronRefund, n2 = SpellTalentId.IronShatter, n3 = SpellTalentId.IronFocus
            },
            new ClassicSkillMeta
            {
                saveKey = "safeCircle", seal = "安", keyLabel = "[H]", name = "安身法",
                subtitle = "常驻奇术 · [H] 键画地护阵",
                stats = "快捷键 [H]    ·    基础耗蓝 20    ·    基础冷却 18s    ·    半径 4.2m · 9.5s",
                desc = "挥金箍棒绕身划地成枯金活炭禁域，圈内持续缓回气血法力并减伤 25%；修成「护灵聚斗」更可在圈内自动蓄满斗意。",
                artRes = "UI3A/Mindscape/MS_Classic_SafeCircle",
                caption = "「画地为牢，香岚护灵台」",
                unlockHint = "随九重天主线灵脉解封，或按 [F8] 演武沙盒即时解封体验。",
                n0 = SpellTalentId.SafeSanctuary, n1 = SpellTalentId.SafeMend, n2 = SpellTalentId.SafeWard, n3 = SpellTalentId.SafeEmber
            },
            new ClassicSkillMeta
            {
                saveKey = "cloudSomersault", seal = "云", keyLabel = "[C]", name = "筋斗御云",
                subtitle = "常驻奇术 · [C] 键纵云越壑",
                stats = "快捷键 [C] 唤云    ·    [Space] 升空    ·    [Shift] 疾掠    ·    空中攻击 落云震地",
                desc = "脚踏昆仑墨玉祥云纵横九重天阙，空中按攻击键可「落云震地」重砸开怪并丝滑切回地面棍法。",
                artRes = "UI3A/Mindscape/MS_Classic_CloudMount",
                caption = "「一纵十万八千里，踏云揽九霄」",
                unlockHint = "随九重天主线灵脉解封，或按 [F8] 开启试飞立即体验。",
                n0 = SpellTalentId.CloudEndure, n1 = SpellTalentId.CloudSwift, n2 = SpellTalentId.CloudSlam, n3 = SpellTalentId.CloudOpener
            }
        };

        struct RuyiStanceMeta
        {
            public int tier;
            public string seal;
            public string name;
            public string subtitle;
            public string stats;
            public string desc;
            public string artRes;
            public string caption;
            public SpellTalentId n0, n1, n2, n3;
        }

        static readonly RuyiStanceMeta[] RuyiStances =
        {
            new RuyiStanceMeta
            {
                tier = 1, seal = "澜", name = "一重 · 微澜展势",
                subtitle = "100 斗意 · 金箍棒伸展 1.32×",
                stats = "蓄势门槛 100 斗意    ·    棒身伸展 1.32×    ·    长按右键蓄力切手",
                desc = "轻击连招与闪身「识破」皆可汇聚如意斗意。迈入微澜境后长按右键迅速突刺破招，修成「瞬澜切手」可高频连发。",
                artRes = "UI3A/Mindscape/MS_Ruyi_Tier1",
                caption = "「初聚斗意，棍影生微澜」",
                n0 = SpellTalentId.RuyiCharge, n1 = SpellTalentId.RuyiDodge, n2 = SpellTalentId.RuyiTier1, n3 = SpellTalentId.RuyiSwiftRelease
            },
            new RuyiStanceMeta
            {
                tier = 2, seal = "涛", name = "二重 · 惊涛旋扫",
                subtitle = "200 斗意 · 金箍棒伸展 1.82×",
                stats = "蓄势门槛 200 斗意    ·    棒身伸展 1.82×    ·    广域旋扫 · 群战削韧",
                desc = "斗意攀至二百入惊涛境，金箍棒化长丈余横扫周身妖邪；修成「卷涛吸元」更可在混战中以战养战回复血蓝。",
                artRes = "UI3A/Mindscape/MS_Ruyi_Tier2",
                caption = "「斗意成涛，长棒扫八方」",
                n0 = SpellTalentId.RuyiSweepRange, n1 = SpellTalentId.RuyiSweepDmg, n2 = SpellTalentId.RuyiSweepPoise, n3 = SpellTalentId.RuyiSweepSustain
            },
            new RuyiStanceMeta
            {
                tier = 3, seal = "霄", name = "三重 · 破霄擎天",
                subtitle = "300 斗意 · 金箍棒伸展 2.40×",
                stats = "蓄势门槛 300 斗意    ·    棒身伸展 2.40×    ·    擎天如意击 · 破防处决",
                desc = "如意斗意盈满三百直入破霄化境，金箍棒暴涨 2.40 倍化擎天巨柱贯地轰落，震跪妖王露出 [G] 处决破绽。",
                artRes = "UI3A/Mindscape/MS_Ruyi_Tier3",
                caption = "「大小随心，一棍裂云霄」",
                n0 = SpellTalentId.RuyiApexDmg, n1 = SpellTalentId.RuyiApexPoise, n2 = SpellTalentId.RuyiExecBonus, n3 = SpellTalentId.RuyiApexEcho
            }
        };

        int skillSubTab;       // 0=六脉主招(6), 1=西游奇术(5), 2=如意棍法(3境)
        int selectedSkillIdx;  // 左侧列表当前选中项
        int selectedNodeSlot;  // 当前选中影画象限（0=壹·根基左下, 1=贰·上支左上, 2=叁·下支右下, 3=肆·化境右上）

        readonly Text[] skillSubTexts = new Text[3];
        readonly Image[] skillSubLines = new Image[3];
        Text skillListSecTitleTxt;
        Text skillLoadoutBarTxt;
        Button skillRespecBtn;

        // 金缮破墨 · 四境影画实时 Shader 与材质缓存（0-GC）
        static Texture2D sSoftCircleTex;
        Texture2D texRingNormal;
        Texture2D texRingUlt;
        Texture2D texInkBanner;
        Texture2D texMistBg;

        Material kintsugiMat;
        RawImage kintsugiBackGlow;
        RawImage skillArtPreview;
        Text skillArtCaptionTxt;

        // 四境象限画上篆印水印（壹/贰/叁/肆）+ 4/4 化境朱砂大印（带弹性落印动效）
        readonly RawImage[] kintsugiQuadHalos = new RawImage[4];
        readonly RawImage[] kintsugiQuadRings = new RawImage[4];
        readonly Text[] kintsugiQuadGlyphs = new Text[4];
        RectTransform kintsugiFullSealRoot;
        CanvasGroup kintsugiFullSealGroup;

        // 画下四枚极简东方无框「影画卷签」（零方框、零直线连线）
        readonly RawImage[] slipHalos = new RawImage[4];
        readonly Image[] slipTopRules = new Image[4];
        readonly Text[] slipTitles = new Text[4];
        readonly Text[] slipSubTxts = new Text[4];

        // 0.65s 实时破墨显色平滑动画状态（0-GC）
        readonly float[] curShardReveal = new float[4];
        readonly float[] tgtShardReveal = new float[4];
        float curFullAwaken;
        float tgtFullAwaken;
        float kintsugiPulseBoost;
        float kintsugiAnimPhase;
        float sealStampAnimT = 1f;
        bool lastWasFullAwakened;
        int lastKintsugiSkillSig = -1;

        // 左侧无框青铜圆徽列表
        readonly GameObject[] skillRowRoots = new GameObject[6];
        readonly RawImage[] skillRowHalos = new RawImage[6];
        readonly Image[] skillRowDiamonds = new Image[6];
        readonly RawImage[] skillRowRings = new RawImage[6];
        readonly Text[] skillRowSeals = new Text[6];
        readonly Text[] skillRowNames = new Text[6];
        readonly Text[] skillRowMeta = new Text[6];

        // 右侧无框宋版书法详览
        Text skillDetailTitleTxt;
        Text skillDetailStatsTxt;
        Text skillDetailDescTxt;
        Button skillEquipBtn;
        Text skillEquipBtnTxt;

        RawImage nodeInspRingRaw;
        RawImage nodeInspCoreRaw;
        Text nodeInspSealTxt;
        Text nodeInspTagTxt;
        Text nodeInspNameTxt;
        Text nodeInspPrereqTxt;
        Text nodeInspDescTxt;
        Button nodeInspActionBtn;
        Text nodeInspActionBtnTxt;

        // ═════════════════════════════════════════════════════════════════
        //  3. 游记页状态与控件（影神图 · 九重任务志 · 成就与舆图）
        // ═════════════════════════════════════════════════════════════════
        static readonly string[] JournalSubNames = { "影 神 图", "九重任务志", "成就与舆图" };
        const int BestiaryPageSize = 9;
        const int QuestPageSize = 8;
        const int AchievementCardSlots = 14;

        int journalSubTab;
        readonly Text[] journalSubTexts = new Text[3];
        readonly Image[] journalSubLines = new Image[3];
        readonly RectTransform[] journalSubPages = new RectTransform[3];

        // 影神图
        int bestiarySelectedIdx;
        int bestiaryPageIdx;
        readonly List<MonsterDef> bestiaryList = new List<MonsterDef>(24);
        readonly Dictionary<string, Texture2D> bestiaryArtCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> skillArtCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        readonly Image[] bestiaryRowBgs = new Image[BestiaryPageSize];
        readonly Image[] bestiaryRowBars = new Image[BestiaryPageSize];
        readonly Text[] bestiaryRowNames = new Text[BestiaryPageSize];
        readonly Text[] bestiaryRowRoles = new Text[BestiaryPageSize];
        Text bestiaryPageTxt;
        RawImage bestiaryPortraitRaw;
        Text bestiaryTitleTxt;
        Text bestiaryMetaTxt;
        Text bestiaryPoemTxt;
        Text bestiaryChronicleTxt;
        Text bestiaryWeaknessTxt;

        // 任务志
        int questFilterMode; // 0=进行中, 1=已完成
        int questSelectedIdx;
        readonly List<QuestDef> questFilteredList = new List<QuestDef>(24);
        Text questFilterActiveTxt, questFilterDoneTxt;
        Image questFilterActiveLine, questFilterDoneLine;
        readonly Image[] questRowBgs = new Image[QuestPageSize];
        readonly Image[] questRowBars = new Image[QuestPageSize];
        readonly Text[] questRowTitles = new Text[QuestPageSize];
        readonly Text[] questRowTags = new Text[QuestPageSize];
        Text questDetailTitleTxt;
        Text questDetailMetaTxt;
        Text questDetailBodyTxt;
        Text questDetailObjectivesTxt;
        Button questTrackBtn;
        Text questTrackBtnTxt;

        // 成就与舆图子页（12 槽预分配零 GC 成就卡）
        Text journalAchSummaryTxt;
        readonly List<AchievementDisplayEntry> achDisplayList = new List<AchievementDisplayEntry>(16);
        readonly GameObject[] achCardRoots = new GameObject[AchievementCardSlots];
        readonly Image[] achCardBgs = new Image[AchievementCardSlots];
        readonly Image[] achCardBars = new Image[AchievementCardSlots];
        readonly Image[] achSealBgs = new Image[AchievementCardSlots];
        readonly Text[] achSealTxts = new Text[AchievementCardSlots];
        readonly Text[] achTitleTxts = new Text[AchievementCardSlots];
        readonly Text[] achDescTxts = new Text[AchievementCardSlots];
        readonly Text[] achRewardTxts = new Text[AchievementCardSlots];

        // ═════════════════════════════════════════════════════════════════
        //  构建：行囊页（V3.1 极简东方无黑框网格 + 宋版鉴赏栏）
        // ═════════════════════════════════════════════════════════════════
        void BuildBagPage(RectTransform page)
        {
            // 二级分类导航
            float fx = 88f;
            for (int i = 0; i < BagFilterNames.Length; i++)
            {
                int captured = i;
                var rt = Ui3ACanvasFactory.CreateRect(page, "BagFilter_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(fx, -156f), new Vector2(94f, 32f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    bagFilter = captured;
                    bagPageIndex = 0;
                    selectedBagSlotIdx = -1;
                    Sfx.UiTabTurn();
                    RefreshBagPage();
                });

                bagFilterTexts[i] = Ui3ACanvasFactory.CreateText(rt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, BagFilterNames[i], Ui3ACanvasFactory.SerifBoldFont, 18,
                    Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
                bagFilterLines[i] = Ui3ACanvasFactory.CreateImage(rt, "Line",
                    new Vector2(0f, 0f), new Vector2(0.72f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, -4f), new Vector2(0f, 1.5f), Ui3ACanvasFactory.PureWhite);
                fx += 108f;
            }

            bagCapTxt = Ui3ACanvasFactory.CreateText(page, "BagCap",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                new Vector2(886f, -156f), new Vector2(280f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleRight, addShadow: false);

            // 一键最强披挂快捷按钮（右上与分类行齐平，零重叠）
            CreateInlinePillButton(page, new Vector2(1684f, -140f), new Vector2(148f, 32f), "一键最强披挂", () =>
            {
                Inventory.EquipBestAll();
                WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
                Sfx.UiEquipClink();
                Toast.Show("已自动整备最优六大披挂", 1.6f);
                RefreshBagPage();
            });

            // 左侧 5×4 哑黑方槽网格
            var gridRoot = Ui3ACanvasFactory.CreateRect(page, "BagGrid",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -206f), new Vector2(800f, 620f));

            const float cellSz = 144f;
            const float cellGap = 18f;
            for (int i = 0; i < BagGridCells; i++)
            {
                int capturedCell = i;
                int col = i % BagGridCols;
                int row = i / BagGridCols;
                float cx = col * (cellSz + cellGap);
                float cy = -row * (cellSz + cellGap);

                var bg = Ui3ACanvasFactory.CreateImage(gridRoot, "Cell_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(cx, cy), new Vector2(cellSz, cellSz), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);

                var selFrame = Ui3ACanvasFactory.CreateImage(bg.transform, "SelGlow",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, Ui3ACanvasFactory.SelectedFrost);
                selFrame.enabled = false;

                var rarBar = Ui3ACanvasFactory.CreateImage(bg.transform, "RarityTop",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.HairlineSoft);

                var icon = Ui3ACanvasFactory.CreateRawImage(bg.transform, "Icon",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 4f), new Vector2(96f, 96f), null, Color.white);
                icon.enabled = false;

                var cnt = Ui3ACanvasFactory.CreateText(bg.transform, "Count",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-10f, 8f), new Vector2(64f, 22f), "",
                    Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.SoftWhite, TextAnchor.LowerRight, addShadow: true);

                var btn = bg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectBagCell(capturedCell));

                bagCellBgs[i] = bg;
                bagCellRarityBars[i] = rarBar;
                bagCellIcons[i] = icon;
                bagCellCounts[i] = cnt;
                bagCellSelFrames[i] = selFrame;
            }

            // 翻页微控件
            var prevBtn = CreateInlinePillButton(page, new Vector2(88f, -866f), new Vector2(96f, 32f), "‹ 上一页", () =>
            {
                if (bagPageIndex > 0) { bagPageIndex--; RefreshBagPage(); }
            });
            var nextBtn = CreateInlinePillButton(page, new Vector2(790f, -866f), new Vector2(96f, 32f), "下一页 ›", () =>
            {
                int maxPage = Mathf.Max(0, (filteredBagIndices.Count - 1) / BagGridCells);
                if (bagPageIndex < maxPage) { bagPageIndex++; RefreshBagPage(); }
            });
            bagPageTxt = Ui3ACanvasFactory.CreateText(page, "BagPageTxt",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(488f, -882f), new Vector2(200f, 26f), "第 1 / 1 页",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);

            // 中央 1px 建筑分割竖线
            Ui3ACanvasFactory.CreateHairline(page, "BagMidRule",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(952f, -20f), new Vector2(1f, -310f), Ui3ACanvasFactory.HairlineFaint);

            // 右侧宋版鉴赏与实操栏
            var detailRoot = Ui3ACanvasFactory.CreateRect(page, "BagDetail",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(1012f, -206f), new Vector2(-1100f, 680f));

            var previewBox = Ui3ACanvasFactory.CreateImage(detailRoot, "PreviewBox",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(146f, 146f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(previewBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            bagDetailIcon = Ui3ACanvasFactory.CreateRawImage(previewBox.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(118f, 118f), null, Color.white);

            bagDetailRarityTxt = Ui3ACanvasFactory.CreateText(detailRoot, "Rarity",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(174f, -12f), new Vector2(-180f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            bagDetailNameTxt = Ui3ACanvasFactory.CreateText(detailRoot, "Name",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(174f, -44f), new Vector2(-180f, 40f), "选择一件行囊器物",
                Ui3ACanvasFactory.SerifBoldFont, 30, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            bagDetailStatsTxt = Ui3ACanvasFactory.CreateText(detailRoot, "Stats",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(174f, -94f), new Vector2(-180f, 52f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            Ui3ACanvasFactory.CreateHairline(detailRoot, "DLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -172f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            bagDetailDescTxt = Ui3ACanvasFactory.CreateText(detailRoot, "Desc",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -196f), new Vector2(0f, 150f), "",
                Ui3ACanvasFactory.SansMediumFont, 17, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 特殊词条朱砂竖标区
            Ui3ACanvasFactory.CreateImage(detailRoot, "PerkBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -372f), new Vector2(3f, 78f), Ui3ACanvasFactory.CinnabarAccent);
            bagDetailPerkTitleTxt = Ui3ACanvasFactory.CreateText(detailRoot, "PerkTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -370f), new Vector2(-18f, 28f), "",
                Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            bagDetailPerkBodyTxt = Ui3ACanvasFactory.CreateText(detailRoot, "PerkBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -404f), new Vector2(-18f, 56f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            bagPrimaryBtn = CreateFullWidthActionBtn(detailRoot, new Vector2(0f, -522f), new Vector2(260f, 48f), "穿 戴 / 服 用", true, out bagPrimaryBtnTxt, OnBagPrimaryAction);
            bagSecondaryBtn = CreateFullWidthActionBtn(detailRoot, new Vector2(284f, -522f), new Vector2(260f, 48f), "灵 材 淬 炼", false, out bagSecondaryBtnTxt, OnBagSecondaryAction);
        }

        void SelectBagCell(int cellIdx)
        {
            int listIdx = bagPageIndex * BagGridCells + cellIdx;
            if (listIdx < 0 || listIdx >= filteredBagIndices.Count) return;
            selectedBagSlotIdx = filteredBagIndices[listIdx];
            Sfx.UiClick();
            RefreshBagPage();
        }

        void OnBagPrimaryAction()
        {
            if (selectedBagSlotIdx < 0 || selectedBagSlotIdx >= Inventory.SlotCount) return;
            var slot = Inventory.Slots[selectedBagSlotIdx];
            if (slot == null || slot.id == 0) return;
            var def = ItemDb.Get(slot.id);
            if (def == null) return;

            if (def.type == ItemType.Consumable)
            {
                if (Inventory.UseAt(selectedBagSlotIdx))
                {
                    Sfx.UiClick();
                    Toast.Show($"已服用 · {def.name}", 1.5f);
                }
            }
            else if (IsEquipType(def.type))
            {
                Inventory.ToggleEquipAt(selectedBagSlotIdx);
                WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
                Sfx.UiEquipClink();
                Toast.Show($"已整备 · {def.name}", 1.5f);
            }
            RefreshTopHeaderInfo();
            RefreshBagPage();
        }

        void OnBagSecondaryAction()
        {
            if (selectedBagSlotIdx < 0 || selectedBagSlotIdx >= Inventory.SlotCount) return;
            var slot = Inventory.Slots[selectedBagSlotIdx];
            if (slot == null || slot.id == 0) return;
            var def = ItemDb.Get(slot.id);
            if (def == null || !IsEquipType(def.type)) return;

            bool ok = def.evolveToId > 0
                ? Inventory.TryEvolveBagItem(selectedBagSlotIdx)
                : Inventory.TryPolishBagItem(selectedBagSlotIdx);
            if (ok)
            {
                Sfx.UiEquipClink();
                WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
            }
            else
            {
                Sfx.UiError();
            }
            RefreshTopHeaderInfo();
            RefreshBagPage();
        }

        static bool IsEquipType(ItemType t) =>
            t == ItemType.Weapon || t == ItemType.Armor || t == ItemType.Helm
            || t == ItemType.Bracer || t == ItemType.Boots || t == ItemType.Charm;

        void RefreshBagPage()
        {
            Inventory.EnsureLoaded();
            Progress.EnsureLoaded();

            for (int i = 0; i < BagFilterNames.Length; i++)
            {
                bool sel = i == bagFilter;
                bagFilterTexts[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                bagFilterLines[i].enabled = sel;
            }

            filteredBagIndices.Clear();
            int totalUsed = 0;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var sl = Inventory.Slots[i];
                if (sl == null || sl.id == 0) continue;
                totalUsed++;
                var def = ItemDb.Get(sl.id);
                if (def == null) continue;

                bool match = bagFilter == 0
                    || (bagFilter == 1 && def.type == ItemType.Consumable)
                    || (bagFilter == 2 && IsEquipType(def.type))
                    || (bagFilter == 3 && !IsEquipType(def.type) && def.type != ItemType.Consumable);
                if (match) filteredBagIndices.Add(i);
            }

            bagCapTxt.text = $"行囊已占 {totalUsed} / {Inventory.SlotCount} 格";

            int maxPage = Mathf.Max(0, (filteredBagIndices.Count - 1) / BagGridCells);
            bagPageIndex = Mathf.Clamp(bagPageIndex, 0, maxPage);
            bagPageTxt.text = $"第 {bagPageIndex + 1} / {maxPage + 1} 页";

            // 自动选中当前页第一件有效物品
            if (selectedBagSlotIdx < 0 || !filteredBagIndices.Contains(selectedBagSlotIdx))
                selectedBagSlotIdx = filteredBagIndices.Count > 0 ? filteredBagIndices[bagPageIndex * BagGridCells] : -1;

            int offset = bagPageIndex * BagGridCells;
            for (int i = 0; i < BagGridCells; i++)
            {
                int listIdx = offset + i;
                if (listIdx < filteredBagIndices.Count)
                {
                    int bagIdx = filteredBagIndices[listIdx];
                    var sl = Inventory.Slots[bagIdx];
                    var def = ItemDb.Get(sl.id);
                    bool sel = bagIdx == selectedBagSlotIdx;

                    bagCellIcons[i].enabled = true;
                    bagCellIcons[i].texture = InkGoldUI.ItemIconTex(sl.id, def != null ? def.type : ItemType.Material);
                    bagCellCounts[i].text = sl.count > 1 ? $"×{sl.count}" : string.Empty;
                    bagCellRarityBars[i].color = ResolveRarityColor(def != null ? def.baseRarity : 0);
                    bagCellSelFrames[i].enabled = sel;
                }
                else
                {
                    bagCellIcons[i].enabled = false;
                    bagCellCounts[i].text = string.Empty;
                    bagCellRarityBars[i].color = Ui3ACanvasFactory.HairlineFaint;
                    bagCellSelFrames[i].enabled = false;
                }
            }

            // 刷新右侧详览
            ItemDef curDef = (selectedBagSlotIdx >= 0 && selectedBagSlotIdx < Inventory.SlotCount && Inventory.Slots[selectedBagSlotIdx] != null)
                ? ItemDb.Get(Inventory.Slots[selectedBagSlotIdx].id) : null;

            if (curDef == null)
            {
                bagDetailIcon.enabled = false;
                bagDetailRarityTxt.text = "行 囊 空 阶";
                bagDetailNameTxt.text = "暂无此类器物";
                bagDetailStatsTxt.text = "探索九重天、击败妖王或于丹炉炼化后收录于此。";
                bagDetailDescTxt.text = string.Empty;
                bagDetailPerkTitleTxt.text = "行囊说明";
                bagDetailPerkBodyTxt.text = "丹药可即时服用复元；披挂可直接穿戴或耗灵材淬炼升阶。";
                bagPrimaryBtn.gameObject.SetActive(false);
                bagSecondaryBtn.gameObject.SetActive(false);
                return;
            }

            bagDetailIcon.enabled = true;
            bagDetailIcon.texture = InkGoldUI.ItemIconTex(curDef.id, curDef.type);
            bagDetailRarityTxt.text = $"{GetRarityLabel(curDef.baseRarity)}   ·   {GetItemTypeLabel(curDef.type)}";
            bagDetailRarityTxt.color = ResolveRarityColor(curDef.baseRarity);
            bagDetailNameTxt.text = curDef.name;
            bagDetailStatsTxt.text = FormatItemStatShort(curDef);
            string srcNote = !string.IsNullOrEmpty(curDef.dropSource) ? $"\n\n出处：{curDef.dropSource}" : string.Empty;
            bagDetailDescTxt.text = (curDef.desc ?? "九重天遗珍。") + srcNote;

            if (!string.IsNullOrEmpty(curDef.specialEffectName))
            {
                bagDetailPerkTitleTxt.text = $"灵 效 · {curDef.specialEffectName}";
                bagDetailPerkBodyTxt.text = curDef.specialEffectDesc ?? string.Empty;
            }
            else if (curDef.evolveToId > 0)
            {
                var nextDef = ItemDb.Get(curDef.evolveToId);
                bagDetailPerkTitleTxt.text = nextDef != null ? $"可淬炼进阶 → {nextDef.name}" : "可灵材淬炼升阶";
                bagDetailPerkBodyTxt.text = $"需到达第 {curDef.evolveMinTier} 重 · 消耗灵蕴 {curDef.evolveEssenceCost}";
            }
            else
            {
                bagDetailPerkTitleTxt.text = "器物志";
                bagDetailPerkBodyTxt.text = curDef.type == ItemType.Consumable ? "战斗内外皆可即时服用。" : "行者随身所携之物。";
            }

            bool isConsumable = curDef.type == ItemType.Consumable;
            bool isEquip = IsEquipType(curDef.type);
            bagPrimaryBtn.gameObject.SetActive(isConsumable || isEquip);
            if (isConsumable) bagPrimaryBtnTxt.text = "立 即 服 用";
            else if (isEquip) bagPrimaryBtnTxt.text = "穿 戴 披 挂";

            bagSecondaryBtn.gameObject.SetActive(isEquip);
            if (isEquip)
                bagSecondaryBtnTxt.text = curDef.evolveToId > 0 ? $"淬炼升阶 ({curDef.evolveEssenceCost} 灵蕴)" : "打磨精进";
        }

        // ═════════════════════════════════════════════════════════════════
        //  构建：神通页（「金缮破墨 · 四境影画」原生 URP 14 HLSL Shader）
        //  14/14 门神通独立宋画水墨壁画 · 0.65s 实时破墨显色 + 熔金裂脉 + 4/4 化境朱砂落印
        // ═════════════════════════════════════════════════════════════════
        const float KintsugiPosX = 428f;
        const float KintsugiPosY = -198f;
        const float KintsugiW = 920f;
        const float KintsugiH = 540f;

        // 4 境篆印水印在 920×540 壁画上的精确坐标（与预览图 1:1 对齐：0=左下壹 / 1=左上贰 / 2=右下叁 / 3=右上肆）
        static readonly Vector2[] QuadWatermarkOffsets =
        {
            new Vector2(108f, -(KintsugiH - 92f)),              // 壹 · 根基（左下）
            new Vector2(108f, -82f),                            // 贰 · 上支（左上）
            new Vector2(KintsugiW - 108f, -(KintsugiH - 92f)),  // 叁 · 下支（右下）
            new Vector2(KintsugiW - 108f, -82f)                 // 肆 · 化境（右上）
        };

        void DisposeEditorialMaterials()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref kintsugiMat);
        }

        static Texture2D GetSoftCircleTex()
        {
            if (sSoftCircleTex != null) return sSoftCircleTex;
            const int N = 64;
            sSoftCircleTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 1f - Mathf.Clamp01((d - 0.88f) / 0.12f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            sSoftCircleTex.SetPixels32(px);
            sSoftCircleTex.Apply(false, false);
            return sSoftCircleTex;
        }

        void EnsureSkillConstellationAssets()
        {
            if (texRingNormal == null) texRingNormal = Resources.Load<Texture2D>("UI/B2/orb_ring_normal");
            if (texRingUlt == null) texRingUlt = Resources.Load<Texture2D>("UI/B2/orb_ring_ult");
            if (texInkBanner == null) texInkBanner = Resources.Load<Texture2D>("UI/B2/ink_wash_banner");
            if (texMistBg == null)
                texMistBg = Resources.Load<Texture2D>("UI/Sanctum/bg_scroll_mist") ?? Resources.Load<Texture2D>("UI/Sanctum/bg_bag_enso");
        }

        /// <summary>0-GC 实时驱动「金缮破墨 · 四境影画」0.65s 破墨显色扩散、熔金脉动与 4/4 朱砂落印弹性动效。</summary>
        void TickSkillsConstellationMotion(float udt)
        {
            kintsugiAnimPhase += udt;

            // 1. 0.65s 平滑破墨显色插值（点亮任意象限时，黑白石拓沿金缮裂脉缓缓破墨显彩）
            const float revealSpeed = 1f / 0.65f;
            for (int i = 0; i < 4; i++)
                curShardReveal[i] = Mathf.MoveTowards(curShardReveal[i], tgtShardReveal[i], udt * revealSpeed);

            curFullAwaken = Mathf.MoveTowards(curFullAwaken, tgtFullAwaken, udt * 1.45f);
            if (kintsugiPulseBoost > 0f)
                kintsugiPulseBoost = Mathf.MoveTowards(kintsugiPulseBoost, 0f, udt * 1.65f);

            Ui3ACanvasFactory.UpdateKintsugiMindscape(
                kintsugiMat,
                curShardReveal[0], curShardReveal[1], curShardReveal[2], curShardReveal[3],
                selectedNodeSlot, curFullAwaken, kintsugiPulseBoost);

            // 2. 选中象限水印与卷签柔和呼吸光晕
            float breathe = 0.84f + 0.16f * Mathf.Sin(kintsugiAnimPhase * 2.8f);
            if (selectedNodeSlot >= 0 && selectedNodeSlot < 4)
            {
                var qHalo = kintsugiQuadHalos[selectedNodeSlot];
                if (qHalo != null && qHalo.enabled)
                {
                    var c = qHalo.color;
                    c.a = 0.34f * breathe;
                    qHalo.color = c;
                }
                var sHalo = slipHalos[selectedNodeSlot];
                if (sHalo != null && sHalo.enabled)
                {
                    var c2 = sHalo.color;
                    c2.a = 0.24f * breathe;
                    sHalo.color = c2;
                }
            }

            // 3. 4/4 化境朱砂大印弹性压印动效（2.15× → 0.92× → 1.00×）
            if (kintsugiFullSealRoot != null && kintsugiFullSealGroup != null)
            {
                bool showSeal = tgtFullAwaken >= 0.99f;
                if (kintsugiFullSealRoot.gameObject.activeSelf != showSeal)
                    kintsugiFullSealRoot.gameObject.SetActive(showSeal);

                if (showSeal)
                {
                    if (sealStampAnimT < 1f)
                    {
                        sealStampAnimT = Mathf.MoveTowards(sealStampAnimT, 1f, udt / 0.42f);
                        float t = sealStampAnimT;
                        float scale;
                        if (t < 0.62f)
                        {
                            float k = t / 0.62f;
                            scale = Mathf.Lerp(2.15f, 0.92f, k * k * k);
                        }
                        else
                        {
                            float k = (t - 0.62f) / 0.38f;
                            scale = Mathf.Lerp(0.92f, 1.0f, 1f - Mathf.Pow(1f - k, 2f));
                        }
                        kintsugiFullSealRoot.localScale = new Vector3(scale, scale, 1f);
                        kintsugiFullSealGroup.alpha = Mathf.Clamp01(t * 2.4f);
                    }
                    else
                    {
                        kintsugiFullSealRoot.localScale = Vector3.one;
                        kintsugiFullSealGroup.alpha = 0.96f;
                    }
                }
            }
        }

        void BuildSkillsPage(RectTransform page)
        {
            EnsureSkillConstellationAssets();
            var circleTex = GetSoftCircleTex();
            var haloTex = InkGoldUI.SoftHaloTexture;

            // 0. 全幅青墨远山云岚暗底（静谧衬托中央「金缮破墨 · 四境影画」）
            if (texMistBg != null)
            {
                var bgRaw = Ui3ACanvasFactory.CreateRawImage(page, "MistBackdrop",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, texMistBg, new Color(1f, 1f, 1f, 0.28f));
                bgRaw.raycastTarget = false;
            }

            // 1. 顶部 3 子分类导航（六脉主招 · 西游奇术 · 如意棍法）
            float sx = 88f;
            for (int i = 0; i < SkillSubNames.Length; i++)
            {
                int captured = i;
                float w = i == 2 ? 156f : 142f;
                var rt = Ui3ACanvasFactory.CreateRect(page, "SkillSub_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(sx, -156f), new Vector2(w, 32f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (skillSubTab != captured)
                    {
                        skillSubTab = captured;
                        selectedSkillIdx = 0;
                        selectedNodeSlot = 0;
                    }
                    Sfx.UiTabTurn();
                    RefreshSkillsPage();
                });

                skillSubTexts[i] = Ui3ACanvasFactory.CreateText(rt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, SkillSubNames[i], Ui3ACanvasFactory.SerifBoldFont, 18,
                    Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
                skillSubLines[i] = Ui3ACanvasFactory.CreateImage(rt, "Line",
                    new Vector2(0f, 0f), new Vector2(0.72f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, -4f), new Vector2(0f, 2f), Ui3ACanvasFactory.WarmGoldAccent);
                sx += w + 24f;
            }

            // 右上：四槽微注 + 无框菱钻「免费重置洗点」
            skillLoadoutBarTxt = Ui3ACanvasFactory.CreateText(page, "SkillLoadoutBar",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-240f, -156f), new Vector2(960f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleRight, addShadow: false);

            var respecRt = Ui3ACanvasFactory.CreateRect(page, "RespecLink",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -156f), new Vector2(138f, 30f));
            var respecHit = respecRt.gameObject.AddComponent<Image>();
            respecHit.color = Color.clear;
            Ui3ACanvasFactory.CreateText(respecRt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "◇  免费重置洗点", Ui3ACanvasFactory.SansMediumFont, 14,
                Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight, addShadow: false);
            skillRespecBtn = respecRt.gameObject.AddComponent<Button>();
            skillRespecBtn.transition = Selectable.Transition.None;
            skillRespecBtn.onClick.AddListener(OnSkillRespecClicked);

            // 2. 左侧：无框悬浮青铜圆徽列表
            skillListSecTitleTxt = Ui3ACanvasFactory.CreateText(page, "SecTitle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -210f), new Vector2(360f, 24f), "西 游 经 典 奇 术   ·   四 境 影 画",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            float rowY = -286f;
            for (int i = 0; i < 6; i++)
            {
                int captured = i;
                var rowRt = Ui3ACanvasFactory.CreateRect(page, "SkillMedallionRow_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(72f, rowY), new Vector2(342f, 88f));
                var hit = rowRt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;

                var rHalo = Ui3ACanvasFactory.CreateRawImage(rowRt, "Halo",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(54f, 0f), new Vector2(180f, 140f), haloTex, new Color(0.86f, 0.68f, 0.38f, 0.24f));
                rHalo.raycastTarget = false;
                rHalo.enabled = false;

                var dia = Ui3ACanvasFactory.CreateImage(rowRt, "Diamond",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(8f, 8f), Ui3ACanvasFactory.CinnabarAccent);
                dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                dia.enabled = false;

                var core = Ui3ACanvasFactory.CreateRawImage(rowRt, "Core",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(44f, 0f), new Vector2(40f, 40f), circleTex, new Color(0.06f, 0.055f, 0.055f, 0.88f));
                core.raycastTarget = false;

                var ring = Ui3ACanvasFactory.CreateRawImage(rowRt, "Ring",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(44f, 0f), new Vector2(54f, 54f), texRingNormal, new Color(0.80f, 0.70f, 0.52f, 0.72f));
                ring.raycastTarget = false;

                skillRowSeals[i] = Ui3ACanvasFactory.CreateText(rowRt, "Seal",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(44f, 0f), new Vector2(40f, 40f), "法",
                    Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

                skillRowNames[i] = Ui3ACanvasFactory.CreateText(rowRt, "Name",
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(86f, 13f), new Vector2(-90f, 30f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                skillRowMeta[i] = Ui3ACanvasFactory.CreateText(rowRt, "Meta",
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(86f, -15f), new Vector2(-90f, 22f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var btn = rowRt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (selectedSkillIdx != captured)
                    {
                        selectedSkillIdx = captured;
                        selectedNodeSlot = 0;
                    }
                    Sfx.UiClick();
                    RefreshSkillsPage();
                });

                skillRowRoots[i] = rowRt.gameObject;
                skillRowHalos[i] = rHalo;
                skillRowDiamonds[i] = dia;
                skillRowRings[i] = ring;
                rowY -= 98f;
            }

            // 3. 中央商业 3A 核心奇观：「金缮破墨 · 四境影画」（920×540 超大无框宋画壁画 + 原生 URP 14 HLSL Shader！）
            kintsugiBackGlow = Ui3ACanvasFactory.CreateRawImage(page, "KintsugiAmbientGlow",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(KintsugiPosX + KintsugiW * 0.5f, KintsugiPosY - KintsugiH * 0.5f),
                new Vector2(760f, 640f), haloTex, new Color(0.86f, 0.62f, 0.30f, 0.16f));
            kintsugiBackGlow.raycastTarget = false;

            var paintingRoot = Ui3ACanvasFactory.CreateRect(page, "KintsugiMindscapeCanvas",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(KintsugiPosX, KintsugiPosY), new Vector2(KintsugiW, KintsugiH));

            kintsugiMat = Ui3ACanvasFactory.CreateKintsugiMindscapeMaterial();
            skillArtPreview = Ui3ACanvasFactory.CreateRawImage(paintingRoot, "KintsugiPaintingRaw",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, null, Color.white, kintsugiMat, raycast: false);

            // 4 个无形象限交互热区（直接点画上四境任意象限即可切换该境详情）
            Vector2[] quadAnchorsMin = { new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f) };
            Vector2[] quadAnchorsMax = { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 1f) };
            for (int q = 0; q < 4; q++)
            {
                int capturedQ = q;
                var qHitRt = Ui3ACanvasFactory.CreateRect(paintingRoot, "QuadHit_" + q,
                    quadAnchorsMin[q], quadAnchorsMax[q], new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var qHitImg = qHitRt.gameObject.AddComponent<Image>();
                qHitImg.color = Color.clear;
                var qBtn = qHitRt.gameObject.AddComponent<Button>();
                qBtn.transition = Selectable.Transition.None;
                qBtn.onClick.AddListener(() =>
                {
                    selectedNodeSlot = capturedQ;
                    Sfx.UiClick();
                    RefreshSkillsPage();
                });

                // 象限画角微光篆印水印（壹/贰/叁/肆）
                var wmPos = QuadWatermarkOffsets[q];
                var qHalo = Ui3ACanvasFactory.CreateRawImage(paintingRoot, "QuadHalo_" + q,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    wmPos, new Vector2(86f, 86f), haloTex, new Color(0.92f, 0.66f, 0.30f, 0.30f));
                qHalo.raycastTarget = false;
                qHalo.enabled = false;

                var qRing = Ui3ACanvasFactory.CreateRawImage(paintingRoot, "QuadRing_" + q,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    wmPos, new Vector2(46f, 46f), texRingNormal, new Color(0.88f, 0.76f, 0.52f, 0.65f));
                qRing.raycastTarget = false;

                var qGlyph = Ui3ACanvasFactory.CreateText(paintingRoot, "QuadGlyph_" + q,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    wmPos, new Vector2(44f, 44f), QuadNumeralGlyphs[q],
                    Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);

                kintsugiQuadHalos[q] = qHalo;
                kintsugiQuadRings[q] = qRing;
                kintsugiQuadGlyphs[q] = qGlyph;
            }

            // 4/4 化境圆满自动落下的赤红竖排「化境」朱砂大印（带弹性压印缩放动效！）
            kintsugiFullSealRoot = Ui3ACanvasFactory.CreateRect(paintingRoot, "FullAwakenCinnabarSeal",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-111f, 104f), new Vector2(46f, 84f));
            kintsugiFullSealGroup = kintsugiFullSealRoot.gameObject.AddComponent<CanvasGroup>();
            var sealBg = kintsugiFullSealRoot.gameObject.AddComponent<Image>();
            sealBg.sprite = Ui3ACanvasFactory.WhiteSprite;
            sealBg.color = new Color(0.66f, 0.14f, 0.11f, 0.88f);
            sealBg.raycastTarget = false;
            Ui3ACanvasFactory.CreateBorderFrame(kintsugiFullSealRoot, new Color(0.90f, 0.49f, 0.42f, 0.72f), 1.5f, 1f);
            Ui3ACanvasFactory.CreateText(kintsugiFullSealRoot, "SealTop",
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -1f), Vector2.zero, "化",
                Ui3ACanvasFactory.SerifBoldFont, 24, new Color(0.97f, 0.93f, 0.86f, 0.96f), TextAnchor.MiddleCenter, addShadow: false);
            Ui3ACanvasFactory.CreateText(kintsugiFullSealRoot, "SealBot",
                new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 1f), Vector2.zero, "境",
                Ui3ACanvasFactory.SerifBoldFont, 24, new Color(0.97f, 0.93f, 0.86f, 0.96f), TextAnchor.MiddleCenter, addShadow: false);
            kintsugiFullSealRoot.gameObject.SetActive(false);

            // 画幅下方轻雅诗题微注
            skillArtCaptionTxt = Ui3ACanvasFactory.CreateText(page, "ArtCaption",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(KintsugiPosX + KintsugiW * 0.5f, KintsugiPosY - KintsugiH - 12f), new Vector2(560f, 22f), "",
                Ui3ACanvasFactory.SerifBoldFont, 14, new Color(0.84f, 0.76f, 0.60f, 0.82f), TextAnchor.MiddleCenter);

            // 画幅下方 4 枚无框「影画卷签」（零方框、零直线连线，与四境象限一一联动）
            const float slipW = 216f;
            const float slipGap = 18f;
            float totalSlipW = slipW * 4f + slipGap * 3f;
            float startSlipX = KintsugiPosX + (KintsugiW - totalSlipW) * 0.5f;
            const float slipY = -772f;

            for (int n = 0; n < 4; n++)
            {
                int capturedNode = n;
                float sxItem = startSlipX + n * (slipW + slipGap);
                var slipRt = Ui3ACanvasFactory.CreateRect(page, "KintsugiSlip_" + n,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(sxItem, slipY), new Vector2(slipW, 74f));
                var sHit = slipRt.gameObject.AddComponent<Image>();
                sHit.color = Color.clear;

                var sHalo = Ui3ACanvasFactory.CreateRawImage(slipRt, "SlipHalo",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -2f), new Vector2(196f, 88f), haloTex, new Color(0.86f, 0.64f, 0.32f, 0.22f));
                sHalo.raycastTarget = false;
                sHalo.enabled = false;

                var topRule = Ui3ACanvasFactory.CreateImage(slipRt, "TopRule",
                    new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.HairlineSoft);

                var sTitle = Ui3ACanvasFactory.CreateText(slipRt, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -26f), new Vector2(0f, 28f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

                var sSub = Ui3ACanvasFactory.CreateText(slipRt, "Sub",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -54f), new Vector2(0f, 20f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);

                var btn = slipRt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    selectedNodeSlot = capturedNode;
                    Sfx.UiClick();
                    RefreshSkillsPage();
                });

                slipHalos[n] = sHalo;
                slipTopRules[n] = topRule;
                slipTitles[n] = sTitle;
                slipSubTxts[n] = sSub;
            }

            // 4. 右侧：完全无框的宋版留白书法详览（与预览图 1:1 对齐）
            Ui3ACanvasFactory.CreateHairline(page, "RightSoftRule",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(1370f, -210f), new Vector2(1f, 666f), new Color(0.85f, 0.75f, 0.55f, 0.16f));

            var rightCol = Ui3ACanvasFactory.CreateRect(page, "SkillRightEditorial",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1406f, -214f), new Vector2(430f, 670f));

            skillDetailTitleTxt = Ui3ACanvasFactory.CreateText(rightCol, "SkillTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 34, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            skillDetailStatsTxt = Ui3ACanvasFactory.CreateText(rightCol, "SkillStats",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -50f), new Vector2(0f, 22f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, new Color(0.76f, 0.65f, 0.45f, 0.95f), TextAnchor.MiddleLeft, addShadow: false);

            skillDetailDescTxt = Ui3ACanvasFactory.CreateText(rightCol, "SkillDesc",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -80f), new Vector2(0f, 68f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 主招装卸：水墨微条按钮（仅在六脉主招显示）
            var eqRt = Ui3ACanvasFactory.CreateRect(rightCol, "EquipBannerBtn",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -152f), new Vector2(214f, 34f));
            var eqRaw = Ui3ACanvasFactory.CreateRawImage(eqRt, "Bg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, texInkBanner, new Color(0.88f, 0.78f, 0.58f, 0.70f));
            skillEquipBtnTxt = Ui3ACanvasFactory.CreateText(eqRt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "装 配 至 槽 位", Ui3ACanvasFactory.SerifBoldFont, 15, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);
            skillEquipBtn = eqRt.gameObject.AddComponent<Button>();
            skillEquipBtn.targetGraphic = eqRaw;
            skillEquipBtn.onClick.AddListener(OnSkillEquipClicked);

            // 手绘水墨金尘分隔带
            var divBanner = Ui3ACanvasFactory.CreateRawImage(rightCol, "InkDivider",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -198f), new Vector2(428f, 24f), texInkBanner, new Color(0.88f, 0.78f, 0.58f, 0.48f));
            divBanner.raycastTarget = false;

            // 选中影画象限圆形朱砂徽 + 名称
            nodeInspCoreRaw = Ui3ACanvasFactory.CreateRawImage(rightCol, "InspCore",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(22f, -260f), new Vector2(34f, 34f), circleTex, new Color(0.54f, 0.15f, 0.12f, 0.90f));
            nodeInspCoreRaw.raycastTarget = false;
            nodeInspRingRaw = Ui3ACanvasFactory.CreateRawImage(rightCol, "InspRing",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(22f, -260f), new Vector2(46f, 46f), texRingUlt, Ui3ACanvasFactory.WarmGoldAccent);
            nodeInspRingRaw.raycastTarget = false;
            nodeInspSealTxt = Ui3ACanvasFactory.CreateText(rightCol, "InspSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(22f, -260f), new Vector2(34f, 34f), "壹",
                Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

            nodeInspTagTxt = Ui3ACanvasFactory.CreateText(rightCol, "InspTag",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -236f), new Vector2(-58f, 22f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            nodeInspNameTxt = Ui3ACanvasFactory.CreateText(rightCol, "InspName",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -262f), new Vector2(-58f, 36f), "",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            nodeInspPrereqTxt = Ui3ACanvasFactory.CreateText(rightCol, "InspPrereq",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -316f), new Vector2(0f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, new Color(0.76f, 0.65f, 0.45f, 0.95f), TextAnchor.MiddleLeft, addShadow: false);

            nodeInspDescTxt = Ui3ACanvasFactory.CreateText(rightCol, "InspDesc",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -350f), new Vector2(0f, 136f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 底部水墨主修行按钮（零直角方框）
            var ctaGlow = Ui3ACanvasFactory.CreateRawImage(rightCol, "CtaGlow",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -542f), new Vector2(360f, 110f), haloTex, new Color(0.78f, 0.54f, 0.26f, 0.22f));
            ctaGlow.raycastTarget = false;

            var ctaRt = Ui3ACanvasFactory.CreateRect(rightCol, "ActionBannerBtn",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -542f), new Vector2(430f, 70f));
            var ctaRaw = Ui3ACanvasFactory.CreateRawImage(ctaRt, "Bg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, texInkBanner, new Color(0.95f, 0.84f, 0.64f, 0.90f));
            nodeInspActionBtnTxt = Ui3ACanvasFactory.CreateText(ctaRt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "灵 蕴 修 行", Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);
            nodeInspActionBtn = ctaRt.gameObject.AddComponent<Button>();
            nodeInspActionBtn.targetGraphic = ctaRaw;
            nodeInspActionBtn.onClick.AddListener(OnSkillNodeActionClicked);
        }

        void OnSkillRespecClicked()
        {
            int refunded = SpellTalentCatalog.RefundAll();
            if (refunded > 0)
            {
                Sfx.UiKintsugiCrackAwaken();
                Toast.Show($"已免费洗点，全额返还 {refunded} 灵蕴！", 2.0f);
                RefreshTopHeaderInfo();
                RefreshSkillsPage();
            }
            else
            {
                Sfx.UiError();
                Toast.Show("当前尚未投入任何修行分支点数", 1.4f);
            }
        }

        void OnSkillEquipClicked()
        {
            if (skillSubTab != 0) return;
            var info = SkillBook.All[Mathf.Clamp(selectedSkillIdx, 0, SkillBook.All.Length - 1)];
            if (!SkillProgress.IsUnlocked(info.id))
            {
                Sfx.UiError();
                Toast.Show($"尚需伏妖 {SkillProgress.KillsToUnlock(info.id)} 只以悟此神通", 1.6f);
                return;
            }
            var loadout = SkillLoadout.Instance;
            if (loadout != null && !loadout.Toggle(info.id))
            {
                Sfx.UiError();
                Toast.Show("四个战斗神通槽位已满，请先卸下一个槽位", 1.6f);
            }
            else
            {
                Sfx.UiEquipClink();
            }
            RefreshSkillsPage();
        }

        void OnSkillNodeActionClicked()
        {
            Progress.EnsureLoaded();
            SpellTalentCatalog.EnsureLoaded();
            bool awakenedAny = false;

            if (skillSubTab == 0)
            {
                var info = SkillBook.All[Mathf.Clamp(selectedSkillIdx, 0, SkillBook.All.Length - 1)];
                if (!SkillProgress.IsUnlocked(info.id))
                {
                    Sfx.UiError();
                    Toast.Show($"尚需伏妖 {SkillProgress.KillsToUnlock(info.id)} 只以解封此神通", 1.5f);
                    return;
                }

                if (selectedNodeSlot == 0)
                {
                    if (!Progress.UpgradeSkill(info.id))
                    {
                        Sfx.UiError();
                        Toast.Show("灵蕴不足或已臻满级", 1.4f);
                    }
                    else
                    {
                        awakenedAny = true;
                        Sfx.UiKintsugiCrackAwaken();
                    }
                }
                else if (selectedNodeSlot == 1 || selectedNodeSlot == 2)
                {
                    int targetFj = selectedNodeSlot == 1 ? 0 : 1;
                    if (Progress.GetSkillFajue(info.id) == targetFj)
                    {
                        Sfx.UiClick();
                        Toast.Show("当前已篆刻此法诀", 1.2f);
                    }
                    else
                    {
                        Progress.SetSkillFajue(info.id, targetFj);
                        awakenedAny = true;
                        Sfx.UiKintsugiCrackAwaken();
                    }
                }
                else
                {
                    var apexId = SpellTalentCatalog.GetMainSkillApexTalent(info.id);
                    if (SpellTalentCatalog.TryUpgrade(apexId, out string reason))
                    {
                        awakenedAny = true;
                        Sfx.UiKintsugiCrackAwaken();
                        Toast.Show($"化境已悟 · {SpellTalentCatalog.Get(apexId)?.name}！", 2.0f);
                    }
                    else
                    {
                        Sfx.UiError();
                        Toast.Show(reason, 1.5f);
                    }
                }
            }
            else
            {
                SpellTalentId tid = GetCurrentTalentIdAtSlot(selectedNodeSlot);
                if (tid == SpellTalentId.None) return;

                if (SpellTalentCatalog.TryUpgrade(tid, out string reason))
                {
                    var def = SpellTalentCatalog.Get(tid);
                    awakenedAny = true;
                    Sfx.UiKintsugiCrackAwaken();
                    Toast.Show($"金缮破墨 · {def?.name}（{SpellTalentCatalog.Rank(tid)}/{def?.maxRank} 重）", 1.8f);
                }
                else
                {
                    Sfx.UiError();
                    Toast.Show(reason, 1.5f);
                }
            }

            if (awakenedAny)
                kintsugiPulseBoost = 1.0f;

            RefreshTopHeaderInfo();
            RefreshSkillsPage();
        }

        SpellTalentId GetCurrentTalentIdAtSlot(int slot)
        {
            if (skillSubTab == 1)
            {
                var c = ClassicAbilities[Mathf.Clamp(selectedSkillIdx, 0, ClassicAbilities.Length - 1)];
                return slot == 0 ? c.n0 : (slot == 1 ? c.n1 : (slot == 2 ? c.n2 : c.n3));
            }
            if (skillSubTab == 2)
            {
                var r = RuyiStances[Mathf.Clamp(selectedSkillIdx, 0, RuyiStances.Length - 1)];
                return slot == 0 ? r.n0 : (slot == 1 ? r.n1 : (slot == 2 ? r.n2 : r.n3));
            }
            return SpellTalentId.None;
        }

        static int SumRanks(SpellTalentId a, SpellTalentId b, SpellTalentId c, SpellTalentId d, out int maxSum)
        {
            maxSum = (SpellTalentCatalog.Get(a)?.maxRank ?? 0)
                   + (SpellTalentCatalog.Get(b)?.maxRank ?? 0)
                   + (SpellTalentCatalog.Get(c)?.maxRank ?? 0)
                   + (SpellTalentCatalog.Get(d)?.maxRank ?? 0);
            return SpellTalentCatalog.Rank(a) + SpellTalentCatalog.Rank(b)
                 + SpellTalentCatalog.Rank(c) + SpellTalentCatalog.Rank(d);
        }

        static bool IsClassicAbilityUnlocked(string saveKey)
        {
            if (UnifiedSaveManager.HasAbility(saveKey)) return true;
            var cloud = CloudSomersaultController.Instance;
            return cloud != null && cloud.allowDevFreeFlight;
        }

        void RefreshSkillsPage()
        {
            Progress.EnsureLoaded();
            SpellTalentCatalog.EnsureLoaded();
            var loadout = SkillLoadout.Instance;
            selectedNodeSlot = Mathf.Clamp(selectedNodeSlot, 0, 3);

            for (int i = 0; i < SkillSubNames.Length; i++)
            {
                bool sel = i == skillSubTab;
                skillSubTexts[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                skillSubLines[i].enabled = sel;
            }

            if (skillLoadoutBarTxt != null)
            {
                string slotsStr = (loadout != null && loadout.slots != null && loadout.slots.Length >= 4)
                    ? $"主招槽  [E] {SkillBook.NameOf(loadout.slots[0])}  [Q] {SkillBook.NameOf(loadout.slots[1])}  [F] {SkillBook.NameOf(loadout.slots[3])}  [R] {SkillBook.NameOf(loadout.slots[2])}"
                    : "主招槽  [E] [Q] [F] [R]";
                skillLoadoutBarTxt.text = $"{slotsStr}   ·   当前灵蕴 {Progress.Essence}";
            }

            skillEquipBtn.gameObject.SetActive(skillSubTab == 0);

            if (skillSubTab == 0)
                RefreshMainSkillsTab(loadout);
            else if (skillSubTab == 1)
                RefreshClassicAbilitiesTab();
            else
                RefreshRuyiStancesTab();
        }

        static string FormatRankPips(int cur, int max)
        {
            if (max <= 1) return cur >= 1 ? "●" : "○";
            string s = "";
            for (int i = 0; i < max; i++)
                s += (i > 0 ? " " : "") + (i < cur ? "●" : "○");
            return s;
        }

        void ApplyLeftMedallionRow(int idx, string seal, string title, string meta, bool sel, bool unlocked, bool highlightedMeta)
        {
            skillRowHalos[idx].enabled = sel;
            skillRowDiamonds[idx].enabled = sel;
            skillRowRings[idx].texture = sel ? texRingUlt : texRingNormal;
            skillRowRings[idx].color = sel
                ? new Color(1.0f, 0.89f, 0.66f, 0.96f)
                : (unlocked ? new Color(0.76f, 0.68f, 0.54f, 0.62f) : new Color(0.45f, 0.45f, 0.45f, 0.35f));
            skillRowSeals[idx].text = seal;
            skillRowSeals[idx].color = sel ? Ui3ACanvasFactory.WarmGoldAccent : (unlocked ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.DimGrey);
            skillRowNames[idx].text = title;
            skillRowNames[idx].color = unlocked ? (sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite) : Ui3ACanvasFactory.DimGrey;
            skillRowMeta[idx].text = meta;
            skillRowMeta[idx].color = highlightedMeta ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
        }

        void ApplyKintsugiTargets(float r0, float r1, float r2, float r3, bool isSameSkill)
        {
            tgtShardReveal[0] = Mathf.Clamp01(r0);
            tgtShardReveal[1] = Mathf.Clamp01(r1);
            tgtShardReveal[2] = Mathf.Clamp01(r2);
            tgtShardReveal[3] = Mathf.Clamp01(r3);

            bool fullNow = tgtShardReveal[0] >= 0.99f && tgtShardReveal[1] >= 0.99f
                        && tgtShardReveal[2] >= 0.99f && tgtShardReveal[3] >= 0.99f;
            tgtFullAwaken = fullNow ? 1f : 0f;

            if (!isSameSkill)
            {
                for (int i = 0; i < 4; i++) curShardReveal[i] = tgtShardReveal[i];
                curFullAwaken = tgtFullAwaken;
                kintsugiPulseBoost = 0f;
                sealStampAnimT = 1f;
                lastWasFullAwakened = fullNow;
            }
            else if (fullNow && !lastWasFullAwakened)
            {
                // 刚达 4/4 化境圆满：触发朱砂大印弹性落印 + 化境洪钟音效！
                sealStampAnimT = 0f;
                kintsugiPulseBoost = 1.0f;
                lastWasFullAwakened = true;
                Sfx.UiKintsugiFullSeal();
            }
            else
            {
                lastWasFullAwakened = fullNow;
            }

            if (kintsugiBackGlow != null)
            {
                kintsugiBackGlow.color = fullNow
                    ? new Color(0.90f, 0.65f, 0.30f, 0.24f)
                    : new Color(0.82f, 0.58f, 0.28f, 0.14f);
            }

            Ui3ACanvasFactory.UpdateKintsugiMindscape(
                kintsugiMat,
                curShardReveal[0], curShardReveal[1], curShardReveal[2], curShardReveal[3],
                selectedNodeSlot, curFullAwaken, kintsugiPulseBoost);
        }

        void RefreshMainSkillsTab(SkillLoadout loadout)
        {
            skillListSecTitleTxt.text = "大 圣 主 招 谱   ·   四 境 影 画";
            selectedSkillIdx = Mathf.Clamp(selectedSkillIdx, 0, SkillBook.All.Length - 1);

            for (int i = 0; i < 6; i++)
            {
                bool active = i < SkillBook.All.Length;
                skillRowRoots[i].SetActive(active);
                if (!active) continue;

                var info = SkillBook.All[i];
                bool sel = i == selectedSkillIdx;
                bool unlocked = SkillProgress.IsUnlocked(info.id);
                bool eq = loadout != null && loadout.IsEquipped(info.id);
                int lv = Progress.GetSkillLevel(info.id);
                bool hasApex = SpellTalentCatalog.Has(SpellTalentCatalog.GetMainSkillApexTalent(info.id));

                int litQuads = (unlocked && lv > 0 ? 1 : 0) + (unlocked ? 1 : 0) + (unlocked && lv >= 3 ? 1 : 0) + (hasApex ? 1 : 0);
                string slotTag = eq ? "已装配" : (unlocked ? $"影画 {litQuads}/4 境" : $"伏妖 {SkillProgress.KillsToUnlock(info.id)} 解锁");
                string meta = unlocked ? $"Lv.{lv} · {slotTag}" : $"{info.lineageName} · {slotTag}";
                ApplyLeftMedallionRow(i, info.sealGlyph, info.name, meta, sel, unlocked, eq || sel);
            }

            var cur = SkillBook.All[selectedSkillIdx];
            bool curUnlocked = SkillProgress.IsUnlocked(cur.id);
            bool curEquipped = loadout != null && loadout.IsEquipped(cur.id);
            int curLv = Progress.GetSkillLevel(cur.id);
            int curFajue = Progress.GetSkillFajue(cur.id);
            var apexId = SpellTalentCatalog.GetMainSkillApexTalent(cur.id);
            var apexDef = SpellTalentCatalog.Get(apexId);
            bool apexLearned = SpellTalentCatalog.Has(apexId);
            bool apexReady = SpellTalentCatalog.IsPrereqMet(apexId);

            Texture2D art = LoadCachedTex(skillArtCache, cur.artResource);
            skillArtPreview.texture = art;
            skillArtPreview.enabled = art != null;
            skillArtCaptionTxt.text = cur.visualCaption ?? string.Empty;

            skillDetailTitleTxt.text = $"{cur.name}   <size=20><color=#D8C08C>Lv.{curLv}</color></size>";
            skillDetailStatsTxt.text = $"耗蓝 {Mathf.RoundToInt(Progress.SkillManaCost(cur.id))}   ·   威力 {Progress.SkillDamageMul(cur.id):0.00}×   ·   {cur.lineageName}";
            skillDetailDescTxt.text = cur.desc;

            skillEquipBtnTxt.text = !curUnlocked
                ? $"未解锁 (差 {SkillProgress.KillsToUnlock(cur.id)} 妖)"
                : (curEquipped ? "卸 下 战 斗 槽" : "装 配 至 槽 位");

            // 主招四境影画进度：壹·根基(Lv>=1) / 贰·法诀甲(解封&选中或Lv>=2) / 叁·法诀乙(解封&选中或Lv>=3) / 肆·化境绝学
            float r0 = curUnlocked ? (curLv >= 1 ? 1f : 0.45f) : 0f;
            float r1 = curUnlocked ? ((curFajue == 0 || curLv >= 2) ? 1f : 0f) : 0f;
            float r2 = curUnlocked ? ((curFajue == 1 || curLv >= 3) ? 1f : 0f) : 0f;
            float r3 = apexLearned ? 1f : 0f;

            int sig = skillSubTab * 100 + selectedSkillIdx;
            bool sameSkill = sig == lastKintsugiSkillSig;
            lastKintsugiSkillSig = sig;
            ApplyKintsugiTargets(r0, r1, r2, r3, sameSkill);

            ApplyKintsugiSlipVisual(0, "招式精研", curLv > 0 ? $"Lv.{curLv}/5 已启" : "0/5 未启", r0 >= 0.99f, curUnlocked, selectedNodeSlot == 0);
            ApplyKintsugiSlipVisual(1, cur.fajueAName, curFajue == 0 ? "已篆 · 甲诀" : (r1 >= 0.99f ? "已悟 · 甲诀" : "待篆 · 甲诀"), r1 >= 0.99f, curUnlocked, selectedNodeSlot == 1);
            ApplyKintsugiSlipVisual(2, cur.fajueBName, curFajue == 1 ? "已篆 · 乙诀" : (r2 >= 0.99f ? "已悟 · 乙诀" : "待篆 · 乙诀"), r2 >= 0.99f, curUnlocked, selectedNodeSlot == 2);
            ApplyKintsugiSlipVisual(3, apexDef?.name ?? "化境绝学", apexLearned ? "1/1 化境" : "0/1 化境", apexLearned, apexReady, selectedNodeSlot == 3);

            if (selectedNodeSlot == 0)
            {
                int cost = Progress.GetSkillUpgradeCost(cur.id);
                nodeInspSealTxt.text = "壹";
                nodeInspTagTxt.text = $"影 画 第 壹 境   ·   当前 Lv.{curLv} / 5";
                nodeInspNameTxt.text = $"{cur.name} · 精研";
                nodeInspPrereqTxt.text = curUnlocked ? "已解封主招 · 点亮 Lv.1 即唤醒左下影画与化境前置" : $"前置：需先伏妖 {SkillProgress.KillsToUnlock(cur.id)} 只解封";
                nodeInspPrereqTxt.color = curUnlocked ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
                nodeInspDescTxt.text = "每提升 1 级，招式基础威力额外 +15%、法力消耗减少 2 点。\n满级 Lv.5 累计提升 +75% 基础威力并大幅压缩耗蓝。";
                nodeInspActionBtnTxt.text = !curUnlocked ? "主 招 未 解 封"
                    : (cost < 0 ? "已 臻 满 级 (Lv.5)" : $"灵蕴精研 Lv.{curLv + 1}  ·  {cost} 灵蕴");
            }
            else if (selectedNodeSlot == 1 || selectedNodeSlot == 2)
            {
                bool isA = selectedNodeSlot == 1;
                bool activeFj = curFajue == (isA ? 0 : 1);
                nodeInspSealTxt.text = isA ? "贰" : "叁";
                nodeInspTagTxt.text = isA ? "影 画 第 贰 境   ·   法 诀 甲" : "影 画 第 叁 境   ·   法 诀 乙";
                nodeInspNameTxt.text = isA ? cur.fajueAName : cur.fajueBName;
                nodeInspPrereqTxt.text = activeFj ? "当前已篆刻生效（可随时免费切换另一法诀）" : "可随时免费切换篆刻，即时点亮对应影画象限";
                nodeInspPrereqTxt.color = activeFj ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.SoftWhite;
                nodeInspDescTxt.text = isA
                    ? $"{cur.fajueADesc}\n\n（甲法诀额外增伤 +18%，专攻 Boss 破防爆发窗口。）"
                    : $"{cur.fajueBDesc}\n\n（乙法诀法力消耗 -22%，适合群战连续游斗。）";
                nodeInspActionBtnTxt.text = !curUnlocked ? "主 招 未 解 封" : (activeFj ? "当 前 已 篆 刻" : $"篆 刻 法 诀 · {(isA ? cur.fajueAName : cur.fajueBName)}");
            }
            else
            {
                RefreshTalentInspector(apexId);
            }
        }

        void RefreshClassicAbilitiesTab()
        {
            skillListSecTitleTxt.text = "西 游 经 典 奇 术   ·   四 境 影 画";
            selectedSkillIdx = Mathf.Clamp(selectedSkillIdx, 0, ClassicAbilities.Length - 1);

            for (int i = 0; i < 6; i++)
            {
                bool active = i < ClassicAbilities.Length;
                skillRowRoots[i].SetActive(active);
                if (!active) continue;

                var meta = ClassicAbilities[i];
                bool sel = i == selectedSkillIdx;
                bool unlocked = IsClassicAbilityUnlocked(meta.saveKey);
                int litQuads = (SpellTalentCatalog.Has(meta.n0) ? 1 : 0) + (SpellTalentCatalog.Has(meta.n1) ? 1 : 0)
                             + (SpellTalentCatalog.Has(meta.n2) ? 1 : 0) + (SpellTalentCatalog.Has(meta.n3) ? 1 : 0);

                string title = $"{meta.name}  <size=14><color=#C8AE78>{meta.keyLabel}</color></size>";
                string sub = litQuads >= 4 ? "影画 4 / 4 化境" : (unlocked ? $"影画 {litQuads} / 4 境" : $"待解封 · {litQuads}/4 境");
                ApplyLeftMedallionRow(i, meta.seal, title, sub, sel, unlocked, litQuads > 0 || sel);
            }

            var cur = ClassicAbilities[selectedSkillIdx];
            Texture2D art = LoadCachedTex(skillArtCache, cur.artRes);
            skillArtPreview.texture = art;
            skillArtPreview.enabled = art != null;
            skillArtCaptionTxt.text = cur.caption;

            skillDetailTitleTxt.text = $"{cur.name}   <size=20><color=#D8C08C>{cur.keyLabel}</color></size>";
            skillDetailStatsTxt.text = cur.stats;
            skillDetailDescTxt.text = cur.desc;

            RefreshFourNodeTalentTree(cur.n0, cur.n1, cur.n2, cur.n3);
        }

        void RefreshRuyiStancesTab()
        {
            skillListSecTitleTxt.text = "如 意 棍 法   ·   大 小 随 心 四 境 影 画";
            selectedSkillIdx = Mathf.Clamp(selectedSkillIdx, 0, RuyiStances.Length - 1);

            var stanceSys = StaffFocusStanceSystem.Instance;
            float curFocus = stanceSys != null ? stanceSys.FocusValue : 0f;
            int curOrbs = stanceSys != null ? stanceSys.FocusOrbs : 0;

            for (int i = 0; i < 6; i++)
            {
                bool active = i < RuyiStances.Length;
                skillRowRoots[i].SetActive(active);
                if (!active) continue;

                var st = RuyiStances[i];
                bool sel = i == selectedSkillIdx;
                int litQuads = (SpellTalentCatalog.Has(st.n0) ? 1 : 0) + (SpellTalentCatalog.Has(st.n1) ? 1 : 0)
                             + (SpellTalentCatalog.Has(st.n2) ? 1 : 0) + (SpellTalentCatalog.Has(st.n3) ? 1 : 0);
                string sub = litQuads >= 4 ? $"影画 4/4 化境 · {st.subtitle}" : $"影画 {litQuads}/4 境 · {st.subtitle}";
                ApplyLeftMedallionRow(i, st.seal, st.name, sub, sel, true, litQuads > 0 || sel);
            }

            var cur = RuyiStances[selectedSkillIdx];
            Texture2D art = LoadCachedTex(skillArtCache, cur.artRes);
            skillArtPreview.texture = art;
            skillArtPreview.enabled = art != null;
            skillArtCaptionTxt.text = cur.caption;

            skillDetailTitleTxt.text = $"{cur.name}   <size=20><color=#D8C08C>第 {cur.tier} 境</color></size>";
            skillDetailStatsTxt.text = $"当前实时斗意 {Mathf.RoundToInt(curFocus)} / 300（第 {curOrbs} 境）  ·  长按右键蓄力";
            skillDetailDescTxt.text = cur.desc;

            RefreshFourNodeTalentTree(cur.n0, cur.n1, cur.n2, cur.n3);
        }

        void RefreshFourNodeTalentTree(SpellTalentId n0, SpellTalentId n1, SpellTalentId n2, SpellTalentId n3)
        {
            SpellTalentId[] ids = { n0, n1, n2, n3 };
            float[] reveals = new float[4];
            for (int i = 0; i < 4; i++)
            {
                var def = SpellTalentCatalog.Get(ids[i]);
                int r = SpellTalentCatalog.Rank(ids[i]);
                int maxR = def != null ? def.maxRank : 1;
                bool prereq = SpellTalentCatalog.IsPrereqMet(ids[i]);
                reveals[i] = r > 0 ? 1f : 0f;

                string statusLabel = r >= maxR
                    ? (i == 3 ? $"{r}/{maxR} 化境" : $"{r}/{maxR} 圆满")
                    : (r > 0 ? $"{r}/{maxR} 已启" : (i == 3 ? "0/1 化境" : $"0/{maxR} 未启"));
                ApplyKintsugiSlipVisual(i, def?.name ?? "", statusLabel, r > 0, prereq, selectedNodeSlot == i);
            }

            int sig = skillSubTab * 100 + selectedSkillIdx;
            bool sameSkill = sig == lastKintsugiSkillSig;
            lastKintsugiSkillSig = sig;
            ApplyKintsugiTargets(reveals[0], reveals[1], reveals[2], reveals[3], sameSkill);

            RefreshTalentInspector(ids[selectedNodeSlot]);
        }

        void ApplyKintsugiSlipVisual(int idx, string title, string statusLabel, bool lit, bool available, bool selected)
        {
            // 1. 壁画四角象限水印（壹/贰/叁/肆）
            kintsugiQuadHalos[idx].enabled = selected;
            kintsugiQuadRings[idx].enabled = selected || lit;
            kintsugiQuadRings[idx].texture = selected ? texRingUlt : texRingNormal;
            kintsugiQuadRings[idx].color = selected
                ? new Color(1.00f, 0.88f, 0.62f, 0.90f)
                : new Color(0.89f, 0.76f, 0.52f, 0.66f);
            kintsugiQuadGlyphs[idx].fontSize = selected ? 20 : 18;
            kintsugiQuadGlyphs[idx].color = (lit || selected)
                ? Ui3ACanvasFactory.WarmGoldAccent
                : new Color(0.55f, 0.57f, 0.60f, 0.55f);

            // 2. 下方四枚无框「影画卷签」
            slipHalos[idx].enabled = selected;
            slipTopRules[idx].color = selected
                ? (lit ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.CinnabarAccent)
                : (lit ? new Color(0.88f, 0.77f, 0.53f, 0.48f) : new Color(1f, 1f, 1f, 0.14f));
            var rRt = slipTopRules[idx].rectTransform;
            rRt.sizeDelta = new Vector2(0f, selected ? 2f : 1f);

            slipTitles[idx].text = $"{QuadNumeralGlyphs[idx]} · {title}";
            slipTitles[idx].fontSize = selected ? 20 : 18;
            slipTitles[idx].color = selected
                ? Ui3ACanvasFactory.WarmGoldAccent
                : (lit ? Ui3ACanvasFactory.PureWhite : (available ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.StoneGrey));

            slipSubTxts[idx].text = statusLabel;
            slipSubTxts[idx].color = (lit || selected)
                ? new Color(0.76f, 0.64f, 0.42f, 0.95f)
                : Ui3ACanvasFactory.DimGrey;
        }

        void RefreshTalentInspector(SpellTalentId tid)
        {
            var def = SpellTalentCatalog.Get(tid);
            if (def == null) return;

            int r = SpellTalentCatalog.Rank(tid);
            bool prereq = SpellTalentCatalog.IsPrereqMet(tid);
            int nextCost = SpellTalentCatalog.GetNextCost(tid);

            nodeInspSealTxt.text = QuadNumeralGlyphs[Mathf.Clamp(selectedNodeSlot, 0, 3)];
            nodeInspTagTxt.text = $"影 画 第 {QuadNumeralGlyphs[Mathf.Clamp(selectedNodeSlot, 0, 3)]} 境   ·   {def.tag} ({r}/{def.maxRank})";
            nodeInspNameTxt.text = def.name;
            nodeInspDescTxt.text = def.desc + "\n\n<size=13><color=#8E8C86>（每点亮一境即以金缮熔金唤醒一幅残墨影画，随时可免费洗点）</color></size>";

            if (r >= def.maxRank)
            {
                bool allFour = tgtFullAwaken >= 0.99f;
                nodeInspPrereqTxt.text = allFour ? "四境全满 · 整幅壁画破墨觉醒落印" : "此境已修至圆满，对应影画象限已破墨显彩";
                nodeInspPrereqTxt.color = Ui3ACanvasFactory.WarmGoldAccent;
                nodeInspActionBtnTxt.text = allFour ? "四 境 圆 满   ·   化 境 已 启" : "此 境 已 修 至 圆 满";
            }
            else if (!prereq)
            {
                string reqMsg;
                if (def.requiredMainSkill != SkillId.None)
                    reqMsg = $"前置条件：需先将「{SkillBook.NameOf(def.requiredMainSkill)}」精研至 Lv.1 以上";
                else if (def.prereqB != SpellTalentId.None)
                    reqMsg = $"前置条件：点亮「{SpellTalentCatalog.Get(def.prereqA)?.name}」或「{SpellTalentCatalog.Get(def.prereqB)?.name}」任一即可";
                else
                    reqMsg = $"前置条件：需先点亮「{SpellTalentCatalog.Get(def.prereqA)?.name}」";
                nodeInspPrereqTxt.text = reqMsg;
                nodeInspPrereqTxt.color = Ui3ACanvasFactory.CinnabarAccent;
                nodeInspActionBtnTxt.text = "前 置 未 满 足";
            }
            else
            {
                bool enough = Progress.Essence >= nextCost;
                nodeInspPrereqTxt.text = enough
                    ? $"前置已达  ·  点亮此境即以熔金唤醒对应残墨影画"
                    : $"前置已达  ·  尚缺 {nextCost - Progress.Essence} 灵蕴（当前 {Progress.Essence}）";
                nodeInspPrereqTxt.color = enough ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
                nodeInspActionBtnTxt.text = $"灵 蕴 修 行   ·   {nextCost} 灵 蕴";
            }
        }

        // ═════════════════════════════════════════════════════════════════
        //  构建：游记页（影神图 · 九重任务志 · 舆图与影集）
        // ═════════════════════════════════════════════════════════════════
        void BuildJournalPage(RectTransform page)
        {
            // 顶部 3 子导航
            float sx = 88f;
            for (int i = 0; i < JournalSubNames.Length; i++)
            {
                int captured = i;
                var rt = Ui3ACanvasFactory.CreateRect(page, "JSub_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(sx, -156f), new Vector2(128f, 32f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    journalSubTab = captured;
                    Sfx.Skill();
                    RefreshJournalPage();
                });

                journalSubTexts[i] = Ui3ACanvasFactory.CreateText(rt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, JournalSubNames[i], Ui3ACanvasFactory.SerifBoldFont, 18,
                    Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
                journalSubLines[i] = Ui3ACanvasFactory.CreateImage(rt, "Line",
                    new Vector2(0f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, -4f), new Vector2(0f, 1.5f), Ui3ACanvasFactory.PureWhite);
                sx += 148f;
            }

            for (int i = 0; i < 3; i++)
            {
                journalSubPages[i] = Ui3ACanvasFactory.CreateRect(page, "JournalSubPage_" + i,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            }

            BuildBestiarySubPage(journalSubPages[0]);
            BuildQuestSubPage(journalSubPages[1]);
            BuildAtlasGallerySubPage(journalSubPages[2]);
        }

        void BuildBestiarySubPage(RectTransform sub)
        {
            // 左栏：影神图目录（每页 9 条）
            var listRoot = Ui3ACanvasFactory.CreateRect(sub, "BestiaryList",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -204f), new Vector2(360f, 640f));

            for (int i = 0; i < BestiaryPageSize; i++)
            {
                int captured = i;
                var rowBg = Ui3ACanvasFactory.CreateImage(listRoot, "BEntry_" + i,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, -i * 68f), new Vector2(0f, 62f), Color.clear, raycast: true);
                Ui3ACanvasFactory.CreateHairline(rowBg.transform, "Line",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);

                var bar = Ui3ACanvasFactory.CreateImage(rowBg.transform, "Bar",
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                bestiaryRowNames[i] = Ui3ACanvasFactory.CreateText(rowBg.transform, "Name",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f, -8f), new Vector2(-24f, 26f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                bestiaryRowRoles[i] = Ui3ACanvasFactory.CreateText(rowBg.transform, "Role",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f, 8f), new Vector2(-24f, 20f), "",
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var btn = rowBg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    int idx = bestiaryPageIdx * BestiaryPageSize + captured;
                    if (idx < bestiaryList.Count)
                    {
                        bestiarySelectedIdx = idx;
                        Sfx.Skill();
                        RefreshBestiarySubPage();
                    }
                });

                bestiaryRowBgs[i] = rowBg;
                bestiaryRowBars[i] = bar;
            }

            CreateInlinePillButton(sub, new Vector2(88f, -854f), new Vector2(92f, 30f), "‹ 上卷", () =>
            {
                if (bestiaryPageIdx > 0) { bestiaryPageIdx--; RefreshBestiarySubPage(); }
            });
            CreateInlinePillButton(sub, new Vector2(356f, -854f), new Vector2(92f, 30f), "下卷 ›", () =>
            {
                int maxP = Mathf.Max(0, (bestiaryList.Count - 1) / BestiaryPageSize);
                if (bestiaryPageIdx < maxP) { bestiaryPageIdx++; RefreshBestiarySubPage(); }
            });
            bestiaryPageTxt = Ui3ACanvasFactory.CreateText(sub, "BPageTxt",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(268f, -869f), new Vector2(140f, 24f), "1 / 2",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);

            // 中央：宋代工笔水墨《影神图》立绘展台（无厚重边框，四边羽化自然消融暗墨背景）
            bestiaryPortraitRaw = Ui3ACanvasFactory.CreateRawImage(sub, "BestiaryPortrait",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(494f, -24f), new Vector2(476f, 634f), null, Color.white);

            // 右侧：宋版书《影神图》原诗 + S 级志传 + 弱点档案
            var rightCol = Ui3ACanvasFactory.CreateRect(sub, "BestiaryChronicle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(1018f, -204f), new Vector2(-1106f, 700f));

            bestiaryTitleTxt = Ui3ACanvasFactory.CreateText(rightCol, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 34, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            bestiaryMetaTxt = Ui3ACanvasFactory.CreateText(rightCol, "Meta",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -48f), new Vector2(0f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            Ui3ACanvasFactory.CreateHairline(rightCol, "HLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -84f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // S 级原诗判词（暖金宋体）
            bestiaryPoemTxt = Ui3ACanvasFactory.CreateText(rightCol, "Poem",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -106f), new Vector2(0f, 108f), "",
                Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // S 级传记与九门轶事
            bestiaryChronicleTxt = Ui3ACanvasFactory.CreateText(rightCol, "Chronicle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -228f), new Vector2(0f, 320f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 底部朱砂竖标弱点与招式
            Ui3ACanvasFactory.CreateImage(rightCol, "WeakBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -574f), new Vector2(3f, 84f), Ui3ACanvasFactory.CinnabarAccent);
            bestiaryWeaknessTxt = Ui3ACanvasFactory.CreateText(rightCol, "Weakness",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -572f), new Vector2(-18f, 92f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);
        }

        void RefreshBestiarySubPage()
        {
            BestiaryCatalog.EnsureLoaded();
            NineHeavenNarrativeSTierCatalog.EnsureLoaded();
            AchievementTracker.EnsureInitialized();

            bestiaryList.Clear();
            var all = BestiaryCatalog.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) bestiaryList.Add(all[i]);

            int maxP = Mathf.Max(0, (bestiaryList.Count - 1) / BestiaryPageSize);
            bestiaryPageIdx = Mathf.Clamp(bestiaryPageIdx, 0, maxP);
            bestiaryPageTxt.text = $"{bestiaryPageIdx + 1} / {maxP + 1}";

            if (bestiaryList.Count == 0) return;
            bestiarySelectedIdx = Mathf.Clamp(bestiarySelectedIdx, 0, bestiaryList.Count - 1);

            int offset = bestiaryPageIdx * BestiaryPageSize;
            for (int i = 0; i < BestiaryPageSize; i++)
            {
                int idx = offset + i;
                bool valid = idx < bestiaryList.Count;
                bestiaryRowBgs[i].gameObject.SetActive(valid);
                if (!valid) continue;

                var m = bestiaryList[idx];
                bool sel = idx == bestiarySelectedIdx;
                int kills = AchievementTracker.GetMonsterKillCount(m.id);
                string badge = m.IsBoss ? "妖王" : (m.IsMiniBoss ? "精英" : "异兽");

                bestiaryRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Color.clear;
                bestiaryRowBars[i].enabled = sel;
                bestiaryRowNames[i].text = m.name;
                bestiaryRowNames[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
                bestiaryRowRoles[i].text = $"{badge}  ·  {m.title}  ·  伏妖 {kills}";
                bestiaryRowRoles[i].color = m.IsBoss ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
            }

            var cur = bestiaryList[bestiarySelectedIdx];
            var stier = NineHeavenNarrativeSTierCatalog.GetBestiaryChronicle(cur.id);

            Texture2D art = LoadBestiaryPortrait(cur.id);
            bestiaryPortraitRaw.texture = art;
            bestiaryPortraitRaw.enabled = art != null;

            bestiaryTitleTxt.text = cur.name;
            string zoneLabel = cur.zones != null && cur.zones.Length > 0 ? string.Join(" / ", cur.zones) : "九重天";
            string book = !string.IsNullOrEmpty(cur.sourceBook) ? cur.sourceBook : "《山海经 · 昆仑录》";
            bestiaryMetaTxt.text = $"{cur.title}    ·    出处：{book}    ·    现世：{zoneLabel}";

            if (stier != null && !string.IsNullOrEmpty(stier.poem))
                bestiaryPoemTxt.text = stier.poem;
            else
                bestiaryPoemTxt.text = !string.IsNullOrEmpty(cur.sourceQuote) ? $"「{cur.sourceQuote}」" : "「九门云雾深处，犹闻旧时金鼓。」";

            if (stier != null && !string.IsNullOrEmpty(stier.chronicle))
            {
                string anec = !string.IsNullOrEmpty(stier.anecdote) ? $"\n\n【九门轶事】\n{stier.anecdote}" : string.Empty;
                bestiaryChronicleTxt.text = stier.chronicle + anec;
            }
            else
            {
                bestiaryChronicleTxt.text = !string.IsNullOrEmpty(cur.visualDirection) ? cur.visualDirection : "九重天守护异兽。";
            }

            string moves = cur.moves != null && cur.moves.Length > 0 ? string.Join(" / ", cur.moves) : "近身扑击";
            string weak = !string.IsNullOrEmpty(cur.weakness) ? cur.weakness : "蓄力破韧与铜头铁臂弹反";
            bestiaryWeaknessTxt.text = $"<color=#F5F3EE>破敌要诀：</color>{weak}\n<color=#989A9C>已知招式：{moves}</color>";
        }

        Texture2D LoadBestiaryPortrait(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            if (bestiaryArtCache.TryGetValue(monsterId, out var cached)) return cached;

            // 14/14 完整统一羽化暗墨宋代工笔水墨《影神图》立绘（含第 14 幅第一幕鬼门锁魂判官 BEST_14_UnderworldBoss）
            Texture2D tex = null;
            if (string.Equals(monsterId, "MON_UW_GATE_WARDEN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(monsterId, "MON_UNDERWORLD_BOSS", StringComparison.OrdinalIgnoreCase))
            {
                tex = Resources.Load<Texture2D>("UI3A/Bestiary/BEST_14_UnderworldBoss");
            }
            if (tex == null)
            {
                tex = Resources.Load<Texture2D>("UI3A/Bestiary/" + monsterId)
                   ?? Resources.Load<Texture2D>("UI/Sanctum/Bestiary/" + monsterId);
            }

            bestiaryArtCache[monsterId] = tex;
            return tex;
        }

        /// <summary>手柄全流程操控「行囊 / 金缮神通 / 影神图 / 任务志」页签（0-GC）。</summary>
        void HandleEditorialGamepadInput()
        {
            int stepV = InputPromptAdapter.GetVerticalNavStep();
            int stepH = InputPromptAdapter.GetHorizontalNavStep();
            bool confirm = InputPromptAdapter.GetConfirmDown();
            bool altAction = Input.GetKeyDown(KeyCode.JoystickButton2); // X / □
            bool subCycle = Input.GetKeyDown(KeyCode.JoystickButton3);  // Y / △

            if (activeTab == UnifiedHubTab.Skills)
            {
                if (subCycle)
                {
                    skillSubTab = (skillSubTab + 1) % 3;
                    selectedSkillIdx = 0;
                    selectedNodeSlot = 0;
                    Sfx.UiTabTurn();
                    RefreshSkillsPage();
                    return;
                }
                if (stepV != 0)
                {
                    int maxCount = skillSubTab == 0 ? SkillBook.All.Length
                                 : (skillSubTab == 1 ? ClassicAbilities.Length : RuyiStances.Length);
                    selectedSkillIdx = (selectedSkillIdx + stepV + maxCount) % maxCount;
                    selectedNodeSlot = 0;
                    Sfx.UiClick();
                    RefreshSkillsPage();
                }
                if (stepH != 0)
                {
                    selectedNodeSlot = (selectedNodeSlot + stepH + 4) % 4;
                    Sfx.UiClick();
                    RefreshSkillsPage();
                }
                if (confirm)
                    OnSkillNodeActionClicked();
                else if (altAction && skillSubTab == 0)
                    OnSkillEquipClicked();
            }
            else if (activeTab == UnifiedHubTab.Bag)
            {
                if (subCycle)
                {
                    bagFilter = (bagFilter + 1) % BagFilterNames.Length;
                    bagPageIndex = 0;
                    selectedBagSlotIdx = -1;
                    Sfx.UiTabTurn();
                    RefreshBagPage();
                    return;
                }
                if ((stepH != 0 || stepV != 0) && filteredBagIndices.Count > 0)
                {
                    int curListIdx = filteredBagIndices.IndexOf(selectedBagSlotIdx);
                    if (curListIdx < 0) curListIdx = 0;
                    int delta = stepH + stepV * BagGridCols;
                    int nextListIdx = Mathf.Clamp(curListIdx + delta, 0, filteredBagIndices.Count - 1);
                    if (nextListIdx != curListIdx)
                    {
                        selectedBagSlotIdx = filteredBagIndices[nextListIdx];
                        bagPageIndex = nextListIdx / BagGridCells;
                        Sfx.UiClick();
                        RefreshBagPage();
                    }
                }
                if (confirm) OnBagPrimaryAction();
                else if (altAction) OnBagSecondaryAction();
            }
            else if (activeTab == UnifiedHubTab.Journal)
            {
                if (subCycle)
                {
                    journalSubTab = (journalSubTab + 1) % 3;
                    Sfx.UiTabTurn();
                    RefreshJournalPage();
                    return;
                }
                if (journalSubTab == 0 && bestiaryList.Count > 0 && stepV != 0)
                {
                    bestiarySelectedIdx = (bestiarySelectedIdx + stepV + bestiaryList.Count) % bestiaryList.Count;
                    bestiaryPageIdx = bestiarySelectedIdx / BestiaryPageSize;
                    Sfx.UiClick();
                    RefreshBestiarySubPage();
                }
                else if (journalSubTab == 1 && questFilteredList.Count > 0)
                {
                    if (stepV != 0)
                    {
                        questSelectedIdx = (questSelectedIdx + stepV + questFilteredList.Count) % questFilteredList.Count;
                        Sfx.UiClick();
                        RefreshQuestSubPage();
                    }
                    else if (confirm)
                    {
                        var q = questFilteredList[questSelectedIdx];
                        bool isTracked = QuestManager.TrackedQuestId == q.id;
                        QuestManager.SetTrackedQuest(isTracked ? "" : q.id);
                        Sfx.UiClick();
                        RefreshQuestSubPage();
                    }
                }
            }
        }

        // ── 九重任务志子页 ──
        void BuildQuestSubPage(RectTransform sub)
        {
            var leftCol = Ui3ACanvasFactory.CreateRect(sub, "QuestLeft",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -204f), new Vector2(540f, 680f));

            // 筛选：进行中 / 已完成
            BuildQuestFilterBtn(leftCol, 0, Vector2.zero, "进 行 中", out questFilterActiveTxt, out questFilterActiveLine);
            BuildQuestFilterBtn(leftCol, 1, new Vector2(124f, 0f), "已 完 成", out questFilterDoneTxt, out questFilterDoneLine);

            for (int i = 0; i < QuestPageSize; i++)
            {
                int captured = i;
                var rowBg = Ui3ACanvasFactory.CreateImage(leftCol, "QRow_" + i,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, -48f - i * 74f), new Vector2(0f, 68f), Color.clear, raycast: true);
                Ui3ACanvasFactory.CreateHairline(rowBg.transform, "Line",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);

                var bar = Ui3ACanvasFactory.CreateImage(rowBg.transform, "Bar",
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                questRowTitles[i] = Ui3ACanvasFactory.CreateText(rowBg.transform, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f, -10f), new Vector2(-24f, 28f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                questRowTags[i] = Ui3ACanvasFactory.CreateText(rowBg.transform, "Tag",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f, 10f), new Vector2(-24f, 20f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var btn = rowBg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (captured < questFilteredList.Count)
                    {
                        questSelectedIdx = captured;
                        Sfx.Skill();
                        RefreshQuestSubPage();
                    }
                });

                questRowBgs[i] = rowBg;
                questRowBars[i] = bar;
            }

            Ui3ACanvasFactory.CreateHairline(sub, "QuestMidRule",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(680f, -20f), new Vector2(1f, -310f), Ui3ACanvasFactory.HairlineFaint);

            // 右侧任务志传
            var rightCol = Ui3ACanvasFactory.CreateRect(sub, "QuestRight",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(736f, -204f), new Vector2(-824f, 680f));

            questDetailTitleTxt = Ui3ACanvasFactory.CreateText(rightCol, "QTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(0f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 32, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            questDetailMetaTxt = Ui3ACanvasFactory.CreateText(rightCol, "QMeta",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -48f), new Vector2(0f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            Ui3ACanvasFactory.CreateHairline(rightCol, "Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -84f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            questDetailBodyTxt = Ui3ACanvasFactory.CreateText(rightCol, "QBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -108f), new Vector2(0f, 150f), "",
                Ui3ACanvasFactory.SansMediumFont, 17, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            questDetailObjectivesTxt = Ui3ACanvasFactory.CreateText(rightCol, "QObj",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -280f), new Vector2(0f, 240f), "",
                Ui3ACanvasFactory.SansMediumFont, 17, Ui3ACanvasFactory.PureWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            questTrackBtn = CreateFullWidthActionBtn(rightCol, new Vector2(0f, -560f), new Vector2(280f, 48f), "设 为 当 前 追 踪", true, out questTrackBtnTxt, () =>
            {
                if (questSelectedIdx < 0 || questSelectedIdx >= questFilteredList.Count) return;
                var q = questFilteredList[questSelectedIdx];
                bool isTracked = QuestManager.TrackedQuestId == q.id;
                QuestManager.SetTrackedQuest(isTracked ? "" : q.id);
                Sfx.Unlock();
                Toast.Show(isTracked ? "已取消追踪" : $"正在追踪 · {q.title}", 1.4f);
                RefreshQuestSubPage();
            });
        }

        void BuildQuestFilterBtn(RectTransform parent, int mode, Vector2 pos, string label, out Text txt, out Image line)
        {
            var rt = Ui3ACanvasFactory.CreateRect(parent, "QF_" + mode,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(104f, 30f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { questFilterMode = mode; questSelectedIdx = 0; Sfx.Skill(); RefreshQuestSubPage(); });
            txt = Ui3ACanvasFactory.CreateText(rt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
            line = Ui3ACanvasFactory.CreateImage(rt, "Line", new Vector2(0f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(0f, 1.5f), Ui3ACanvasFactory.PureWhite);
        }

        void RefreshQuestSubPage()
        {
            QuestCatalog.EnsureLoaded();
            questFilterActiveTxt.color = questFilterMode == 0 ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            questFilterActiveLine.enabled = questFilterMode == 0;
            questFilterDoneTxt.color = questFilterMode == 1 ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            questFilterDoneLine.enabled = questFilterMode == 1;

            questFilteredList.Clear();
            var all = QuestCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null) continue;
                var st = QuestManager.GetState(q.id);
                if (questFilterMode == 0 && st == QuestProgressState.InProgress) questFilteredList.Add(q);
                else if (questFilterMode == 1 && st == QuestProgressState.Completed) questFilteredList.Add(q);
            }

            if (questFilteredList.Count == 0)
            {
                for (int i = 0; i < QuestPageSize; i++) questRowBgs[i].gameObject.SetActive(false);
                questDetailTitleTxt.text = questFilterMode == 0 ? "当前暂无进行中任务" : "尚未有已完成卷宗";
                questDetailMetaTxt.text = "九重天 · 自由探索";
                questDetailBodyTxt.text = "沿云阶登临九重天，与诸位星官及隐士对话即可承接主线《九门断史》与支线奇遇。";
                questDetailObjectivesTxt.text = string.Empty;
                questTrackBtn.gameObject.SetActive(false);
                return;
            }

            questSelectedIdx = Mathf.Clamp(questSelectedIdx, 0, questFilteredList.Count - 1);
            for (int i = 0; i < QuestPageSize; i++)
            {
                bool valid = i < questFilteredList.Count;
                questRowBgs[i].gameObject.SetActive(valid);
                if (!valid) continue;

                var q = questFilteredList[i];
                bool sel = i == questSelectedIdx;
                bool tracked = QuestManager.TrackedQuestId == q.id;
                questRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Color.clear;
                questRowBars[i].enabled = sel || tracked;
                questRowTitles[i].text = (tracked ? "[追踪] " : "") + q.title;
                questRowTitles[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
                questRowTags[i].text = $"{(q.IsMain ? "主线 · 九门断史" : "支线 · 奇遇")}   ·   {q.zoneId}";
            }

            var cur = questFilteredList[questSelectedIdx];
            questDetailTitleTxt.text = cur.title;
            questDetailMetaTxt.text = $"{(cur.IsMain ? "主线" : "支线")}    ·    区域：{cur.zoneId}";
            questDetailBodyTxt.text = !string.IsNullOrEmpty(cur.summary) ? cur.summary : "追寻九重天失落的旧史。";

            var sb = new System.Text.StringBuilder(256);
            if (cur.objectives != null)
            {
                var saveEntry = UnifiedSaveManager.FindQuestEntry(cur.id);
                for (int i = 0; i < cur.objectives.Length; i++)
                {
                    var obj = cur.objectives[i];
                    int curCnt = 0;
                    int need = Mathf.Max(1, obj.count);
                    bool done = questFilterMode == 1 || (saveEntry != null && saveEntry.state == QuestProgressState.Completed);
                    if (!done && saveEntry != null && saveEntry.objectives != null)
                    {
                        for (int k = 0; k < saveEntry.objectives.Count; k++)
                        {
                            if (saveEntry.objectives[k].objectiveId == obj.id)
                            {
                                curCnt = saveEntry.objectives[k].currentCount;
                                done = saveEntry.objectives[k].completed || curCnt >= need;
                                break;
                            }
                        }
                    }
                    string mark = done ? "<color=#7CD9A8>✓</color>" : "<color=#C6382C>◇</color>";
                    sb.Append($"{mark}  {obj.description}");
                    if (need > 1) sb.Append($"  ({Mathf.Min(curCnt, need)} / {need})");
                    sb.Append('\n');
                }
            }
            questDetailObjectivesTxt.text = sb.ToString();

            bool canTrack = questFilterMode == 0;
            questTrackBtn.gameObject.SetActive(canTrack);
            if (canTrack)
                questTrackBtnTxt.text = QuestManager.TrackedQuestId == cur.id ? "取 消 当 前 追 踪" : "设 为 当 前 追 踪";
        }

        // ── 成就志与舆图影集子页（完整 12 项功业成就 + 舆图/影集速达栏，零 GC 预分配） ──
        void BuildAtlasGallerySubPage(RectTransform sub)
        {
            // 顶栏左侧：紧凑速达条（三界山河舆图 + 影集典藏）
            CreateInlinePillButton(sub, new Vector2(88f, -206f), new Vector2(228f, 44f), "三界山河舆图  [M]",
                () => { Close(); WorldMapUI.Instance?.Open(); });
            CreateInlinePillButton(sub, new Vector2(332f, -206f), new Vector2(246f, 44f), "影集典藏 · 十部映画",
                () => { Close(); CinematicGalleryUI.OpenGallery(0); });

            // 顶栏右侧：总成就进度与累计伏妖统计
            journalAchSummaryTxt = Ui3ACanvasFactory.CreateText(sub, "AchSummary",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(604f, -206f), new Vector2(-692f, 44f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight, addShadow: false);

            Ui3ACanvasFactory.CreateHairline(sub, "AchTopRule",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -264f), new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 2 列 × 7 行 = 14 槽宋版高定功业成就卡（完整容纳 13 项：序幕鬼门判官 + 秘境/主线 + 6 项战斗专精）
            for (int i = 0; i < AchievementCardSlots; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x = col == 0 ? 88f : 992f;
                float y = -276f - row * 82f;

                var card = Ui3ACanvasFactory.CreateImage(sub, "AchCard_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(840f, 74f), Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineFaint, 1f);

                var bar = Ui3ACanvasFactory.CreateImage(card.transform, "Bar",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                var sealBg = Ui3ACanvasFactory.CreateImage(card.transform, "Seal",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f), new Vector2(42f, 42f), new Color(0.14f, 0.15f, 0.17f, 0.90f));
                Ui3ACanvasFactory.CreateBorderFrame(sealBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                var sealTxt = Ui3ACanvasFactory.CreateText(sealBg.transform, "S",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, "未",
                    Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);

                var titleTxt = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(76f, -10f), new Vector2(-280f, 30f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                var descTxt = Ui3ACanvasFactory.CreateText(card.transform, "Desc",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(76f, 12f), new Vector2(-280f, 26f), "",
                    Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var rewardTxt = Ui3ACanvasFactory.CreateText(card.transform, "Reward",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-18f, 0f), new Vector2(210f, 44f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight, addShadow: false, wrap: true);

                achCardRoots[i] = card.gameObject;
                achCardBgs[i] = card;
                achCardBars[i] = bar;
                achSealBgs[i] = sealBg;
                achSealTxts[i] = sealTxt;
                achTitleTxts[i] = titleTxt;
                achDescTxts[i] = descTxt;
                achRewardTxts[i] = rewardTxt;
            }
        }

        void RefreshAchievementsSubPage()
        {
            AchievementTracker.FillAllDisplayEntries(achDisplayList);
            AchievementTracker.GetTotalProgress(out int totalDone, out int totalAll);
            AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);
            AchievementTracker.GetCombatMasteryProgress(out int combatDone, out int combatTotal);

            if (journalAchSummaryTxt != null)
            {
                journalAchSummaryTxt.text =
                    $"昆仑功业成就  {totalDone} / {totalAll}    ·    秘境异兽  {optDone}/{optTotal}    ·    战斗专精  {combatDone}/{combatTotal}    ·    累计伏妖 {SkillProgress.Kills} 只";
            }

            for (int i = 0; i < AchievementCardSlots; i++)
            {
                bool has = i < achDisplayList.Count;
                if (achCardRoots[i] != null) achCardRoots[i].SetActive(has);
                if (!has) continue;

                var e = achDisplayList[i];
                achCardBgs[i].color = e.unlocked
                    ? (e.isGrand ? new Color(0.14f, 0.10f, 0.06f, 0.92f) : new Color(0.08f, 0.10f, 0.11f, 0.90f))
                    : new Color(0.035f, 0.045f, 0.055f, 0.72f);
                achCardBars[i].enabled = e.unlocked;
                achCardBars[i].color = e.isGrand ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.CinnabarAccent;

                achSealBgs[i].color = e.unlocked
                    ? (e.isGrand ? new Color(0.68f, 0.48f, 0.14f, 0.95f) : Ui3ACanvasFactory.CinnabarAccent)
                    : new Color(0.10f, 0.12f, 0.14f, 0.85f);
                achSealTxts[i].text = e.unlocked ? "成" : "未";
                achSealTxts[i].color = e.unlocked ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;

                achTitleTxts[i].text = $"[{e.category}]  {e.title}";
                achTitleTxts[i].color = e.unlocked
                    ? (e.isGrand ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.PureWhite)
                    : Ui3ACanvasFactory.SoftWhite;
                achDescTxts[i].text = e.desc;
                achDescTxts[i].color = e.unlocked ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.StoneGrey;
                achRewardTxts[i].text = e.unlocked ? ("已达  ·  " + e.reward) : ("未解  ·  " + e.reward);
                achRewardTxts[i].color = e.unlocked ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.DimGrey;
            }
        }

        void RefreshJournalPage()
        {
            journalSubTab = Mathf.Clamp(journalSubTab, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                bool sel = i == journalSubTab;
                journalSubTexts[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                journalSubLines[i].enabled = sel;
                journalSubPages[i].gameObject.SetActive(sel);
            }

            if (journalSubTab == 0) RefreshBestiarySubPage();
            else if (journalSubTab == 1) RefreshQuestSubPage();
            else RefreshAchievementsSubPage();
        }

        // ═════════════════════════════════════════════════════════════════
        //  公用小组件与配色辅助
        // ═════════════════════════════════════════════════════════════════
        static Texture2D LoadCachedTex(Dictionary<string, Texture2D> cache, string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (cache.TryGetValue(resPath, out var t)) return t;
            t = Resources.Load<Texture2D>(resPath);
            cache[resPath] = t;
            return t;
        }

        static Color ResolveRarityColor(int rarity)
        {
            switch (rarity)
            {
                case 1: return Ui3ACanvasFactory.KunlunCyan;
                case 2: return Ui3ACanvasFactory.WarmGoldAccent;
                case 3: return Ui3ACanvasFactory.CinnabarAccent;
                default: return Ui3ACanvasFactory.HairlineSoft;
            }
        }

        static string GetRarityLabel(int rarity)
        {
            switch (rarity)
            {
                case 1: return "精 良";
                case 2: return "仙 品";
                case 3: return "神 珍";
                default: return "凡 品";
            }
        }

        static string GetItemTypeLabel(ItemType t)
        {
            switch (t)
            {
                case ItemType.Consumable: return "丹药";
                case ItemType.Weapon: return "兵器";
                case ItemType.Helm: return "头冠";
                case ItemType.Armor: return "衣甲";
                case ItemType.Bracer: return "护腕";
                case ItemType.Boots: return "战靴";
                case ItemType.Charm: return "珍玩";
                case ItemType.KeyItem: return "秘钥";
                case ItemType.Collectible: return "典籍";
                default: return "灵材";
            }
        }

        Button CreateInlinePillButton(Transform parent, Vector2 topLeftPos, Vector2 size, string label, Action onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, "PillBtn_" + label,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                topLeftPos, size, Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(bg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        Button CreateFullWidthActionBtn(Transform parent, Vector2 topLeftPos, Vector2 size, string label, bool primary, out Text txtOut, Action onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, "ActBtn_" + label,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                topLeftPos, size, primary ? Ui3ACanvasFactory.SelectedFrost : Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, primary ? Ui3ACanvasFactory.HairlineBright : Ui3ACanvasFactory.HairlineSoft, 1f);
            if (primary)
                Ui3ACanvasFactory.CreateImage(bg.transform, "CinnabarTop",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);

            txtOut = Ui3ACanvasFactory.CreateText(bg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 18,
                primary ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);

            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }
    }
}
