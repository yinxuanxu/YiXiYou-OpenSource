using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng
{
    public sealed class Alchemy : MonoBehaviour
    {
        internal const int Herb = 92, Dew = 93, Pill = 3;
        const float Duration = 3f;
        public static bool IsOpen { get; private set; }
        public static event System.Action<int, int> ItemCrafted;

        static Alchemy activeInstance;
        bool remoteOpen;

        /// <summary>供对话(OpenAlchemy)或白玉丹炉交互组件(MechanismInteractable)远程唤起炼丹炉界面。</summary>
        public static bool OpenRemoteStation()
        {
            if (activeInstance == null)
            {
                activeInstance = FindObjectOfType<Alchemy>();
                if (activeInstance == null)
                    activeInstance = new GameObject("炼丹交互").AddComponent<Alchemy>();
            }
            if (activeInstance == null) return false;
            activeInstance.remoteOpen = true;
            IsOpen = true;
            InkGoldUI.SyncCursorState();
            return true;
        }

        readonly Transform[] stations = new Transform[3];
        Transform player;
        Damageable health;
        float finishAt;
        bool forging;
        int forgeSlot = -1;
        int selectedRecipeIdx;

        // V3.1 极简东方白玉丹炉 UGUI 缓存（零 OnGUI）
        Canvas uguiCanvas;
        CanvasGroup uguiGroup;
        GameObject promptGo;
        Text promptTxt;
        GameObject modalGo;
        Text tabAlchemyTxt, tabForgeTxt;
        Image tabAlchemyLine, tabForgeLine;
        RawImage itemIconRaw;
        Text titleTxt, reqTxt, descTxt;
        Image progressBarFill;
        GameObject progressBarBgGo;
        Button switchBtn, primaryBtn;
        Text switchBtnTxt, primaryBtnTxt;
        int lastPromptIdx = -99;
        int Nearby
        {
            get
            {
                for (int i = 0; i < stations.Length; ++i)
                    if (stations[i] && Vector3.Distance(player.position, stations[i].position) < 2.7f)
                        return i;
                return -1;
            }
        }

        static string PickupKey(int index) => "zm_alchemy_pickup_" + SaveSystem.GetActiveSlot() + "_" + index;

        static bool IsPicked(int index) =>
            UnifiedSaveManager.IsAlchemyPickupCollected(index) || PlayerPrefs.HasKey(PickupKey(index));

        internal static void ResetPickups()
        {
            UnifiedSaveManager.ResetAlchemyPickups();
            PlayerPrefs.DeleteKey(PickupKey(0));
            PlayerPrefs.DeleteKey(PickupKey(1));
        }

        [RuntimeInitializeOnLoadMethod]
        static void Install()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddToScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToScene(scene);

        static void AddToScene(Scene scene)
        {
            if ((scene.name == "Underworld_Travel" || scene.name == "NineHeaven_Travel")
                && !FindObjectOfType<Alchemy>())
                new GameObject("炼丹交互").AddComponent<Alchemy>();
        }

        void Start()
        {
            activeInstance = this;
            var travel = FindObjectOfType<TravelController>();
            if (!travel) { enabled = false; return; }
            player = travel.transform;
            health = player.GetComponent<Damageable>();
            if (health) health.Damaged += OnDamaged;
            Place(0, "灵草", 1, -1.7f, Color.green);
            Place(1, "云露", 2, -1.65f, Color.cyan);
            Place(2, "白玉丹炉", 2, 1.55f, Color.white);
            if (!Application.isBatchMode) EnsureUgui();
        }

        void EnsureUgui()
        {
            if (uguiCanvas != null) return;
            uguiCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_AlchemyCanvas",
                Ui3ACanvasFactory.SortMainMenu - 22, interactive: true, out uguiGroup);
            uguiCanvas.enabled = false;

            // 近炉/采药轻提示（底部居中）
            var pBg = Ui3ACanvasFactory.CreateImage(uguiCanvas.transform, "NearPrompt",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 186f), new Vector2(260f, 40f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(pBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(pBg.transform, "TopLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            promptTxt = Ui3ACanvasFactory.CreateText(pBg.transform, "Txt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "", Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);
            promptGo = pBg.gameObject;
            promptGo.SetActive(false);

            // 居中丹炉/锻造面板
            var scrim = Ui3ACanvasFactory.CreateImage(uguiCanvas.transform, "ModalRoot",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.024f, 0.030f, 0.78f), raycast: true);
            modalGo = scrim.gameObject;

            var card = Ui3ACanvasFactory.CreateImage(scrim.transform, "FurnaceCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(680f, 446f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(card.transform, "CinnabarTop",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);

            // 顶部双页签：白玉炼丹 | 三合锻造
            BuildModeTab(card.transform, "TabAlchemy", new Vector2(36f, -34f), "白 玉 炼 丹", false, out tabAlchemyTxt, out tabAlchemyLine);
            BuildModeTab(card.transform, "TabForge", new Vector2(178f, -34f), "三 合 锻 造", true, out tabForgeTxt, out tabForgeLine);

            // 右上关闭按钮
            var closeBg = Ui3ACanvasFactory.CreateImage(card.transform, "CloseBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -20f), new Vector2(82f, 30f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(closeBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(closeBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "合 炉", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(Close);

            Ui3ACanvasFactory.CreateHairline(card.transform, "HdrLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -66f), new Vector2(-64f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 中部：左器物图槽 + 右名称/原料/说明
            var iconBox = Ui3ACanvasFactory.CreateImage(card.transform, "IconBox",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -94f), new Vector2(138f, 138f), new Color(0.03f, 0.034f, 0.042f, 0.92f));
            Ui3ACanvasFactory.CreateBorderFrame(iconBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            itemIconRaw = Ui3ACanvasFactory.CreateRawImage(iconBox.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(108f, 108f), null, Color.white);

            titleTxt = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(202f, -96f), new Vector2(-238f, 38f), "",
                Ui3ACanvasFactory.SerifBoldFont, 26, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            reqTxt = Ui3ACanvasFactory.CreateText(card.transform, "Req",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(202f, -142f), new Vector2(-238f, 32f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            descTxt = Ui3ACanvasFactory.CreateText(card.transform, "Desc",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(202f, -180f), new Vector2(-238f, 64f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 炼制进度条
            var pBarBg = Ui3ACanvasFactory.CreateImage(card.transform, "ProgBg",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -274f), new Vector2(-72f, 8f), new Color(0.08f, 0.09f, 0.11f, 0.95f));
            Ui3ACanvasFactory.CreateBorderFrame(pBarBg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
            progressBarFill = Ui3ACanvasFactory.CreateImage(pBarBg.transform, "Fill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Ui3ACanvasFactory.WarmGoldAccent);
            progressBarFill.type = Image.Type.Filled;
            progressBarFill.fillMethod = Image.FillMethod.Horizontal;
            progressBarBgGo = pBarBg.gameObject;
            progressBarBgGo.SetActive(false);

            // 底部双按钮：切换丹方/装备 + 开始炼制/融合
            switchBtn = CreateFurnaceBtn(card.transform, new Vector2(36f, -356f), new Vector2(220f, 48f), "切 换 丹 方", false, out switchBtnTxt, OnSwitchClicked);
            primaryBtn = CreateFurnaceBtn(card.transform, new Vector2(280f, -356f), new Vector2(364f, 48f), "开 始 炼 制", true, out primaryBtnTxt, OnPrimaryClicked);

            modalGo.SetActive(false);
        }

        void BuildModeTab(Transform parent, string name, Vector2 pos, string label, bool targetForge, out Text txt, out Image line)
        {
            var rt = Ui3ACanvasFactory.CreateRect(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                pos, new Vector2(124f, 32f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (finishAt > 0f) return;
                forging = targetForge;
                Sfx.Skill();
                RefreshUgui();
            });
            txt = Ui3ACanvasFactory.CreateText(rt, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            line = Ui3ACanvasFactory.CreateImage(rt, "L",
                new Vector2(0f, 0f), new Vector2(0.82f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, -4f), new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
        }

        static Button CreateFurnaceBtn(Transform parent, Vector2 pos, Vector2 size, string label, bool primary, out Text txtOut, UnityEngine.Events.UnityAction onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, "Btn_" + label,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                pos, size, primary ? Ui3ACanvasFactory.SelectedFrost : Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, primary ? Ui3ACanvasFactory.HairlineBright : Ui3ACanvasFactory.HairlineSoft, 1f);
            if (primary)
                Ui3ACanvasFactory.CreateImage(bg.transform, "Top",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            txtOut = Ui3ACanvasFactory.CreateText(bg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        void OnSwitchClicked()
        {
            if (finishAt > 0f) return;
            if (!forging)
            {
                var recipes = NineHeavenBalanceCatalog.AlchemyRecipes;
                if (recipes != null && recipes.Count > 1)
                    selectedRecipeIdx = (selectedRecipeIdx + 1) % recipes.Count;
            }
            else
            {
                Inventory.EnsureLoaded();
                for (int offset = 1; offset <= Inventory.SlotCount; offset++)
                {
                    int index = (forgeSlot + offset) % Inventory.SlotCount;
                    var item = ItemDb.Get(Inventory.Slots[index].id);
                    if (item == null || !ItemDb.IsEquipment(item.type) || ItemDb.Quality(item.id) >= ItemDb.MaxQuality)
                        continue;
                    forgeSlot = index;
                    break;
                }
            }
            Sfx.Skill();
            RefreshUgui();
        }

        void OnPrimaryClicked()
        {
            if (finishAt > 0f) return;
            if (!forging)
            {
                var recipes = NineHeavenBalanceCatalog.AlchemyRecipes;
                if (recipes != null && recipes.Count > 0)
                {
                    selectedRecipeIdx = Mathf.Clamp(selectedRecipeIdx, 0, recipes.Count - 1);
                    var rec = recipes[selectedRecipeIdx];
                    int herbs = rec.herbItemId > 0 ? Inventory.CountOf(rec.herbItemId) : 0;
                    int cat = rec.catalystItemId > 0 ? Inventory.CountOf(rec.catalystItemId) : 0;
                    if ((rec.herbItemId > 0 && herbs < rec.herbCount) || (rec.catalystItemId > 0 && cat < rec.catalystCount) || Progress.Essence < rec.essenceCost)
                    {
                        Toast.Show("炼丹灵材或灵蕴不足", 1.5f);
                        return;
                    }
                    finishAt = Time.time + Duration;
                }
                else
                {
                    if (Inventory.CountOf(Herb) < 2 || Inventory.CountOf(Dew) < 1) { Toast.Show("灵草或云露不足", 1.5f); return; }
                    finishAt = Time.time + Duration;
                }
                Sfx.Skill();
                RefreshUgui();
            }
            else
            {
                Inventory.EnsureLoaded();
                int id = forgeSlot < 0 ? 0 : Inventory.Slots[forgeSlot].id;
                if (id == 0 || Inventory.CountOf(id) < 3) { Toast.Show("需备齐三件同款同品质装备", 1.5f); return; }
                if (Inventory.TryForge(id))
                {
                    Sfx.Unlock();
                    Toast.Show("锻造完成 · " + ItemDb.NameOf(ItemDb.Upgrade(id)), 2f);
                    forgeSlot = -1;
                    RefreshUgui();
                }
            }
        }

        void RefreshUgui()
        {
            if (uguiCanvas == null || !IsOpen) return;
            Inventory.EnsureLoaded();
            Progress.EnsureLoaded();

            tabAlchemyTxt.color = !forging ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            tabAlchemyLine.enabled = !forging;
            tabForgeTxt.color = forging ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            tabForgeLine.enabled = forging;

            if (!forging)
            {
                var recipes = NineHeavenBalanceCatalog.AlchemyRecipes;
                if (recipes != null && recipes.Count > 0)
                {
                    selectedRecipeIdx = Mathf.Clamp(selectedRecipeIdx, 0, recipes.Count - 1);
                    var rec = recipes[selectedRecipeIdx];
                    int outId = rec.outputItemId;
                    var outDef = ItemDb.Get(outId);
                    itemIconRaw.texture = InkGoldUI.ItemIconTex(outId, outDef != null ? outDef.type : ItemType.Consumable);
                    itemIconRaw.enabled = itemIconRaw.texture != null;

                    int herbs = rec.herbItemId > 0 ? Inventory.CountOf(rec.herbItemId) : 0;
                    int cat = rec.catalystItemId > 0 ? Inventory.CountOf(rec.catalystItemId) : 0;
                    titleTxt.text = $"白玉丹炉  ·  {ItemDb.NameOf(outId)}";

                    string reqLine = "";
                    if (rec.herbItemId > 0 && rec.herbCount > 0)
                        reqLine += $"{ItemDb.NameOf(rec.herbItemId)} {herbs}/{rec.herbCount}";
                    if (rec.catalystItemId > 0 && rec.catalystCount > 0)
                        reqLine += (reqLine.Length > 0 ? "   ·   " : "") + $"{ItemDb.NameOf(rec.catalystItemId)} {cat}/{rec.catalystCount}";
                    if (rec.essenceCost > 0)
                        reqLine += (reqLine.Length > 0 ? "   ·   " : "") + $"灵蕴 {Progress.Essence}/{rec.essenceCost}";
                    reqTxt.text = reqLine;

                    bool refining = finishAt > 0f;
                    progressBarBgGo.SetActive(refining);
                    if (refining)
                    {
                        float p01 = Mathf.Clamp01(1f - (finishAt - Time.time) / Duration);
                        progressBarFill.fillAmount = p01;
                        descTxt.text = $"文火炼制中  ·  {Mathf.CeilToInt(p01 * 100f)}%";
                    }
                    else
                    {
                        descTxt.text = rec.healAmount > 0
                            ? $"服下回复 {rec.healAmount} 点气血  ·  每次成丹 ×{Mathf.Max(1, rec.outputCount)}"
                            : $"丹方 {selectedRecipeIdx + 1} / {recipes.Count}  ·  每次成丹 ×{Mathf.Max(1, rec.outputCount)}";
                    }

                    switchBtn.gameObject.SetActive(recipes.Count > 1);
                    switchBtnTxt.text = $"切 换 丹 方 ({selectedRecipeIdx + 1}/{recipes.Count})";
                    primaryBtnTxt.text = refining ? "炼 制 中 ..." : "开 始 炼 制";
                }
                else
                {
                    itemIconRaw.texture = InkGoldUI.ItemIconTex(Pill, ItemType.Consumable);
                    itemIconRaw.enabled = itemIconRaw.texture != null;
                    titleTxt.text = "白玉丹炉  ·  回元丹";
                    reqTxt.text = $"灵草 {Inventory.CountOf(Herb)}/2   ·   云露 {Inventory.CountOf(Dew)}/1";
                    bool refining = finishAt > 0f;
                    progressBarBgGo.SetActive(refining);
                    if (refining)
                    {
                        float p01 = Mathf.Clamp01(1f - (finishAt - Time.time) / Duration);
                        progressBarFill.fillAmount = p01;
                        descTxt.text = $"文火炼制中  ·  {Mathf.CeilToInt(p01 * 100f)}%";
                    }
                    else descTxt.text = "服下回复 50 点气血与 25 点法力。";
                    switchBtn.gameObject.SetActive(false);
                    primaryBtnTxt.text = refining ? "炼 制 中 ..." : "开 始 炼 制";
                }
            }
            else
            {
                progressBarBgGo.SetActive(false);
                switchBtn.gameObject.SetActive(true);
                int id = forgeSlot < 0 ? 0 : Inventory.Slots[forgeSlot].id;
                var eqDef = id > 0 ? ItemDb.Get(id) : null;
                itemIconRaw.texture = eqDef != null ? InkGoldUI.ItemIconTex(id, eqDef.type) : null;
                itemIconRaw.enabled = itemIconRaw.texture != null;

                int count = id == 0 ? 0 : Inventory.CountOf(id);
                titleTxt.text = id == 0 ? "装备三合锻造" : $"{ItemDb.NameOf(id)}";
                reqTxt.text = id == 0
                    ? "需备齐三件同款同品质的背包装备"
                    : $"{ItemDb.QualityName(id)}  {count} / 3   →   {ItemDb.QualityName(ItemDb.Upgrade(id))} ×1";
                descTxt.text = id == 0
                    ? "点击左侧「选择装备」从行囊中挑选可升阶的兵器或披挂。"
                    : "以丹炉真火熔铸三件同源器物，无损晋升更高品阶。";
                switchBtnTxt.text = id == 0 ? "选 择 装 备" : "切 换 装 备";
                primaryBtnTxt.text = count >= 3 ? "三 合 锻 造 升 阶" : $"装备不足 ({count}/3)";
            }
        }

        void Place(int index, string label, int tier, float x, Color color)
        {
            float z = LevelLayout.TierCenter(tier) + 4f;
            var marker = new GameObject(label).transform;
            marker.SetParent(transform);
            marker.position = new Vector3(x, LevelLayout.Y(z) + 0.25f, z);
            stations[index] = marker;
            var model = index == 2 ? Resources.Load<GameObject>("Alchemy/JadeFurnace") : null;
            if (model) Instantiate(model, marker, false);
            else
            {
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(marker, false);
                orb.transform.localScale = Vector3.one * (index == 2 ? 0.75f : 0.24f);
                orb.GetComponent<Renderer>().material.color = color;
            }
        }

        void OnDamaged(DamageInfo info) => Close();

        void OnDestroy()
        {
            if (activeInstance == this) activeInstance = null;
            if (health) health.Damaged -= OnDamaged;
            Close();
        }

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            remoteOpen = false;
            finishAt = 0;
            forging = false;
            forgeSlot = -1;
            InkGoldUI.NotifyModalClosed();
        }

        void Update()
        {
            if (!player) return;
            for (int i = 0; i < 2; ++i)
                stations[i].gameObject.SetActive(!IsPicked(i));

            if (IsOpen)
            {
                if ((!remoteOpen && Nearby != 2) || MainMenu.IsOpen || Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
                if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiCanvas != null)
                {
                    if (!uguiCanvas.enabled) uguiCanvas.enabled = true;
                    if (promptGo.activeSelf) promptGo.SetActive(false);
                    if (!modalGo.activeSelf) { modalGo.SetActive(true); RefreshUgui(); }
                    else if (finishAt > 0f) RefreshUgui();
                }
                if (finishAt <= 0 || Time.time < finishAt) return;
                finishAt = 0;
                CompleteAlchemyCraft();
                RefreshUgui();
                return;
            }

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiCanvas != null)
            {
                if (modalGo.activeSelf) modalGo.SetActive(false);
                int nearIdx = (!InkGoldUI.IsAnyModalOpen && !MainMenu.IsOpen) ? Nearby : -1;
                bool showPrompt = nearIdx >= 0 && stations[nearIdx] != null && stations[nearIdx].gameObject.activeSelf;
                if (uguiCanvas.enabled != showPrompt) uguiCanvas.enabled = showPrompt;
                if (promptGo.activeSelf != showPrompt) promptGo.SetActive(showPrompt);
                if (showPrompt && nearIdx != lastPromptIdx)
                {
                    lastPromptIdx = nearIdx;
                    promptTxt.text = "[ G ]   " + (nearIdx == 2 ? "开炉炼丹" : "采集 " + stations[nearIdx].name);
                }
                else if (!showPrompt) lastPromptIdx = -99;
            }

            if (InkGoldUI.IsInputBlocked || (health && !health.IsAlive) || !Input.GetKeyDown(KeyCode.G)) return;
            int index = Nearby;
            if (index == 2) IsOpen = true;
            else if (index >= 0 && stations[index].gameObject.activeSelf)
            {
                int count = index == 0 ? 2 : 1;
                int item = index == 0 ? Herb : Dew;
                if (Inventory.CountOf(item) == 0 && Inventory.Add(item, count))
                {
                    UnifiedSaveManager.MarkAlchemyPickupCollected(index);
                    PlayerPrefs.SetInt(PickupKey(index), 1);
                    PlayerPrefs.Save();
                    Toast.Show($"{ItemDb.NameOf(item)} ×{count}", 1.8f);
                }
                else Toast.Show("背包已满或已有该材料", 1.8f);
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!player) return;
            if (!IsOpen)
            {
                if (InkGoldUI.IsAnyModalOpen) return;
                int index = Nearby;
                if (index >= 0 && stations[index].gameObject.activeSelf)
                    InkGoldUI.DrawText(new Rect(0, Screen.height * .72f, Screen.width, 30),
                        "G  " + (index == 2 ? "开炉炼丹" : "采集" + stations[index].name),
                        InkGoldUI.SansFont, 19, InkGoldUI.Ivory, TextAnchor.MiddleCenter);
                return;
            }

            InkGoldUI.DrawModalBackdrop();
            float width = Mathf.Min(440, Screen.width - 24);
            var panel = new Rect((Screen.width - width) / 2, (Screen.height - 230) / 2, width, 230);
            InkGoldUI.DrawModalFrame(panel);
            if (finishAt <= 0 && InkGoldUI.DrawStyledButton(
                new Rect(panel.xMax - 92, panel.y + 19, 75, 33), forging ? "炼丹" : "锻造", 15))
                forging = !forging;
            if (forging)
            {
                DrawForge(panel);
                return;
            }
            var recipes = NineHeavenBalanceCatalog.AlchemyRecipes;
            if (recipes != null && recipes.Count > 0)
            {
                selectedRecipeIdx = Mathf.Clamp(selectedRecipeIdx, 0, recipes.Count - 1);
                var rec = recipes[selectedRecipeIdx];
                int outId = rec.outputItemId;
                int herbs = rec.herbItemId > 0 ? Inventory.CountOf(rec.herbItemId) : 0;
                int cat = rec.catalystItemId > 0 ? Inventory.CountOf(rec.catalystItemId) : 0;
                bool hasEssence = Progress.Essence >= rec.essenceCost;
                bool canCraft = finishAt <= 0
                    && (rec.herbItemId <= 0 || herbs >= rec.herbCount)
                    && (rec.catalystItemId <= 0 || cat >= rec.catalystCount)
                    && hasEssence;

                InkGoldUI.DrawText(new Rect(panel.x, panel.y + 18, width, 40),
                    $"白玉丹炉 · {ItemDb.NameOf(outId)}",
                    InkGoldUI.KaiFont, 24, InkGoldUI.GoldBright, TextAnchor.MiddleCenter);

                if (recipes.Count > 1 && finishAt <= 0 && InkGoldUI.DrawStyledButton(
                    new Rect(panel.x + 18, panel.y + 19, 75, 33), "换丹方", 14))
                    selectedRecipeIdx = (selectedRecipeIdx + 1) % recipes.Count;

                string reqLine = "";
                if (rec.herbItemId > 0 && rec.herbCount > 0)
                    reqLine += $"{ItemDb.NameOf(rec.herbItemId)} {herbs}/{rec.herbCount}";
                if (rec.catalystItemId > 0 && rec.catalystCount > 0)
                    reqLine += (reqLine.Length > 0 ? "   " : "") + $"{ItemDb.NameOf(rec.catalystItemId)} {cat}/{rec.catalystCount}";
                if (rec.essenceCost > 0)
                    reqLine += (reqLine.Length > 0 ? "   " : "") + $"灵蕴 {Progress.Essence}/{rec.essenceCost}";

                InkGoldUI.DrawText(new Rect(panel.x + 12, panel.y + 70, width - 24, 32), reqLine,
                    InkGoldUI.SansFont, 15, InkGoldUI.Ivory, TextAnchor.MiddleCenter);

                string desc = finishAt > 0
                    ? $"炼制中  {Mathf.CeilToInt(Mathf.Clamp01(1 - (finishAt - Time.time) / Duration) * 100)}%"
                    : (rec.healAmount > 0 ? $"服下回复 {rec.healAmount} 点生命 · 产出 ×{rec.outputCount}" : $"丹方 {selectedRecipeIdx + 1}/{recipes.Count} · 产出 ×{rec.outputCount}");
                InkGoldUI.DrawText(new Rect(panel.x, panel.y + 109, width, 32), desc,
                    InkGoldUI.SansFont, 15, InkGoldUI.Ivory, TextAnchor.MiddleCenter);

                if (InkGoldUI.DrawStyledButton(new Rect(panel.x + 20, panel.y + 163, width / 2 - 28, 40),
                    "开始炼制", 17, canCraft))
                    finishAt = Time.time + Duration;
                if (InkGoldUI.DrawStyledButton(new Rect(panel.center.x + 8, panel.y + 163, width / 2 - 28, 40),
                    "关闭", 17)) Close();
                return;
            }

            int fallbackHerbs = Inventory.CountOf(Herb);
            int fallbackDew = Inventory.CountOf(Dew);
            InkGoldUI.DrawText(new Rect(panel.x, panel.y + 18, width, 40), "白玉丹炉 · 回元丹",
                InkGoldUI.KaiFont, 25, InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
            InkGoldUI.DrawText(new Rect(panel.x, panel.y + 70, width, 32), $"灵草 {fallbackHerbs}/2　　云露 {fallbackDew}/1",
                InkGoldUI.SansFont, 17, InkGoldUI.Ivory, TextAnchor.MiddleCenter);
            InkGoldUI.DrawText(new Rect(panel.x, panel.y + 109, width, 32), finishAt > 0
                ? $"炼制中  {Mathf.CeilToInt(Mathf.Clamp01(1 - (finishAt - Time.time) / Duration) * 100)}%"
                : "服下回复 50 点生命和 25 点法力",
                InkGoldUI.SansFont, 16, InkGoldUI.Ivory, TextAnchor.MiddleCenter);
            if (InkGoldUI.DrawStyledButton(new Rect(panel.x + 20, panel.y + 163, width / 2 - 28, 40),
                "开始炼制", 17, finishAt <= 0 && fallbackHerbs >= 2 && fallbackDew >= 1))
                finishAt = Time.time + Duration;
            if (InkGoldUI.DrawStyledButton(new Rect(panel.center.x + 8, panel.y + 163, width / 2 - 28, 40),
                "关闭", 17)) Close();
        }

        void CompleteAlchemyCraft()
        {
            var recipes = NineHeavenBalanceCatalog.AlchemyRecipes;
            if (recipes != null && recipes.Count > 0)
            {
                selectedRecipeIdx = Mathf.Clamp(selectedRecipeIdx, 0, recipes.Count - 1);
                var rec = recipes[selectedRecipeIdx];
                if (Progress.Essence < rec.essenceCost)
                {
                    Toast.Show("灵蕴不足，无法成丹", 2f);
                    return;
                }
                bool ok = Inventory.TryCraftAlchemy(rec.outputItemId, Mathf.Max(1, rec.outputCount),
                    rec.herbItemId, rec.herbCount, rec.catalystItemId, rec.catalystCount);
                if (ok)
                {
                    Progress.TrySpendEssence(rec.essenceCost);
                    ItemCrafted?.Invoke(rec.outputItemId, Mathf.Max(1, rec.outputCount));
                    Toast.Show($"出炉 · {ItemDb.NameOf(rec.outputItemId)} ×{Mathf.Max(1, rec.outputCount)}", 2f);
                }
                else
                {
                    Toast.Show("材料不足或背包已满", 2f);
                }
                return;
            }

            bool crafted = Inventory.TryRefinePill();
            if (crafted) ItemCrafted?.Invoke(Pill, 1);
            Toast.Show(crafted ? "出炉 · 回元丹 ×1" : "材料不足或背包已满", 2f);
        }

        void DrawForge(Rect panel)
        {
            Inventory.EnsureLoaded();
            int id = forgeSlot < 0 ? 0 : Inventory.Slots[forgeSlot].id;
            InkGoldUI.DrawText(new Rect(panel.x, panel.y + 18, panel.width, 40), "装备融合",
                InkGoldUI.KaiFont, 25, InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
            if (InkGoldUI.DrawStyledButton(new Rect(panel.x + 20, panel.y + 65, panel.width - 40, 35),
                id == 0 ? "选择装备" : ItemDb.NameOf(id) + " · 切换", 17))
            {
                for (int offset = 1; offset <= Inventory.SlotCount; offset++)
                {
                    int index = (forgeSlot + offset) % Inventory.SlotCount;
                    var item = ItemDb.Get(Inventory.Slots[index].id);
                    if (item == null || !ItemDb.IsEquipment(item.type) || ItemDb.Quality(item.id) >= ItemDb.MaxQuality)
                        continue;
                    forgeSlot = index;
                    break;
                }
            }

            int count = id == 0 ? 0 : Inventory.CountOf(id);
            string recipe = id == 0 ? "消耗三件同款同品质的背包装备"
                : $"{ItemDb.QualityName(id)} {count}/3   →   {ItemDb.QualityName(ItemDb.Upgrade(id))} ×1";
            InkGoldUI.DrawText(new Rect(panel.x, panel.y + 110, panel.width, 32), recipe,
                InkGoldUI.SansFont, 16, InkGoldUI.Ivory, TextAnchor.MiddleCenter);
            if (InkGoldUI.DrawStyledButton(new Rect(panel.x + 20, panel.y + 163, panel.width / 2 - 28, 40),
                "融合三件", 17, count >= 3) && Inventory.TryForge(id))
            {
                Toast.Show("锻造完成 · " + ItemDb.NameOf(ItemDb.Upgrade(id)), 2f);
                forgeSlot = -1;
            }
            if (InkGoldUI.DrawStyledButton(new Rect(panel.center.x + 8, panel.y + 163, panel.width / 2 - 28, 40),
                "关闭", 17)) Close();
        }
    }
}

