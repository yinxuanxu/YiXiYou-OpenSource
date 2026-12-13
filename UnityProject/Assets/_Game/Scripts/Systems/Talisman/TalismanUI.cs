using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Talisman
{
    /// <summary>
    /// 《忆西游》乌丝栏 · 影神图独立「法宝」页签界面（嵌入 人物 | 行囊 | 神通 | 法宝 顶部导航组）：
    /// - 左侧展示 4 件西游法宝高清透明器物槽（宣花聚灵葫芦 / 雷泽紫金铃 / 混元珍珠伞 / 太阴芭蕉扇·预留）；
    /// - 右侧无框手记展示法宝出处、主动 [Y] 效用、法力/冷却与一键祭炼佩带。
    /// </summary>
    public sealed class TalismanUI : MonoBehaviour
    {
        const string ModalId = "TalismanUI";

        public static TalismanUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        bool open;
        int selectedIndex;
        float openAnim;

        // V3.1 西游法宝录 UGUI 缓存（2×2 写实法宝槽 + 四秘境铸材合铸详览，零 OnGUI）
        Canvas uguiCanvas;
        CanvasGroup uguiGroup;
        readonly Image[] slotBgs = new Image[4];
        readonly Image[] slotSelFrames = new Image[4];
        readonly Image[] slotTopBars = new Image[4];
        readonly RawImage[] slotIcons = new RawImage[4];
        readonly Text[] slotNames = new Text[4];
        readonly Text[] slotStatuses = new Text[4];
        RawImage detailIconRaw;
        Text detailTitleTxt, detailMetaTxt, detailActiveTitleTxt, detailActiveDescTxt, detailLoreTxt, detailSourceTxt;
        Button actionBtn;
        Text actionBtnTxt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static TalismanUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<TalismanUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<TalismanUI>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            InkGoldUI.RegisterModal(ModalId, () => open, () => open, Close, escPriority: 60);
            if (!Application.isBatchMode) EnsureUgui();
        }

        void EnsureUgui()
        {
            if (uguiCanvas != null) return;
            uguiCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_TalismanCanvas",
                Ui3ACanvasFactory.SortMainMenu - 18, interactive: true, out uguiGroup);
            uguiGroup.alpha = 0f;
            uguiCanvas.enabled = false;

            var bg = Ui3ACanvasFactory.CreateImage(uguiCanvas.transform, "Backdrop",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.035f, 0.039f, 0.047f, 0.96f), raycast: true);

            // 顶部极简导航栏
            Ui3ACanvasFactory.CreateV3TinySeal(bg.transform, "Seal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(88f, -64f), 32f, "宝", out _);
            Ui3ACanvasFactory.CreateText(bg.transform, "Title",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(134f, -64f), new Vector2(260f, 40f), "西 游 法 宝 录",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateText(bg.transform, "Sub",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(360f, -64f), new Vector2(560f, 26f), "独立主动神器  ·  按 [Y] 随时祭起（与腰佩珍玩互不冲突）",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            var closeBg = Ui3ACanvasFactory.CreateImage(bg.transform, "CloseBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -64f), new Vector2(110f, 34f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(closeBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(closeBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "返 回 [Esc]", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            closeBtn.onClick.AddListener(Close);

            Ui3ACanvasFactory.CreateHairline(bg.transform, "HdrLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 左侧 2×2 写实法宝展示格
            var gridRoot = Ui3ACanvasFactory.CreateRect(bg.transform, "Grid",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -168f), new Vector2(780f, 680f));

            const float cw = 374f, ch = 316f, gap = 28f;
            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                int col = i % 2;
                int row = i / 2;
                var cell = Ui3ACanvasFactory.CreateImage(gridRoot, "TalSlot_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * (cw + gap), -row * (ch + gap)), new Vector2(cw, ch), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(cell.transform, Ui3ACanvasFactory.HairlineSoft, 1f);

                var selFrame = Ui3ACanvasFactory.CreateImage(cell.transform, "Sel",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, Ui3ACanvasFactory.SelectedFrost);
                selFrame.enabled = false;

                var topBar = Ui3ACanvasFactory.CreateImage(cell.transform, "TopBar",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 3f), Ui3ACanvasFactory.HairlineSoft);

                slotStatuses[i] = Ui3ACanvasFactory.CreateText(cell.transform, "Status",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-16f, -14f), new Vector2(96f, 22f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight, addShadow: false);

                slotIcons[i] = Ui3ACanvasFactory.CreateRawImage(cell.transform, "Icon",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -38f), new Vector2(178f, 178f), null, Color.white);

                slotNames[i] = Ui3ACanvasFactory.CreateText(cell.transform, "Name",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 36f), new Vector2(-24f, 34f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 22, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

                var btn = cell.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { selectedIndex = captured; Sfx.Skill(); RefreshUgui(); });

                slotBgs[i] = cell;
                slotSelFrames[i] = selFrame;
                slotTopBars[i] = topBar;
            }

            // 中央发丝竖线
            Ui3ACanvasFactory.CreateHairline(bg.transform, "MidRule",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(930f, -14f), new Vector2(1f, -310f), Ui3ACanvasFactory.HairlineFaint);

            // 右侧宋版鉴赏与四秘铸材合铸详情栏
            var detail = Ui3ACanvasFactory.CreateRect(bg.transform, "Detail",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(990f, -168f), new Vector2(-1078f, 700f));

            var dBox = Ui3ACanvasFactory.CreateImage(detail, "BigIconBox",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(168f, 168f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(dBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            detailIconRaw = Ui3ACanvasFactory.CreateRawImage(dBox.transform, "BigIcon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(140f, 140f), null, Color.white);

            detailTitleTxt = Ui3ACanvasFactory.CreateText(detail, "Name",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(198f, -16f), new Vector2(-200f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 32, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            detailMetaTxt = Ui3ACanvasFactory.CreateText(detail, "Meta",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(198f, -72f), new Vector2(-200f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            detailLoreTxt = Ui3ACanvasFactory.CreateText(detail, "Lore",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(198f, -106f), new Vector2(-200f, 68f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            Ui3ACanvasFactory.CreateHairline(detail, "Line1",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -196f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            Ui3ACanvasFactory.CreateImage(detail, "ActBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -220f), new Vector2(3f, 118f), Ui3ACanvasFactory.CinnabarAccent);

            detailActiveTitleTxt = Ui3ACanvasFactory.CreateText(detail, "ActTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -218f), new Vector2(-20f, 30f), "",
                Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            detailActiveDescTxt = Ui3ACanvasFactory.CreateText(detail, "ActDesc",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -256f), new Vector2(-20f, 92f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            detailSourceTxt = Ui3ACanvasFactory.CreateText(detail, "Source",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -374f), new Vector2(0f, 178f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            var btnBg = Ui3ACanvasFactory.CreateImage(detail, "ActionBtn",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -580f), new Vector2(360f, 52f), Ui3ACanvasFactory.SelectedFrost, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(btnBg.transform, Ui3ACanvasFactory.HairlineBright, 1f);
            Ui3ACanvasFactory.CreateImage(btnBg.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            actionBtnTxt = Ui3ACanvasFactory.CreateText(btnBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "", Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            actionBtn = btnBg.gameObject.AddComponent<Button>();
            actionBtn.targetGraphic = btnBg;
            actionBtn.onClick.AddListener(OnActionClicked);
        }

        void OnActionClicked()
        {
            var cur = TalismanCatalog.All[Mathf.Clamp(selectedIndex, 0, TalismanCatalog.All.Length - 1)];
            if (cur.reservedFutureChapter) { Toast.Show("此法宝将于后续篇章开放", 1.5f); return; }
            string eqId = TalismanController.EnsureExists().EquippedId;
            bool owned = TalismanController.IsOwned(cur.id);
            bool eq = !string.IsNullOrEmpty(eqId) && eqId == cur.id;

            if (!owned)
            {
                TalismanController.GetFragmentProgress(cur, out int fo, out int ft);
                if (cur.forgeFragments != null && cur.forgeFragments.Length > 0 && fo >= ft)
                {
                    TalismanController.TryForgeTalisman(cur.id);
                    RefreshUgui();
                }
                else
                {
                    Toast.Show("尚未集齐此宝所需秘境铸材", 1.5f);
                }
            }
            else if (eq)
            {
                TalismanController.Equip("");
                Sfx.Skill();
                RefreshUgui();
            }
            else
            {
                TalismanController.Equip(cur.id);
                Sfx.Unlock();
                RefreshUgui();
            }
        }

        void RefreshUgui()
        {
            if (uguiCanvas == null) return;
            string eqId = TalismanController.EnsureExists().EquippedId;

            for (int i = 0; i < 4 && i < TalismanCatalog.All.Length; i++)
            {
                var def = TalismanCatalog.All[i];
                bool owned = TalismanController.IsOwned(def.id);
                bool equipped = !string.IsNullOrEmpty(eqId) && eqId == def.id;
                bool sel = selectedIndex == i;

                slotSelFrames[i].enabled = sel;
                slotTopBars[i].color = sel ? Ui3ACanvasFactory.CinnabarAccent : (equipped ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.HairlineSoft);
                var tex = TalismanController.GetIcon(def);
                slotIcons[i].texture = tex;
                slotIcons[i].enabled = tex != null;
                slotIcons[i].color = owned ? Color.white : new Color(1f, 1f, 1f, 0.34f);
                slotNames[i].text = def.name;
                slotNames[i].color = owned ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                slotStatuses[i].text = equipped ? "已佩 [Y]" : (def.reservedFutureChapter ? "后续篇章" : (owned ? "已得" : "未得"));
                slotStatuses[i].color = equipped ? Ui3ACanvasFactory.WarmGoldAccent : (owned ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.DimGrey);
            }

            var cur = TalismanCatalog.All[Mathf.Clamp(selectedIndex, 0, TalismanCatalog.All.Length - 1)];
            bool curOwned = TalismanController.IsOwned(cur.id);
            bool curEq = !string.IsNullOrEmpty(eqId) && eqId == cur.id;
            var bigTex = TalismanController.GetIcon(cur);
            detailIconRaw.texture = bigTex;
            detailIconRaw.enabled = bigTex != null;
            detailIconRaw.color = curOwned ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            detailTitleTxt.text = cur.name;
            detailMetaTxt.text = $"{cur.rarityLabel}   ·   冷却 {cur.cooldownSec:0} 秒   ·   消耗 {cur.manaCost:0} 法力";
            detailLoreTxt.text = cur.lore ?? "";
            detailActiveTitleTxt.text = cur.activeTitle ?? "";
            detailActiveDescTxt.text = cur.activeDesc ?? "";

            bool hasFrags = cur.forgeFragments != null && cur.forgeFragments.Length > 0;
            TalismanController.GetFragmentProgress(cur, out int fragOwned, out int fragTotal);
            if (hasFrags && !curOwned && !cur.reservedFutureChapter)
            {
                string sb = $"四秘境铸材收集（{fragOwned}/{fragTotal}） · 合铸需 {cur.forgeEssenceCost} 灵蕴：\n";
                for (int fi = 0; fi < cur.forgeFragments.Length; fi++)
                {
                    var f = cur.forgeFragments[fi];
                    bool got = TalismanController.IsFragmentOwned(f);
                    sb += $"{(got ? "◆" : "◇")} {f.name}（{f.partLabel}） — {(got ? "已获" : f.sourceDesc)}\n";
                }
                detailSourceTxt.text = sb;
            }
            else
            {
                detailSourceTxt.text = $"出处：{cur.unlockSource}";
            }

            if (cur.reservedFutureChapter) actionBtnTxt.text = "后 续 篇 章 解 锁";
            else if (!curOwned)
                actionBtnTxt.text = (hasFrags && fragOwned >= fragTotal) ? $"炉火合铸【{cur.name}】({cur.forgeEssenceCost} 灵蕴)" : (hasFrags ? $"集齐四秘铸材后合铸 ({fragOwned}/{fragTotal})" : "尚 未 习 得 此 宝");
            else if (curEq) actionBtnTxt.text = "卸 下 法 宝";
            else actionBtnTxt.text = "佩 带 此 宝  ·  [Y] 祭 起";
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
        }

        public void Open()
        {
            if (open) return;
            var inv = FindObjectOfType<InventoryUI>();
            if (inv != null && inv.IsOpen) inv.Close();
            var skill = FindObjectOfType<SkillHUD>();
            if (skill != null && skill.IsOpen) skill.Close();

            open = true;
            openAnim = 0f;
            Time.timeScale = 0f;
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiCanvas != null)
            {
                uguiCanvas.enabled = true;
                RefreshUgui();
            }
            InkGoldUI.SyncCursorState();
            Sfx.Skill();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            if (uguiCanvas != null) uguiCanvas.enabled = false;
            if (!InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                Time.timeScale = 1f;
            InkGoldUI.SyncCursorState();
        }

        void Update()
        {
            if (!open) return;
            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 6.2f);
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiGroup != null)
            {
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
                uguiGroup.alpha = Mathf.Lerp(0.08f, 1f, ease);
            }
            InkGoldUI.SyncCursorState();
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!open) return;

            GUI.depth = -20;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float sw = Screen.width;
            float sh = Screen.height;

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
            Color prevCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.08f, 1f, ease));

            InkGoldUI.DrawPrepScreen();
            InkGoldUI.DrawPrepTabs(new Rect(0f, 18f * s, sw, 42f * s), InkGoldUI.PrepPage.Talisman);

            float bodyY = 82f * s;
            float bodyH = sh - bodyY - 38f * s;
            float leftW = Mathf.Min(sw * 0.48f, 640f * s);
            float leftX = Mathf.Max(56f * s, (sw - leftW - 460f * s - 46f * s) * 0.5f);
            float rightX = leftX + leftW + 46f * s;
            float rightW = Mathf.Min(460f * s, sw - rightX - 42f * s);

            // 左侧标题
            InkGoldUI.DrawCinnabarSeal(new Rect(leftX, bodyY + 4f * s, 26f * s, 26f * s), "宝", 0.94f);
            InkGoldUI.DrawText(new Rect(leftX + 36f * s, bodyY, leftW - 40f * s, 34f * s),
                "西游法宝录", InkGoldUI.BrushFont, F(30f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            InkGoldUI.DrawText(new Rect(leftX + 206f * s, bodyY + 6f * s, leftW - 210f * s, 24f * s),
                "·  独立主动神器，按 [Y] 随时祭起（与腰佩珍玩互不冲突）",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawFadeHairline(new Rect(leftX, bodyY + 42f * s, leftW, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));

            // 左侧 2x2 乌丝栏法宝槽
            float gridY = bodyY + 62f * s;
            float gap = 18f * s;
            float cellW = (leftW - gap) * 0.5f;
            float cellH = Mathf.Clamp((bodyH - 80f * s - gap) * 0.5f, 180f * s, 248f * s);
            string eqId = TalismanController.EnsureExists().EquippedId;

            for (int i = 0; i < TalismanCatalog.All.Length; i++)
            {
                var def = TalismanCatalog.All[i];
                int col = i % 2;
                int row = i / 2;
                Rect r = new Rect(leftX + col * (cellW + gap), gridY + row * (cellH + gap), cellW, cellH);

                bool owned = TalismanController.IsOwned(def.id);
                bool equipped = !string.IsNullOrEmpty(eqId) && eqId == def.id;
                bool selected = selectedIndex == i;
                bool hovered = r.Contains(Event.current.mousePosition);

                InkGoldUI.DrawUisilanSlot(r, selected || equipped, hovered, owned,
                    equipped ? InkGoldUI.GoldBright : def.accentColor);

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    selectedIndex = i;
                    Sfx.Hit(0.18f);
                }

                // 图标
                var tex = TalismanController.GetIcon(def);
                float iconSz = Mathf.Min(cellW * 0.52f, cellH * 0.56f);
                Rect iconR = new Rect(r.x + (r.width - iconSz) * 0.5f, r.y + 16f * s, iconSz, iconSz);
                if (tex != null)
                    InkGoldUI.DrawTex(iconR, tex, owned ? 0.96f : 0.36f);

                // 状态角印
                string status = equipped ? "已佩" : (def.reservedFutureChapter ? "后续" : (owned ? "已得" : "未得"));
                Color stCol = equipped ? InkGoldUI.GoldBright : (owned ? InkGoldUI.KunlunCyan : InkGoldUI.InkMuted);
                InkGoldUI.DrawText(new Rect(r.xMax - 64f * s, r.y + 8f * s, 54f * s, 20f * s),
                    status, InkGoldUI.SansFont, F(12f), stCol, TextAnchor.MiddleRight);

                InkGoldUI.DrawText(new Rect(r.x + 10f * s, iconR.yMax + 6f * s, r.width - 20f * s, 24f * s),
                    def.name, InkGoldUI.ScrollFont, F(17.5f),
                    owned ? InkGoldUI.Ivory : InkGoldUI.PrepMuted, TextAnchor.MiddleCenter);

                InkGoldUI.DrawText(new Rect(r.x + 10f * s, iconR.yMax + 30f * s, r.width - 20f * s, 20f * s),
                    def.rarityLabel, InkGoldUI.SansFont, F(12f),
                    def.accentColor, TextAnchor.MiddleCenter);
            }

            // 右侧无框手记详情卷
            var cur = TalismanCatalog.All[Mathf.Clamp(selectedIndex, 0, TalismanCatalog.All.Length - 1)];
            bool curOwned = TalismanController.IsOwned(cur.id);
            bool curEquipped = !string.IsNullOrEmpty(eqId) && eqId == cur.id;

            float cy = bodyY + 12f * s;
            InkGoldUI.DrawText(new Rect(rightX, cy, rightW, 38f * s),
                cur.name, InkGoldUI.BrushFont, F(33f), cur.accentColor, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 42f * s;

            InkGoldUI.DrawText(new Rect(rightX, cy, rightW, 22f * s),
                $"{cur.rarityLabel}   ·   冷却 {cur.cooldownSec:0} 秒   ·   消耗 {cur.manaCost:0} 法力",
                InkGoldUI.SansFont, F(13f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            cy += 30f * s;

            InkGoldUI.DrawFadeHairline(new Rect(rightX, cy, rightW, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));
            cy += 18f * s;

            // 大号法宝器物鉴赏
            var bigIcon = TalismanController.GetIcon(cur);
            if (bigIcon != null)
            {
                float bSz = 144f * s;
                InkGoldUI.DrawTex(new Rect(rightX + (rightW - bSz) * 0.5f, cy, bSz, bSz), bigIcon, curOwned ? 0.98f : 0.45f);
                cy += bSz + 14f * s;
            }

            InkGoldUI.DrawText(new Rect(rightX, cy, rightW, 24f * s),
                cur.activeTitle, InkGoldUI.ScrollFont, F(17.5f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
            cy += 28f * s;

            InkGoldUI.DrawWrappedText(new Rect(rightX, cy, rightW, 82f * s),
                cur.activeDesc, InkGoldUI.SansFont, F(14f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            cy += 88f * s;

            InkGoldUI.DrawFadeHairline(new Rect(rightX, cy, rightW, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.24f));
            cy += 14f * s;

            InkGoldUI.DrawWrappedText(new Rect(rightX, cy, rightW, 66f * s),
                cur.lore, InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.UpperLeft);
            cy += 70f * s;

            // 若该法宝需多秘境集材合铸且尚未拥有，展示 4 枚秘境铸材收集进度单
            bool hasFragments = cur.forgeFragments != null && cur.forgeFragments.Length > 0;
            TalismanController.GetFragmentProgress(cur, out int fragOwned, out int fragTotal);

            if (hasFragments && !curOwned && !cur.reservedFutureChapter)
            {
                InkGoldUI.DrawText(new Rect(rightX, cy, rightW, 22f * s),
                    $"四秘境铸材收集（{fragOwned}/{fragTotal}） · 合铸需 {cur.forgeEssenceCost} 灵蕴",
                    InkGoldUI.ScrollFont, F(14.5f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
                cy += 26f * s;

                for (int fi = 0; fi < cur.forgeFragments.Length; fi++)
                {
                    var frag = cur.forgeFragments[fi];
                    bool got = TalismanController.IsFragmentOwned(frag);
                    Rect fr = new Rect(rightX, cy, rightW, 24f * s);
                    InkGoldUI.DrawText(new Rect(fr.x, fr.y, 162f * s, fr.height),
                        $"{(got ? "◆" : "◇")} {frag.name}（{frag.partLabel}）",
                        InkGoldUI.SansFont, F(12.2f), got ? InkGoldUI.GoldBright : InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
                    InkGoldUI.DrawText(new Rect(fr.x + 166f * s, fr.y, fr.width - 166f * s, fr.height),
                        got ? "已获" : frag.sourceDesc,
                        InkGoldUI.SansFont, F(11.5f), got ? InkGoldUI.KunlunCyan : InkGoldUI.PrepMuted, TextAnchor.MiddleRight);
                    cy += 25f * s;
                }
                cy += 10f * s;
            }
            else
            {
                InkGoldUI.DrawWrappedText(new Rect(rightX, cy, rightW, 44f * s),
                    $"出处：{cur.unlockSource}", InkGoldUI.SansFont, F(12.5f), InkGoldUI.KunlunCyan, TextAnchor.UpperLeft);
                cy += 52f * s;
            }

            // 操作按钮
            Rect btnR = new Rect(rightX, cy, Mathf.Min(260f * s, rightW), 44f * s);
            if (cur.reservedFutureChapter)
            {
                InkGoldUI.DrawPrepButton(btnR, "后续篇章解锁", F(16f), false);
            }
            else if (!curOwned)
            {
                if (hasFragments && fragOwned >= fragTotal)
                {
                    if (InkGoldUI.DrawPrepButton(btnR, $"炉火合铸【{cur.name}】({cur.forgeEssenceCost}灵蕴)", F(15f), true))
                        TalismanController.TryForgeTalisman(cur.id);
                }
                else
                {
                    InkGoldUI.DrawPrepButton(btnR, hasFragments ? $"集齐四秘铸材后合铸（{fragOwned}/{fragTotal}）" : "尚未习得此宝", F(14.5f), false);
                }
            }
            else if (curEquipped)
            {
                if (InkGoldUI.DrawPrepButton(btnR, "卸下法宝", F(16f), true))
                    TalismanController.Equip("");
            }
            else
            {
                if (InkGoldUI.DrawPrepButton(btnR, "佩带此宝（[Y] 祭起）", F(16f), true))
                    TalismanController.Equip(cur.id);
            }

            GUI.color = prevCol;
        }
    }
}
