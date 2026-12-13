using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Abilities;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 技能界面（B2 东方暗金水墨 · 弧形星宿罗盘版）：
    /// - 右下角：三星拱月弧形罗盘，[R] 十二星宿大罗盘居右下主位，[E][Q][F] 沿星轨弧线环绕；
    /// - 实时扇形冷却遮罩 / 缺蓝充能弧 / 快捷键标识；
    /// - 按 Tab 或点击「技能装配」打开暗金水墨装配与强化弹窗。
    /// </summary>
    public class SkillHUD : MonoBehaviour
    {
        public SkillLoadout loadout;

        [Header("配色")]
        public Color panel = new Color(0.06f, 0.05f, 0.05f, 0.88f);
        public Color gold = new Color(0.94f, 0.76f, 0.32f);
        public Color textLight = new Color(0.95f, 0.91f, 0.83f);
        public Color dim = new Color(0.55f, 0.5f, 0.45f);

        readonly InkGoldUI.RadialOverlay[] overlays = new InkGoldUI.RadialOverlay[SkillLoadout.SlotCount];
        readonly float[] lastCooldowns = new float[SkillLoadout.SlotCount];
        readonly float[] castFlashUntil = new float[SkillLoadout.SlotCount];

        bool open;
        InventoryUI invUi;
        public bool IsOpen { get { return open; } }
        public static bool IsPanelOpen { get; private set; }

        // V3.1 右下极简哑光神通格 UGUI 缓存（零每帧 GC）
        Canvas skillBarCanvas;
        CanvasGroup skillBarGroup;
        readonly RawImage[] uguiSlotIcons = new RawImage[4];
        readonly Image[] uguiSlotCdDim = new Image[4];
        readonly Text[] uguiSlotCdTxt = new Text[4];
        readonly Text[] uguiSlotKeyTxt = new Text[4];
        readonly Text[] uguiSlotNameTxt = new Text[4];
        readonly SkillId[] lastUguiSkillIds = new SkillId[4];
        readonly string[] lastUguiCdTexts = { "", "", "", "" };
        static readonly string[] SlotKeys = { "E", "Q", "F", "R" };

        // V3.1 右下极简西游奇术四槽（[Z]定 / [X]妄 / [T]刚 / [H]安，全线接入单色银金符印徽章、零多余 Canvas、零每帧 GC）
        readonly GameObject[] classicSlotRoots = new GameObject[4];
        readonly Image[] classicSlotTopBars = new Image[4];
        readonly Image[] classicSlotCdDims = new Image[4];
        readonly RawImage[] classicSlotIcons = new RawImage[4];
        readonly Text[] classicSlotCdTxts = new Text[4];
        readonly int[] lastClassicCdDeci = { -1, -1, -1, -1 };
        static readonly string[] ClassicKeys = { "Z", "X", "T", "H" };

        Damageable cachedHp;
        ManaPool cachedMp;

        // 按 B2 效果图的弧线排版：E(0) -> Q(1) -> F(3) -> 大招主罗盘 R(2)
        static readonly int[] DrawOrder = { 0, 1, 3, 2 };

        public void Close()
        {
            if (!open) return;
            open = false;
            IsPanelOpen = false;
            InkGoldUI.NotifyModalClosed();
        }

        public void Open()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Skills);
                return;
            }
            if (open) return;
            open = true;
            IsPanelOpen = true;

            if (invUi == null) invUi = FindObjectOfType<InventoryUI>();
            if (invUi != null && invUi.IsOpen) invUi.Close();

            InkGoldUI.SyncCursorState();
        }

        void Awake()
        {
            IsPanelOpen = false;
            for (int i = 0; i < overlays.Length; i++)
                overlays[i] = new InkGoldUI.RadialOverlay();
            if (!Application.isBatchMode) EnsureV3SkillBarUgui();
        }

        void Start()
        {
            if (loadout == null) loadout = FindObjectOfType<SkillLoadout>();
            if (loadout != null)
            {
                cachedHp = loadout.GetComponent<Damageable>();
                cachedMp = loadout.GetComponent<ManaPool>();
            }
        }

        void EnsureV3SkillBarUgui()
        {
            if (skillBarCanvas != null) return;
            skillBarCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_SkillBarCanvas",
                Ui3ACanvasFactory.SortHudBase + 7, interactive: false, out skillBarGroup);
            skillBarGroup.alpha = 0f;
            skillBarCanvas.enabled = false;

            // 大太阳第一重亮石板 / T5 暴雪白崖 / T9 亮云海可读性柔和径向暗晕（alpha 0.38，边缘 100% 透明无可见轮廓）
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(skillBarCanvas.transform, "SkillClusterReadabilityHalo",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-14f, 6f), new Vector2(544f, 286f), maxAlpha: 0.38f);

            // 与 [Y] 法宝格 (x=-56, w=64, y=64) 留足呼吸间距（步距拉宽 8px：68 → 76px）：x = -402, -326, -250, -174
            Texture2D[] defaultIcons =
            {
                Ui3ACanvasFactory.V3IconDash,
                Ui3ACanvasFactory.V3IconBind,
                Ui3ACanvasFactory.V3IconBell,
                Ui3ACanvasFactory.V3IconSweep
            };
            for (int dIdx = 0; dIdx < 4; dIdx++)
            {
                float xOff = -402f + dIdx * 76f;
                var root = Ui3ACanvasFactory.CreateRect(skillBarCanvas.transform, "V3SkillSlot_" + dIdx,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(xOff, 64f), new Vector2(54f, 78f));

                var box = Ui3ACanvasFactory.CreateImage(root, "Box",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(54f, 54f), Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(box.transform, Ui3ACanvasFactory.HairlineSoft, 1f);

                uguiSlotIcons[dIdx] = Ui3ACanvasFactory.CreateRawImage(box.transform, "Icon",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(36f, 36f), defaultIcons[dIdx], Color.white);

                uguiSlotCdDim[dIdx] = Ui3ACanvasFactory.CreateImage(box.transform, "CdDim",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    new Color(0.03f, 0.04f, 0.05f, 0.72f));
                uguiSlotCdDim[dIdx].type = Image.Type.Filled;
                uguiSlotCdDim[dIdx].fillMethod = Image.FillMethod.Vertical;
                uguiSlotCdDim[dIdx].fillOrigin = (int)Image.OriginVertical.Bottom;
                uguiSlotCdDim[dIdx].fillAmount = 0f;

                uguiSlotCdTxt[dIdx] = Ui3ACanvasFactory.CreateText(box.transform, "CdTxt",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, "",
                    Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

                var keyBg = Ui3ACanvasFactory.CreateImage(box.transform, "KeyBg",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    Vector2.zero, new Vector2(19f, 18f), new Color(0.04f, 0.048f, 0.055f, 0.94f));
                Ui3ACanvasFactory.CreateBorderFrame(keyBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                uguiSlotKeyTxt[dIdx] = Ui3ACanvasFactory.CreateText(keyBg.transform, "Key",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, SlotKeys[dIdx],
                    Ui3ACanvasFactory.SansMediumFont, 11, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

                uguiSlotNameTxt[dIdx] = Ui3ACanvasFactory.CreateText(root, "Name",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 1f), new Vector2(74f, 18f), "", Ui3ACanvasFactory.SansMediumFont, 12,
                    Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: true);
                lastUguiSkillIds[dIdx] = (SkillId)(-1);
            }

            // 上排齐整排列：西游奇术常驻直触四槽（[Z]定 / [X]妄 / [T]刚 / [H]安），步距 76px、纵向留出 8px 呼吸距
            for (int cIdx = 0; cIdx < 4; cIdx++)
            {
                float xOff = -402f + cIdx * 76f;
                var cRoot = Ui3ACanvasFactory.CreateRect(skillBarCanvas.transform, "V3ClassicSlot_" + cIdx,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(xOff, 160f), new Vector2(54f, 44f));

                var cBox = Ui3ACanvasFactory.CreateImage(cRoot, "Box",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(cBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);

                classicSlotTopBars[cIdx] = Ui3ACanvasFactory.CreateImage(cBox.transform, "TopBar",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.HairlineSoft);

                classicSlotIcons[cIdx] = Ui3ACanvasFactory.CreateRawImage(cBox.transform, "Icon",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-2f, 1f), new Vector2(32f, 32f), Ui3ACanvasFactory.GetV3ClassicIcon(cIdx), Color.white);

                classicSlotCdDims[cIdx] = Ui3ACanvasFactory.CreateImage(cBox.transform, "CdDim",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    new Color(0.03f, 0.04f, 0.05f, 0.74f));
                classicSlotCdDims[cIdx].type = Image.Type.Filled;
                classicSlotCdDims[cIdx].fillMethod = Image.FillMethod.Vertical;
                classicSlotCdDims[cIdx].fillOrigin = (int)Image.OriginVertical.Bottom;
                classicSlotCdDims[cIdx].fillAmount = 0f;

                classicSlotCdTxts[cIdx] = Ui3ACanvasFactory.CreateText(cBox.transform, "CdTxt",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

                var cKeyBg = Ui3ACanvasFactory.CreateImage(cBox.transform, "KeyBg",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    Vector2.zero, new Vector2(18f, 16f), new Color(0.04f, 0.048f, 0.055f, 0.94f));
                Ui3ACanvasFactory.CreateBorderFrame(cKeyBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                Ui3ACanvasFactory.CreateText(cKeyBg.transform, "Key",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, ClassicKeys[cIdx],
                    Ui3ACanvasFactory.SansMediumFont, 10, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

                classicSlotRoots[cIdx] = cRoot.gameObject;
                classicSlotRoots[cIdx].SetActive(false);
            }

            // 底部极克制总卷提示
            Ui3ACanvasFactory.CreateText(skillBarCanvas.transform, "HubHint",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-56f, 18f), new Vector2(240f, 18f), "[Esc / I] 披挂与总卷",
                Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleRight);
        }

        void UpdateV3SkillBarUgui()
        {
            if (skillBarCanvas == null) return;
            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || loadout == null
                     || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen || MainMenu.IsOpen;
            if (skillBarCanvas.enabled == hide) skillBarCanvas.enabled = !hide;
            if (hide) return;

            bool anyCd = false;
            var combat = loadout.combat;
            for (int dIdx = 0; dIdx < 4; dIdx++)
            {
                int slotIdx = DrawOrder[dIdx];
                SkillId id = loadout.slots[slotIdx];
                if (id != lastUguiSkillIds[dIdx])
                {
                    lastUguiSkillIds[dIdx] = id;
                    var info = id != SkillId.None ? SkillBook.Get(id) : null;
                    uguiSlotNameTxt[dIdx].text = info != null ? info.name : "未装配";
                    var tex = ResolveV3SkillIcon(id, dIdx);
                    if (tex != null) uguiSlotIcons[dIdx].texture = tex;
                    uguiSlotIcons[dIdx].color = id != SkillId.None ? Color.white : new Color(1f, 1f, 1f, 0.25f);
                }

                float cdRem = (combat != null && id != SkillId.None) ? combat.CooldownOf(id) : 0f;
                float cdMax = MaxCooldownOf(combat, id);
                bool onCd = cdRem > 0.05f;
                if (onCd) anyCd = true;

                uguiSlotCdDim[dIdx].fillAmount = onCd ? Mathf.Clamp01(cdRem / Mathf.Max(0.1f, cdMax)) : 0f;
                string cdStr = onCd ? (cdRem >= 10f ? Mathf.CeilToInt(cdRem).ToString() : cdRem.ToString("0.0")) : "";
                if (cdStr != lastUguiCdTexts[dIdx])
                {
                    lastUguiCdTexts[dIdx] = cdStr;
                    uguiSlotCdTxt[dIdx].text = cdStr;
                }
            }

            // 同步更新上排 4 个西游奇术直触槽（[Z]定 / [X]妄 / [T]刚 / [H]安）
            var imm = ImmobilizeAbility.Instance;
            if (UpdateOneClassicSlot(0, imm != null && imm.IsUnlocked(), imm != null && imm.IsTargetFrozen,
                imm != null ? imm.CooldownRemaining : 0f, imm != null ? imm.cooldown : 11f)) anyCd = true;

            var eyes = FieryEyesAbility.Instance;
            if (UpdateOneClassicSlot(1, eyes != null && eyes.IsUnlocked(), eyes != null && eyes.IsActive,
                eyes != null ? eyes.CooldownRemaining : 0f, eyes != null ? eyes.cooldown : 13f)) anyCd = true;

            var iron = IronBodyAbility.Instance;
            if (UpdateOneClassicSlot(2, iron != null && iron.IsUnlocked(), iron != null && iron.IsParrying,
                iron != null ? iron.CooldownRemaining : 0f, iron != null ? iron.cooldown : 9f)) anyCd = true;

            var safe = SafeCircleAbility.Instance;
            if (UpdateOneClassicSlot(3, safe != null && safe.IsUnlocked(), safe != null && safe.IsCircleActive,
                safe != null ? safe.CooldownRemaining : 0f, safe != null ? safe.cooldown : 18f)) anyCd = true;

            skillBarGroup.alpha = HudImmersionCoordinator.GetCombatHudAlpha(cachedHp, cachedMp, anyCd);
        }

        bool UpdateOneClassicSlot(int idx, bool unlocked, bool activeNow, float cdRem, float cdMax)
        {
            var root = classicSlotRoots[idx];
            if (root == null) return false;
            if (root.activeSelf != unlocked) root.SetActive(unlocked);
            if (!unlocked) return false;

            bool onCd = cdRem > 0.05f;
            classicSlotCdDims[idx].fillAmount = onCd ? Mathf.Clamp01(cdRem / Mathf.Max(0.5f, cdMax)) : 0f;
            classicSlotTopBars[idx].color = activeNow
                ? Ui3ACanvasFactory.CinnabarAccent
                : (onCd ? Ui3ACanvasFactory.HairlineFaint : Ui3ACanvasFactory.WarmGoldAccent);
            classicSlotIcons[idx].color = activeNow
                ? Ui3ACanvasFactory.WarmGoldAccent
                : (onCd ? new Color(0.55f, 0.56f, 0.58f, 0.48f) : Color.white);

            int deci = onCd ? Mathf.CeilToInt(cdRem * 10f) : 0;
            if (deci != lastClassicCdDeci[idx])
            {
                lastClassicCdDeci[idx] = deci;
                classicSlotCdTxts[idx].text = onCd
                    ? (cdRem >= 10f ? Mathf.CeilToInt(cdRem).ToString() : cdRem.ToString("0.0"))
                    : string.Empty;
            }
            return activeNow || onCd;
        }

        static Texture2D ResolveV3SkillIcon(SkillId id, int slotFallback)
        {
            switch (id)
            {
                case SkillId.FlameDash: return Ui3ACanvasFactory.V3IconDash;
                case SkillId.EyeBeam: return Ui3ACanvasFactory.V3IconBind;
                case SkillId.SeventyTwo: return Ui3ACanvasFactory.V3IconBell;
                case SkillId.FlameStorm:
                case SkillId.FireDemonSlash: return Ui3ACanvasFactory.V3IconSweep;
                default:
                    if (slotFallback == 0) return Ui3ACanvasFactory.V3IconDash;
                    if (slotFallback == 1) return Ui3ACanvasFactory.V3IconBind;
                    if (slotFallback == 2) return Ui3ACanvasFactory.V3IconBell;
                    return Ui3ACanvasFactory.V3IconSweep;
            }
        }

        void OnDestroy()
        {
            bool wasOpen = open || IsPanelOpen;
            open = false;
            IsPanelOpen = false;
            if (wasOpen) InkGoldUI.SyncCursorState();
        }

        void Update()
        {
            UpdateV3SkillBarUgui();
            if (MainMenu.IsOpen || GameFlow.IsModalOpen || Alchemy.IsOpen || LoreReaderUI.IsOpen || GuideSystem.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.V))
            {
                if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                {
                    NineHeavenUnifiedHubUI.EnsureExists().ToggleTab(UnifiedHubTab.Skills);
                    return;
                }
                if (open) Close(); else Open();
            }
            if (open) InkGoldUI.SyncCursorState();
        }

        void OnGUI()
        {
            if (MainMenu.IsOpen) return;
            if (loadout == null) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.58f, 2f);

            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback && !InkGoldUI.IsAnyModalOpen) DrawSlots(s);
            if (open) GUI.depth = -30;
            if (open) DrawPanel(s);
        }

        static float MaxCooldownOf(TravelCombat combat, SkillId id)
        {
            if (combat == null) return 6f;
            switch (id)
            {
                case SkillId.FlameDash: return Mathf.Max(0.5f, combat.dashCooldown);
                case SkillId.EyeBeam: return Mathf.Max(0.5f, combat.eyeCooldown);
                case SkillId.FlameStorm: return Mathf.Max(0.5f, combat.skillCooldown);
                case SkillId.SeventyTwo: return Mathf.Max(0.5f, combat.seventyTwoCooldown);
                case SkillId.FireDemonSlash: return 15f;
                case SkillId.CloudSomersault: return 10f;
                default: return 6f;
            }
        }

        Vector2 SlotCenter(int slotIndex, float s)
        {
            switch (slotIndex)
            {
                case 0: return new Vector2(Screen.width - 532f * s, Screen.height - 112f * s); // E
                case 1: return new Vector2(Screen.width - 414f * s, Screen.height - 160f * s); // Q
                case 3: return new Vector2(Screen.width - 288f * s, Screen.height - 186f * s); // F
                default: return new Vector2(Screen.width - 128f * s, Screen.height - 148f * s); // R 大招主罗盘
            }
        }

        static void DrawArcCurve(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float thickness, Color col)
        {
            Color old = GUI.color;
            GUI.color = col;
            Vector2[] anchors = { p0, p1, p2, p3 };
            float half = thickness * 0.5f;
            for (int seg = 0; seg < anchors.Length - 1; seg++)
            {
                Vector2 a = anchors[seg];
                Vector2 b = anchors[seg + 1];
                // 轻度向外拱起，衔接平滑
                Vector2 mid = (a + b) * 0.5f + new Vector2(-6f, -14f);
                const int steps = 18;
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    float it = 1f - t;
                    Vector2 pt = it * it * a + 2f * it * t * mid + t * t * b;
                    GUI.DrawTexture(new Rect(pt.x - half, pt.y - half, thickness, thickness), Texture2D.whiteTexture);
                }
            }
            GUI.color = old;
        }

        int selectedSkill;
        int selectedClassicAbility; // 0=主脉络六招, 1=[T] 铜头铁臂, 2=[H] 安身法
        static Texture2D ironBodyArtTex;
        static Texture2D safeCircleArtTex;
        static readonly System.Collections.Generic.Dictionary<SkillId, Texture2D> skillArtCache
            = new System.Collections.Generic.Dictionary<SkillId, Texture2D>();

        // 6 个核心神通在左区「招式进化脉络」中的归一化布局坐标 (x=0..1, y=0..1 自左下起手流向右上终极绝学)
        static readonly Vector2[] LineageNodeUV =
        {
            new Vector2(0.15f, 0.78f), // 0: 缩地神行 (FlameDash · 起手根基)
            new Vector2(0.36f, 0.36f), // 1: 火眼金睛 (EyeBeam · 上路进阶)
            new Vector2(0.46f, 0.64f), // 2: 棒扫八荒 (FlameStorm · 中路进阶)
            new Vector2(0.64f, 0.24f), // 3: 身外身法 (SeventyTwo · 变化高阶)
            new Vector2(0.84f, 0.42f), // 4: 腾云九击 (FireDemonSlash · 终极绝学)
            new Vector2(0.70f, 0.78f), // 5: 筋斗云   (CloudSomersault · 御云身法)
        };

        // 脉络气脉连线（起手 → 进阶 → 终极绝学）
        static readonly int[,] LineageEdges =
        {
            { 0, 1 },
            { 0, 2 },
            { 1, 3 },
            { 2, 3 },
            { 2, 5 },
            { 3, 4 },
            { 2, 4 },
            { 5, 4 }
        };

        static Texture2D GetSkillArt(SkillInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.artResource)) return null;
            if (skillArtCache.TryGetValue(info.id, out var tex)) return tex;
            tex = Resources.Load<Texture2D>(info.artResource);
            skillArtCache[info.id] = tex;
            return tex;
        }

        static void DrawMeridianCurve(Vector2 a, Vector2 b, float arch, Color glowCol, Color coreCol, float s)
        {
            Vector2 mid = (a + b) * 0.5f;
            Vector2 dir = (b - a).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2 ctrl = mid + perp * arch;
            const int steps = 26;
            float glowSz = 5.5f * s;
            float coreSz = 2.0f * s;

            Color old = GUI.color;
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float it = 1f - t;
                Vector2 pt = it * it * a + 2f * it * t * ctrl + t * t * b;
                GUI.color = glowCol;
                GUI.DrawTexture(new Rect(pt.x - glowSz * 0.5f, pt.y - glowSz * 0.5f, glowSz, glowSz), InkGoldUI.SoftHaloTexture);
                GUI.color = coreCol;
                GUI.DrawTexture(new Rect(pt.x - coreSz * 0.5f, pt.y - coreSz * 0.5f, coreSz, coreSz), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        void DrawSlots(float s)
        {
            s=InkGoldUI.FitScale;
            InkGoldUI.DrawInkBrushBack(new Rect(Screen.width-392*s,Screen.height-141*s,356*s,26*s), new Color(0.028f,0.042f,0.050f,0.68f));
            InkGoldUI.DrawText(new Rect(Screen.width-412*s,Screen.height-139*s,368*s,24*s),
                "V 神通 · B 行囊 · M 山河图 · K 异兽录", InkGoldUI.ScrollFont, Mathf.RoundToInt(14.5f*s),
                InkGoldUI.Ivory,TextAnchor.MiddleRight);

            // 4. 逐一绘制 4 个罗盘技能槽
            for (int dIdx = 0; dIdx < DrawOrder.Length; dIdx++)
            {
                int slotIdx = DrawOrder[dIdx];
                SkillId id = loadout.slots[slotIdx];
                bool isUlt = (slotIdx == 2); // R 位为主大招罗盘
                float rad = (isUlt ? 32f : 28f) * s;
                Vector2 center = new Vector2(Screen.width-(305-78*dIdx)*s,Screen.height-79*s);

                float iconSize = rad * 1.86f;
                Rect iconR = new Rect(center.x - iconSize * 0.5f, center.y - iconSize * 0.5f, iconSize, iconSize);

                InkGoldUI.DrawInkRing(new Rect(center.x - rad, center.y - rad, rad * 2f, rad * 2f), isUlt);
                iconR = new Rect(center.x - rad * 0.72f, center.y - rad * 0.72f, rad * 1.44f, rad * 1.44f);
                bool flash = Time.time < castFlashUntil[slotIdx];
                Texture2D iconTex = InkGoldUI.SkillIconTex(id);
                if (id != SkillId.None) InkGoldUI.DrawTinted(iconR, iconTex, flash ? new Color(1.18f, 1.12f, 0.96f, 1f) : new Color(0.86f, 0.83f, 0.78f, 0.90f));

                // 冷却与耗蓝状态
                float cd = (id != SkillId.None && loadout.combat != null) ? loadout.combat.CooldownOf(id) : 0f;
                if (cd > lastCooldowns[slotIdx] + 0.4f) castFlashUntil[slotIdx] = Time.time + 0.25f;
                lastCooldowns[slotIdx] = cd;

                var info = id != SkillId.None ? SkillBook.Get(id) : null;
                float cost = info != null ? Progress.SkillManaCost(id) : 0f;
                bool enough = loadout.combat == null || loadout.combat.mana == null || loadout.combat.mana.Has(cost);

                if (id != SkillId.None)
                {
                    if (cd > 0.05f)
                    {
                        float maxCd = MaxCooldownOf(loadout.combat, id);
                        Texture2D ovTex = overlays[slotIdx].UpdateAndGet(cd / maxCd, true);
                        InkGoldUI.DrawTex(iconR, ovTex);
                        InkGoldUI.DrawText(iconR, cd >= 1f ? cd.ToString("0.0") : cd.ToString("0.1"),
                                           InkGoldUI.SansFont, Mathf.RoundToInt((isUlt ? 29f : 24f) * s),
                                           InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                    }
                    else if (!enough && loadout.combat != null && loadout.combat.mana != null)
                    {
                        float manaFrac = cost > 0.01f ? loadout.combat.mana.Current / cost : 0f;
                        Texture2D ovTex = overlays[slotIdx].UpdateAndGet(manaFrac, false);
                        InkGoldUI.DrawTex(iconR, ovTex);
                    }
                }

                Rect keyR = new Rect(center.x-20*s,center.y+rad+2*s,40*s,16*s);
                InkGoldUI.DrawText(keyR, SkillLoadout.SlotLabels[slotIdx], InkGoldUI.SansFont,
                                   Mathf.RoundToInt(13f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, false);

                // 下方技能名称与蓝耗
                float labelY = center.y + rad + 17f * s;
                if (id == SkillId.None)
                {
                    InkGoldUI.DrawText(new Rect(center.x - 60f * s, labelY, 120f * s, 22f * s),
                                       "未装配", InkGoldUI.KaiFont, Mathf.RoundToInt(14f * s),
                                       InkGoldUI.InkMuted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                }
                else
                {
                    Color nameCol = (cd <= 0.05f && enough) ? InkGoldUI.Ivory : InkGoldUI.InkMuted;
                    InkGoldUI.DrawText(new Rect(center.x - 66f * s, labelY, 132f * s, 24f * s),
                                       SkillBook.NameOf(id), InkGoldUI.KaiFont, Mathf.RoundToInt(14f * s),
                                       nameCol, TextAnchor.MiddleCenter, FontStyle.Bold, true);


                }
            }
        }

        void DrawPanel(float s)
        {
            Progress.EnsureLoaded();
            s = InkGoldUI.FitScale;
            int F(float v) => Mathf.RoundToInt(v * s);

            InkGoldUI.DrawPrepScreen();
            float x = Screen.width * 0.055f;
            float y = Screen.height * 0.032f;
            float w = Screen.width * 0.89f;
            float top = y + 66f * s;
            float footer = Screen.height - 44f * s;

            InkGoldUI.DrawPrepTabs(new Rect(x, y, w, 40f * s), InkGoldUI.PrepPage.Skills);
            if (!open) return;

            float bodyH = footer - top - 8f * s;
            float leftW = w * 0.50f;
            Rect leftArea = new Rect(x, top, leftW, bodyH);

            // 左区抬头：修行脉络引导
            InkGoldUI.DrawText(new Rect(leftArea.x, leftArea.y + 4f * s, leftArea.width, 26f * s),
                "大圣神通 · 招式进化脉络", InkGoldUI.ScrollFont, F(18f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(leftArea.x, leftArea.y + 30f * s, leftArea.width, 20f * s),
                "起手  →  进阶连携  →  终极绝学   ·   点选节点旁小点可直接切换双重法诀",
                InkGoldUI.SansFont, F(11.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

            // 1. 计算 6 个脉络节点屏幕坐标
            Rect treeR = new Rect(leftArea.x, leftArea.y + 52f * s, leftArea.width - 14f * s, leftArea.height - 58f * s);
            int count = Mathf.Min(SkillBook.All.Length, LineageNodeUV.Length);
            Vector2[] pts = new Vector2[count];
            for (int i = 0; i < count; i++)
                pts[i] = new Vector2(treeR.x + treeR.width * LineageNodeUV[i].x, treeR.y + treeR.height * LineageNodeUV[i].y);

            // 2. 绘制贯通气脉曲线（已解锁路径呈暖金墨焰流光，未解锁路径呈淡青银雾线）
            for (int e = 0; e < LineageEdges.GetLength(0); e++)
            {
                int a = LineageEdges[e, 0];
                int b = LineageEdges[e, 1];
                if (a >= count || b >= count) continue;
                bool activePath = SkillProgress.IsUnlocked(SkillBook.All[a].id) && SkillProgress.IsUnlocked(SkillBook.All[b].id);
                bool touchesSel = (a == selectedSkill || b == selectedSkill);
                Color glow = activePath
                    ? new Color(0.95f, 0.62f, 0.28f, touchesSel ? 0.42f : 0.22f)
                    : new Color(0.56f, 0.72f, 0.72f, 0.16f);
                Color core = activePath
                    ? new Color(0.96f, 0.80f, 0.48f, touchesSel ? 0.72f : 0.36f)
                    : new Color(0.62f, 0.72f, 0.72f, 0.22f);
                float arch = ((e % 2 == 0) ? -22f : 22f) * s;
                DrawMeridianCurve(pts[a], pts[b], arch, glow, core, s);
            }

            // 3. 绘制 6 枚象形招式圆徽节点（零方块字！）
            for (int i = 0; i < count; i++)
            {
                var item = SkillBook.All[i];
                bool unlocked = SkillProgress.IsUnlocked(item.id);
                bool sel = (selectedClassicAbility == 0 && i == selectedSkill);
                bool isApex = (item.id == SkillId.FireDemonSlash);
                float rad = (isApex ? 36f : 30f) * s;
                Vector2 pt = pts[i];

                if (sel)
                {
                    float hSz = rad * 3.1f;
                    InkGoldUI.DrawTinted(new Rect(pt.x - hSz * 0.5f, pt.y - hSz * 0.5f, hSz, hSz),
                        InkGoldUI.SoftHaloTexture, new Color(0.94f, 0.62f, 0.26f, 0.36f));
                }

                Rect ringR = new Rect(pt.x - rad, pt.y - rad, rad * 2f, rad * 2f);
                InkGoldUI.DrawInkRing(ringR, isApex || sel);

                float icSz = rad * 1.46f;
                Rect icR = new Rect(pt.x - icSz * 0.5f, pt.y - icSz * 0.5f, icSz, icSz);
                Color tint = sel ? new Color(1.06f, 0.98f, 0.82f, 1f)
                           : (unlocked ? new Color(0.88f, 0.86f, 0.80f, 0.92f) : new Color(0.48f, 0.50f, 0.50f, 0.48f));
                InkGoldUI.DrawTinted(icR, InkGoldUI.SkillIconTex(item.id), tint);

                int eqSlot = FindEquippedSlotIndex(item.id);
                string keySuffix = eqSlot >= 0 ? $" [{SkillLoadout.SlotLabels[eqSlot]}]" : "";
                InkGoldUI.DrawText(new Rect(pt.x - 76f * s, pt.y + rad + 4f * s, 152f * s, 22f * s),
                    item.name + keySuffix, InkGoldUI.ScrollFont, F(13.5f),
                    sel ? InkGoldUI.GoldBright : (unlocked ? InkGoldUI.Ivory : InkGoldUI.InkMuted), TextAnchor.MiddleCenter, FontStyle.Normal, true);

                if (GUI.Button(ringR, GUIContent.none, GUIStyle.none))
                {
                    selectedClassicAbility = 0;
                    selectedSkill = i;
                }

                // 选中节点旁直接生出两枚精致「法诀」小分支点（焚影 / 瞬身等）
                if (sel && unlocked)
                {
                    int curFj = Progress.GetSkillFajue(item.id);
                    float dirX = pt.x > treeR.x + treeR.width * 0.66f ? -1f : 1f;
                    Vector2 subA = pt + new Vector2(dirX * (rad + 44f * s), -20f * s);
                    Vector2 subB = pt + new Vector2(dirX * (rad + 44f * s), 20f * s);

                    DrawMeridianCurve(pt + new Vector2(dirX * rad, 0f), subA, -6f * s,
                        new Color(0.90f, 0.68f, 0.36f, curFj == 0 ? 0.38f : 0.14f),
                        curFj == 0 ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyanBorder, s * 0.65f);
                    DrawMeridianCurve(pt + new Vector2(dirX * rad, 0f), subB, 6f * s,
                        new Color(0.50f, 0.78f, 0.76f, curFj == 1 ? 0.38f : 0.14f),
                        curFj == 1 ? InkGoldUI.KunlunCyan : InkGoldUI.KunlunCyanBorder, s * 0.65f);

                    DrawFajueDot(subA, item.fajueAName, curFj == 0, dirX > 0f, s, F, () => Progress.SetSkillFajue(item.id, 0));
                    DrawFajueDot(subB, item.fajueBName, curFj == 1, dirX > 0f, s, F, () => Progress.SetSkillFajue(item.id, 1));
                }
            }

            // 中间一根发丝级乌丝栏竖线
            float splitX = x + leftW + 8f * s;
            InkGoldUI.DrawFadeHairline(new Rect(splitX, top + 6f * s, 1f, bodyH - 12f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.30f));

            // 4. 右区：上半宽银幕羽化「水墨招式意境大片」 + 下半无框乌丝栏招式详情与双重法诀
            float dx = splitX + 26f * s;
            float dw = x + w - dx;
            if (selectedClassicAbility == 1 || selectedClassicAbility == 2)
            {
                DrawClassicAbilityDetail(dx, top, dw, bodyH, footer, s, F);
            }
            else
            {
            var info = SkillBook.All[Mathf.Clamp(selectedSkill, 0, SkillBook.All.Length - 1)];
            bool isUnlocked = SkillProgress.IsUnlocked(info.id);
            bool isEquipped = loadout.IsEquipped(info.id);
            int activeSlot = FindEquippedSlotIndex(info.id);
            int curFajue = Progress.GetSkillFajue(info.id);

            // 上半：水墨招式意境画幅（已羽化透明边缘，无缝融入深青墨底图）
            float artH = Mathf.Clamp(bodyH * 0.44f, 190f * s, 300f * s);
            Rect artR = new Rect(dx - 8f * s, top - 4f * s, dw + 14f * s, artH);
            Texture2D artTex = GetSkillArt(info);
            if (artTex != null)
            {
                GUI.DrawTexture(artR, artTex, ScaleMode.ScaleToFit, true);
                if (!string.IsNullOrEmpty(info.visualCaption))
                {
                    InkGoldUI.DrawText(new Rect(artR.x, artR.yMax - 24f * s, artR.width - 14f * s, 20f * s),
                        info.visualCaption, InkGoldUI.ScrollFont, F(12f), new Color(0.84f, 0.82f, 0.76f, 0.78f), TextAnchor.MiddleRight, FontStyle.Normal, true);
                }
            }

            // 下半：无框古籍招式抬头 + 简介 + 极细数值栏 + 法诀切换 + 装配/强化
            float cy = artR.yMax + 6f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(dx, cy + 7f * s, 24f * s, 28f * s), info.sealGlyph ?? "法", 0.92f);
            InkGoldUI.DrawText(new Rect(dx + 34f * s, cy, dw - 34f * s, 40f * s),
                info.name, InkGoldUI.BrushFont, F(34f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 40f * s;

            string slotTag = activeSlot >= 0 ? $"  ·  已装配 [{SkillLoadout.SlotLabels[activeSlot]}]" : "  ·  未装配";
            string meta = isUnlocked
                ? $"等级 {Progress.GetSkillLevel(info.id)}  ·  耗蓝 {Mathf.RoundToInt(Progress.SkillManaCost(info.id))}  ·  伤害倍率 {Progress.SkillDamageMul(info.id):P0}{slotTag}"
                : $"击杀 {SkillProgress.KillsToUnlock(info.id)} 只妖物后解封此神通";
            InkGoldUI.DrawText(new Rect(dx, cy, dw, 22f * s), meta, InkGoldUI.SansFont, F(12.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);
            cy += 26f * s;

            InkGoldUI.DrawWrappedText(new Rect(dx, cy, dw, 44f * s), info.desc,
                InkGoldUI.ScrollFont, F(15.5f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            cy += 46f * s;

            InkGoldUI.DrawFadeHairline(new Rect(dx, cy, dw, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));
            cy += 10f * s;

            // 双重法诀简洁并排签条（点击直接切换，实时影响伤害或耗蓝）
            float slipGap = 12f * s;
            float slipW = (dw - slipGap) * 0.5f;
            float slipH = 56f * s;
            DrawFajueSlip(new Rect(dx, cy, slipW, slipH), $"法诀 · {info.fajueAName}", info.fajueADesc, curFajue == 0, isUnlocked, s, F, () => Progress.SetSkillFajue(info.id, 0));
            DrawFajueSlip(new Rect(dx + slipW + slipGap, cy, slipW, slipH), $"法诀 · {info.fajueBName}", info.fajueBDesc, curFajue == 1, isUnlocked, s, F, () => Progress.SetSkillFajue(info.id, 1));
            cy += slipH + 14f * s;

            // 操作按钮
            if (isUnlocked)
            {
                float actionY = Mathf.Min(cy, footer - 44f * s);
                float btnW = (dw - 14f * s) * 0.5f;
                if (InkGoldUI.DrawPrepButton(new Rect(dx, actionY, btnW, 34f * s), isEquipped ? "卸下神通" : "装配神通", F(14.5f), true)
                    && !loadout.Toggle(info.id)) Toast.Show("装配位已满", 1.5f);
                int cost = Progress.GetSkillUpgradeCost(info.id);
                if (InkGoldUI.DrawPrepButton(new Rect(dx + btnW + 14f * s, actionY, btnW, 34f * s), cost < 0 ? "已臻化境" : $"强化 · {cost} 灵蕴", F(14.5f), cost >= 0)
                    && !Progress.UpgradeSkill(info.id)) Toast.Show("灵蕴不足", 1.5f);
            }
            }

            // 底部神通槽总览与常驻西游神通（含 [T] 铜头铁臂 / [H] 安身法可点击阅览水墨意境画幅）
            InkGoldUI.DrawFadeHairline(new Rect(x, footer, w, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
            string slotBar = "当前神通槽   ";
            for (int si = 0; si < DrawOrder.Length; si++)
            {
                int idxSlot = DrawOrder[si];
                SkillId sid = loadout.slots[idxSlot];
                slotBar += $"[{SkillLoadout.SlotLabels[idxSlot]}] {(sid == SkillId.None ? "空" : SkillBook.NameOf(sid))}   ";
            }
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w * 0.50f, 30f * s), slotBar,
                InkGoldUI.ScrollFont, F(13f), InkGoldUI.Ivory, TextAnchor.MiddleLeft);

            float pillW = 92f * s;
            float pillH = 24f * s;
            float pillY = footer + 7f * s;
            Rect safePill = new Rect(x + w - pillW, pillY, pillW, pillH);
            Rect ironPill = new Rect(safePill.x - pillW - 8f * s, pillY, pillW, pillH);
            InkGoldUI.DrawText(new Rect(x + w * 0.50f, footer + 4f * s, ironPill.x - (x + w * 0.50f) - 8f * s, 30f * s),
                "常驻：[C] 筋斗云  [Z] 定身  [X] 火眼", InkGoldUI.ScrollFont, F(12.2f), InkGoldUI.PrepMuted, TextAnchor.MiddleRight);

            InkGoldUI.DrawUisilanSlot(ironPill, selectedClassicAbility == 1, ironPill.Contains(Event.current.mousePosition), selectedClassicAbility == 1, InkGoldUI.GoldBright);
            InkGoldUI.DrawText(ironPill, "[T] 铜头铁臂", InkGoldUI.ScrollFont, F(11.8f),
                selectedClassicAbility == 1 ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleCenter);
            if (GUI.Button(ironPill, GUIContent.none, GUIStyle.none))
                selectedClassicAbility = (selectedClassicAbility == 1) ? 0 : 1;

            InkGoldUI.DrawUisilanSlot(safePill, selectedClassicAbility == 2, safePill.Contains(Event.current.mousePosition), selectedClassicAbility == 2, InkGoldUI.KunlunCyan);
            InkGoldUI.DrawText(safePill, "[H] 安身法", InkGoldUI.ScrollFont, F(11.8f),
                selectedClassicAbility == 2 ? InkGoldUI.KunlunCyan : InkGoldUI.Ivory, TextAnchor.MiddleCenter);
            if (GUI.Button(safePill, GUIContent.none, GUIStyle.none))
                selectedClassicAbility = (selectedClassicAbility == 2) ? 0 : 2;
        }

        void DrawClassicAbilityDetail(float dx, float top, float dw, float bodyH, float footer, float s, System.Func<float, int> F)
        {
            bool isIron = selectedClassicAbility == 1;
            if (isIron && ironBodyArtTex == null) ironBodyArtTex = Resources.Load<Texture2D>("UI/Sanctum/Skills/art_iron_body");
            if (!isIron && safeCircleArtTex == null) safeCircleArtTex = Resources.Load<Texture2D>("UI/Sanctum/Skills/art_safe_circle");

            Texture2D artTex = isIron ? ironBodyArtTex : safeCircleArtTex;
            float artH = Mathf.Clamp(bodyH * 0.46f, 196f * s, 310f * s);
            Rect artR = new Rect(dx - 8f * s, top - 4f * s, dw + 14f * s, artH);
            if (artTex != null)
            {
                GUI.DrawTexture(artR, artTex, ScaleMode.ScaleToFit, true);
                InkGoldUI.DrawText(new Rect(artR.x, artR.yMax - 24f * s, artR.width - 14f * s, 20f * s),
                    isIron ? "「金石震响，一架破万钧」" : "「画地为牢，香岚护灵台」",
                    InkGoldUI.ScrollFont, F(12f), new Color(0.84f, 0.82f, 0.76f, 0.78f), TextAnchor.MiddleRight, FontStyle.Normal, true);
            }

            float cy = artR.yMax + 8f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(dx, cy + 7f * s, 24f * s, 28f * s), isIron ? "刚" : "安", 0.92f);
            InkGoldUI.DrawText(new Rect(dx + 34f * s, cy, dw - 34f * s, 40f * s),
                isIron ? "铜头铁臂" : "安身法", InkGoldUI.BrushFont, F(34f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 42f * s;

            string meta = isIron
                ? "常驻按键 [T]  ·  耗蓝 16  ·  冷却 9s  ·  弹反窗口 0.65s  ·  不占 E/Q/F/R 槽位"
                : "常驻按键 [H]  ·  耗蓝 20  ·  冷却 18s  ·  阵域 9.5s  ·  不占 E/Q/F/R 槽位";
            InkGoldUI.DrawText(new Rect(dx, cy, dw, 22f * s), meta, InkGoldUI.SansFont, F(12.2f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);
            cy += 28f * s;

            string desc = isIron
                ? "凝气化金石之躯，于 0.65 秒精准架势内正面弹开敌方重击：完全免伤，迸散铁石火星并返还 24 点法力、缩减一半调息，令近身出招敌将陷入 2.5 秒弹反破防（易伤 1.6 倍）。"
                : "挥棍划地成枯金石刻禁域（半径 4.2 米），持续 9.5 秒。立于圈内每秒缓回气血 9 点、法力 11 点，并减免 25% 所受伤害，尤擅抵御炎火之山灼烧与群战消耗。";
            InkGoldUI.DrawWrappedText(new Rect(dx, cy, dw, 74f * s), desc,
                InkGoldUI.ScrollFont, F(15.2f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            cy += 80f * s;

            InkGoldUI.DrawFadeHairline(new Rect(dx, cy, dw, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.32f));
            cy += 12f * s;

            string tip = "提示：此类西游经典神通随主线或 F7 演武沙盒解封后直接按快捷键施展，无需占用主招式槽。点击左侧脉络节点可返回查看六大主招式。";
            InkGoldUI.DrawWrappedText(new Rect(dx, cy, dw, 44f * s), tip,
                InkGoldUI.SansFont, F(11.8f), InkGoldUI.PrepMuted, TextAnchor.UpperLeft);
        }

        static void DrawFajueDot(Vector2 pt, string label, bool active, bool labelOnRight, float s, System.Func<float, int> F, System.Action onClick)
        {
            float d = (active ? 10f : 7f) * s;
            if (active)
            {
                float h = 24f * s;
                InkGoldUI.DrawTinted(new Rect(pt.x - h * 0.5f, pt.y - h * 0.5f, h, h), InkGoldUI.SoftHaloTexture,
                    new Color(InkGoldUI.Cinnabar.r, InkGoldUI.Cinnabar.g, InkGoldUI.Cinnabar.b, 0.55f));
            }
            InkGoldUI.Fill(new Rect(pt.x - d * 0.5f, pt.y - d * 0.5f, d, d), active ? InkGoldUI.Cinnabar : InkGoldUI.PrepMuted);

            Rect lr = labelOnRight
                ? new Rect(pt.x + 10f * s, pt.y - 11f * s, 58f * s, 22f * s)
                : new Rect(pt.x - 68f * s, pt.y - 11f * s, 58f * s, 22f * s);
            InkGoldUI.DrawText(lr, label, InkGoldUI.ScrollFont, F(12.5f),
                active ? InkGoldUI.GoldBright : InkGoldUI.PrepMuted, labelOnRight ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);

            Rect hit = new Rect(Mathf.Min(pt.x - 10f * s, lr.x), pt.y - 12f * s, lr.width + 22f * s, 24f * s);
            if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
                onClick?.Invoke();
        }

        static void DrawFajueSlip(Rect r, string title, string desc, bool active, bool unlocked, float s, System.Func<float, int> F, System.Action onClick)
        {
            bool hov = unlocked && r.Contains(Event.current.mousePosition);
            InkGoldUI.DrawUisilanSlot(r, active, hov, active, active ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyanBorder);
            InkGoldUI.DrawText(new Rect(r.x + 10f * s, r.y + 4f * s, r.width - 42f * s, 20f * s),
                title, InkGoldUI.ScrollFont, F(13.5f), active ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft);
            if (active)
                InkGoldUI.DrawText(new Rect(r.xMax - 40f * s, r.y + 4f * s, 32f * s, 20f * s),
                    "已篆", InkGoldUI.SansFont, F(10.5f), InkGoldUI.Cinnabar, TextAnchor.MiddleRight);
            InkGoldUI.DrawWrappedText(new Rect(r.x + 10f * s, r.y + 24f * s, r.width - 18f * s, 28f * s),
                desc, InkGoldUI.SansFont, F(11f), active ? InkGoldUI.JadeWhite : InkGoldUI.PrepMuted, TextAnchor.UpperLeft);

            if (unlocked && GUI.Button(r, GUIContent.none, GUIStyle.none))
                onClick?.Invoke();
        }

        int FindEquippedSlotIndex(SkillId id)
        {
            for (int i = 0; i < SkillLoadout.SlotCount; i++)
                if (loadout.slots[i] == id) return i;
            return -1;
        }
    }
}
