using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》原创「乌丝栏 · 云梦残卷」人物佩装（方案 A 中轴构图）与随身行囊（一笔禅圆遗珍录）：
    /// - 人物页：九重天石阶雾霭实景、无框居中 3D 悟空立像（冷暖三点轮廓光）、左右 6 枚乌丝栏无重框器物槽、
    ///   左侧套装激活状态与竖排书法、右侧无框属性列（支持点槽直选多件装备 + 实时增减对比 + [F] 一键最优配装）；
    /// - 行囊页：5 档分类筛选、6×4（24 格）乌丝栏古籍界格、右侧「一笔水墨禅圆」宝物鉴赏手记与特殊词条展示。
    /// </summary>
    [DefaultExecutionOrder(220)]
    public class InventoryUI : MonoBehaviour
    {
        public Color panel = new Color(0.06f, 0.05f, 0.05f, 0.95f);
        public Color gold = new Color(0.94f, 0.76f, 0.32f);
        public new Color light = new Color(0.95f, 0.91f, 0.83f);
        public Color dim = new Color(0.55f, 0.5f, 0.45f);

        bool open;
        public bool IsOpen => open;
        public static bool IsPanelOpen { get; private set; }

        int selectedBagIdx = -1;
        ItemType selectedEquipSlot = ItemType.Weapon;
        int previewCandidateBagIdx = -1;
        int bagCategory; // 0=全部, 1=披挂, 2=丹药, 3=天书/任务, 4=灵材
        Vector2 candidateScroll;

        bool hasGameFlow;
        SkillHUD skillHud;

        // 实时 3D 悟空立像预览渲染资源（Layer 31 棚拍渲染）
        const int PreviewLayer = 31;
        RenderTexture previewRT;
        Camera previewCam;
        Light keyLight, rimLight;
        float previewYaw;
        bool characterOpen;
        bool draggingModel;
        float lastDragX;
        bool hasPreviewFrame;
        Transform cachedPlayer;

        struct SavedLayer { public GameObject go; public int layer; }
        struct SavedLightMask { public Light light; public int cullingMask; }
        readonly List<SavedLayer> savedLayers = new List<SavedLayer>(64);
        readonly List<SavedLightMask> savedLights = new List<SavedLightMask>(32);

        // 方案 A 中轴左右 6 槽对称布局
        static readonly ItemType[] LeftSlots = { ItemType.Helm, ItemType.Armor, ItemType.Bracer };
        static readonly ItemType[] RightSlots = { ItemType.Weapon, ItemType.Boots, ItemType.Charm };
        static readonly string[] BagCategories = { "全部", "披挂", "丹药", "天书", "灵材" };

        void Start()
        {
            hasGameFlow = FindObjectOfType<GameFlow>() != null;
            IsPanelOpen = false;
        }

        void Update()
        {
            if (MainMenu.IsOpen || GameFlow.IsModalOpen || Alchemy.IsOpen || GuideSystem.IsOpen || LoreReaderUI.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.B))
            {
                if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                {
                    NineHeavenUnifiedHubUI.EnsureExists().ToggleTab(UnifiedHubTab.Bag);
                    return;
                }
                Toggle();
            }
            if (!hasGameFlow && open && Input.GetKeyDown(KeyCode.Escape)) Close();
            if (open && characterOpen && Input.GetKeyDown(KeyCode.F))
            {
                Inventory.EquipBestAll();
                previewCandidateBagIdx = -1;
            }
            if (open) InkGoldUI.SyncCursorState();
        }

        void LateUpdate()
        {
            if (!open) return;
            if (characterOpen) RenderPaperDollPreview();
        }

        void OnDestroy()
        {
            bool wasOpen = open || IsPanelOpen;
            open = false;
            IsPanelOpen = false;
            if (wasOpen) InkGoldUI.SyncCursorState();
            if (previewRT != null) { previewRT.Release(); Destroy(previewRT); }
            if (previewCam != null) Destroy(previewCam.gameObject);
            if (keyLight != null) Destroy(keyLight.gameObject);
            if (rimLight != null) Destroy(rimLight.gameObject);
        }

        public void Toggle() { if (open && !characterOpen) Close(); else Open(); }
        public void Open()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Bag);
                return;
            }
            OpenPage(false);
        }
        public void OpenCharacter()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Attire);
                return;
            }
            OpenPage(true);
        }

        void OpenPage(bool showCharacter)
        {
            if (open && characterOpen == showCharacter) return;
            characterOpen = showCharacter;
            open = true;
            IsPanelOpen = true;

            if (skillHud == null) skillHud = FindObjectOfType<SkillHUD>();
            if (skillHud != null && skillHud.IsOpen) skillHud.Close();

            selectedBagIdx = FindFirstOccupiedBagIndex();
            previewCandidateBagIdx = -1;
            draggingModel = false;
            Inventory.EnsureLoaded();
            InkGoldUI.SyncCursorState();
        }

        public void Close()
        {
            if (!open && !IsPanelOpen) return;
            open = false;
            IsPanelOpen = false;
            draggingModel = false;
            InkGoldUI.NotifyModalClosed();
        }

        static int FindFirstOccupiedBagIndex()
        {
            Inventory.EnsureLoaded();
            for (int i = 0; i < Inventory.SlotCount; i++)
                if (Inventory.Slots[i].id != 0) return i;
            return -1;
        }

        Transform FindPlayerTransform()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        void EnsurePreviewRig()
        {
            if (previewRT == null)
            {
                previewRT = new RenderTexture(768, 1152, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 4,
                    filterMode = FilterMode.Bilinear
                };
                previewRT.Create();
            }

            if (previewCam == null)
            {
                var cGo = new GameObject("InventoryPaperDollCam");
                cGo.hideFlags = HideFlags.HideAndDontSave;
                previewCam = cGo.AddComponent<Camera>();
                previewCam.enabled = false;
                previewCam.clearFlags = CameraClearFlags.SolidColor;
                previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                previewCam.cullingMask = 1 << PreviewLayer;
                previewCam.fieldOfView = 26f;
                previewCam.nearClipPlane = 0.2f;
                previewCam.farClipPlane = 20f;
                previewCam.targetTexture = previewRT;
                previewCam.allowHDR = false;
            }

            if (keyLight == null)
            {
                var kGo = new GameObject("InventoryPaperDollKeyLight");
                kGo.hideFlags = HideFlags.HideAndDontSave;
                keyLight = kGo.AddComponent<Light>();
                keyLight.type = LightType.Directional;
                keyLight.cullingMask = 1 << PreviewLayer;
                keyLight.color = new Color(1.00f, 0.93f, 0.80f);
                keyLight.intensity = 1.05f;
                keyLight.shadows = LightShadows.None;
                keyLight.enabled = false;
            }

            if (rimLight == null)
            {
                var rGo = new GameObject("InventoryPaperDollRimLight");
                rGo.hideFlags = HideFlags.HideAndDontSave;
                rimLight = rGo.AddComponent<Light>();
                rimLight.type = LightType.Directional;
                rimLight.cullingMask = 1 << PreviewLayer;
                rimLight.color = new Color(0.68f, 0.90f, 0.88f);
                rimLight.intensity = 0.85f;
                rimLight.shadows = LightShadows.None;
                rimLight.enabled = false;
            }
        }

        void RenderPaperDollPreview()
        {
            Transform p = FindPlayerTransform();
            if (p == null) { hasPreviewFrame = false; return; }

            EnsurePreviewRig();
            var renderers = p.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) { hasPreviewFrame = false; return; }

            bool oldFog = RenderSettings.fog;
            var oldAmbientMode = RenderSettings.ambientMode;
            Color oldAmbient = RenderSettings.ambientLight;
            float oldReflIntensity = RenderSettings.reflectionIntensity;
            savedLayers.Clear();
            savedLights.Clear();

            try
            {
                int previewBit = 1 << PreviewLayer;
                var allLights = FindObjectsOfType<Light>();
                for (int i = 0; i < allLights.Length; i++)
                {
                    Light l = allLights[i];
                    if (l == null || l == keyLight || l == rimLight || !l.enabled) continue;
                    if ((l.cullingMask & previewBit) != 0)
                    {
                        savedLights.Add(new SavedLightMask { light = l, cullingMask = l.cullingMask });
                        l.cullingMask &= ~previewBit;
                    }
                }

                RenderSettings.fog = false;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.24f, 0.27f, 0.29f);
                RenderSettings.reflectionIntensity = 0.45f;

                bool anyVisible = false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    savedLayers.Add(new SavedLayer { go = r.gameObject, layer = r.gameObject.layer });
                    if (!r.enabled || r.forceRenderingOff) continue;
                    if (r is SkinnedMeshRenderer || r is MeshRenderer)
                    {
                        r.gameObject.layer = PreviewLayer;
                        anyVisible = true;
                    }
                }

                if (!anyVisible) { hasPreviewFrame = false; return; }

                Vector3 focus = p.position + Vector3.up * 0.86f;
                float camYaw = p.eulerAngles.y + 180f + previewYaw;
                Quaternion rot = Quaternion.Euler(5f, camYaw, 0f);
                float dist = 4.65f;

                previewCam.transform.position = focus - (rot * Vector3.forward) * dist;
                previewCam.transform.LookAt(focus);

                Vector3 keyPos = previewCam.transform.position - previewCam.transform.right * 2.1f + Vector3.up * 2.2f;
                keyLight.transform.rotation = Quaternion.LookRotation(focus - keyPos);
                Vector3 rimPos = focus + (rot * Vector3.forward) * 2.0f + previewCam.transform.right * 2.0f + Vector3.up * 1.5f;
                rimLight.transform.rotation = Quaternion.LookRotation(focus - rimPos);

                keyLight.enabled = true;
                rimLight.enabled = true;
                previewCam.enabled = true;
                previewCam.Render();
                hasPreviewFrame = true;
            }
            finally
            {
                if (previewCam != null) previewCam.enabled = false;
                if (keyLight != null) keyLight.enabled = false;
                if (rimLight != null) rimLight.enabled = false;
                RenderSettings.fog = oldFog;
                RenderSettings.ambientMode = oldAmbientMode;
                RenderSettings.ambientLight = oldAmbient;
                RenderSettings.reflectionIntensity = oldReflIntensity;
                for (int i = 0; i < savedLights.Count; i++)
                    if (savedLights[i].light != null) savedLights[i].light.cullingMask = savedLights[i].cullingMask;
                for (int i = 0; i < savedLayers.Count; i++)
                    if (savedLayers[i].go != null) savedLayers[i].go.layer = savedLayers[i].layer;
            }
        }

        void OnGUI()
        {
            if (!open) return;
            GUI.depth = -30;
            Inventory.EnsureLoaded();
            Progress.EnsureLoaded();

            float s = InkGoldUI.FitScale;
            int F(float pt) => Mathf.RoundToInt(pt * s);

            if (characterOpen)
                InkGoldUI.DrawCharacterSanctumBackdrop();
            else
                InkGoldUI.DrawBagEnsoBackdrop();

            float x = Screen.width * 0.055f;
            float y = Screen.height * 0.032f;
            float w = Screen.width * 0.89f;
            float top = y + 66f * s;
            float footer = Screen.height - 44f * s;

            InkGoldUI.DrawPrepTabs(new Rect(x, y, w, 40f * s),
                characterOpen ? InkGoldUI.PrepPage.Character : InkGoldUI.PrepPage.Inventory);
            if (!open) return;

            if (characterOpen)
            {
                DrawCharacterPage(new Rect(x, top, w, footer - top - 8f * s), s, F);
                DrawBottomRuleAndHints(x, footer, w, s, F,
                    "左键拖动旋转立像  ·  双击复位",
                    "[F] 最优配装    [B] 行囊    [V] 神通    [ESC] 关闭");
            }
            else
            {
                DrawBagPage(new Rect(x, top, w, footer - top - 8f * s), s, F);
                int used = CountUsedBagSlots();
                DrawBottomRuleAndHints(x, footer, w, s, F,
                    $"行囊负重  {used} / {Inventory.SlotCount}   ·   双击服用或换装",
                    "[B / ESC] 关闭    [V] 神通");
            }
        }

        static void DrawBottomRuleAndHints(float x, float footer, float w, float s, System.Func<float, int> F, string leftText, string rightText)
        {
            InkGoldUI.DrawFadeHairline(new Rect(x, footer, w, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w * 0.5f, 30f * s), leftText,
                InkGoldUI.ScrollFont, F(13f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(x + w * 0.5f, footer + 4f * s, w * 0.5f, 30f * s), rightText,
                InkGoldUI.ScrollFont, F(13f), InkGoldUI.PrepMuted, TextAnchor.MiddleRight);
        }

        // =====================================================================
        // 一、人物与佩装页（方案 A 中轴构图 · 乌丝栏云梦残卷 · 零黄色斜涂）
        // =====================================================================

        void DrawCharacterPage(Rect area, float s, System.Func<float, int> F)
        {
            float cx = area.x + area.width * 0.46f;

            // 1. 最左侧：竖排书法「孙悟空」+ 乌丝栏双垂线 + 朱砂「圣」印 + 激活套装详情
            DrawLeftTitleAndSets(new Rect(area.x, area.y + 18f * s, area.width * 0.19f, area.height - 28f * s), s, F);

            // 2. 中轴：无框 3D 悟空立像（直接立于昆仑浅雾，无底座无黑框）
            float modelW = Mathf.Min(area.width * 0.28f, 360f * s);
            Rect modelRect = new Rect(cx - modelW * 0.5f, area.y + 8f * s, modelW, area.height - 16f * s);
            if (hasPreviewFrame && previewRT != null)
                GUI.DrawTexture(modelRect, previewRT, ScaleMode.ScaleToFit, true);

            var ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && ev.clickCount == 2 && modelRect.Contains(ev.mousePosition))
            {
                previewYaw = 0f;
                draggingModel = false;
                ev.Use();
            }
            HandleModelDrag(modelRect);

            // 3. 中轴左右对称 6 枚乌丝栏无重框器物槽（每侧 3 枚）
            float slotSz = Mathf.Clamp(area.height * 0.145f, 70f * s, 96f * s);
            float slotGap = Mathf.Clamp(area.height * 0.088f, 36f * s, 58f * s);
            float slotsTotalH = slotSz * 3f + slotGap * 2f;
            float slotsStartY = area.y + (area.height - slotsTotalH) * 0.46f;
            float leftSlotX = cx - modelW * 0.5f - slotSz - 24f * s;
            float rightSlotX = cx + modelW * 0.5f + 24f * s;

            for (int i = 0; i < 3; i++)
            {
                float sy = slotsStartY + i * (slotSz + slotGap);
                DrawSymmetricEquipSlot(new Rect(leftSlotX, sy, slotSz, slotSz), LeftSlots[i], s, F);
                DrawSymmetricEquipSlot(new Rect(rightSlotX, sy, slotSz, slotSz), RightSlots[i], s, F);
            }

            // 4. 最右侧：无框乌丝栏修行属性 + 实时对比 + 点槽多件「择装」候选列表
            float rightPanelX = rightSlotX + slotSz + 42f * s;
            float rightPanelW = Mathf.Max(220f * s, area.xMax - rightPanelX);
            DrawRightStatsAndPicker(new Rect(rightPanelX, area.y + 12f * s, rightPanelW, area.height - 20f * s), s, F);
        }

        void DrawLeftTitleAndSets(Rect r, float s, System.Func<float, int> F)
        {
            // 宋版乌丝栏竖向双极细界线夹「孙悟空」竖排书法
            float colX = r.x + 14f * s;
            float colW = 54f * s;
            InkGoldUI.DrawFadeHairline(new Rect(colX, r.y, 1f, 220f * s), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.30f));
            InkGoldUI.DrawFadeHairline(new Rect(colX + colW, r.y, 1f, 220f * s), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.30f));

            string hero = "孙悟空";
            for (int i = 0; i < hero.Length; i++)
            {
                InkGoldUI.DrawText(new Rect(colX, r.y + 12f * s + i * 48f * s, colW, 46f * s),
                    hero[i].ToString(), InkGoldUI.BrushFont, F(38f), InkGoldUI.Ivory, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            }
            InkGoldUI.DrawCinnabarSeal(new Rect(colX + (colW - 24f * s) * 0.5f, r.y + 168f * s, 24f * s, 24f * s), "圣", 0.92f);

            string sub = "齐天大圣·忆西游";
            for (int i = 0; i < sub.Length; i++)
            {
                InkGoldUI.DrawText(new Rect(colX + colW + 8f * s, r.y + 14f * s + i * 20f * s, 22f * s, 20f * s),
                    sub[i].ToString(), InkGoldUI.ScrollFont, F(13f), InkGoldUI.PrepMuted, TextAnchor.MiddleCenter);
            }

            // 下半：无框套装共鸣状态（实时统计六大披挂套装穿戴件数）
            float setY = r.y + 242f * s;
            InkGoldUI.DrawFadeHairline(new Rect(r.x, setY, r.width - 10f * s, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.30f));
            setY += 12f * s;

            bool anySet = false;
            for (int i = 0; i < ItemDb.Sets.Length; i++)
            {
                var set = ItemDb.Sets[i];
                int cnt = Inventory.GetSetEquippedCount(set.id);
                if (cnt <= 0) continue;
                anySet = true;

                InkGoldUI.DrawText(new Rect(r.x, setY, r.width, 22f * s),
                    $"{set.name}  ({cnt}/4)", InkGoldUI.ScrollFont, F(14f),
                    cnt >= 2 ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft);
                setY += 24f * s;

                InkGoldUI.DrawWrappedText(new Rect(r.x, setY, r.width - 6f * s, 36f * s),
                    $"{set.twoPieceTitle}：{set.twoPieceDesc}", InkGoldUI.SansFont, F(11.5f),
                    cnt >= 2 ? InkGoldUI.KunlunCyan : InkGoldUI.InkMuted, TextAnchor.UpperLeft);
                setY += 38f * s;

                InkGoldUI.DrawWrappedText(new Rect(r.x, setY, r.width - 6f * s, 44f * s),
                    $"{set.fourPieceTitle}：{set.fourPieceDesc}", InkGoldUI.SansFont, F(11.5f),
                    cnt >= 4 ? InkGoldUI.GoldBright : InkGoldUI.InkMuted, TextAnchor.UpperLeft);
                setY += 50f * s;
            }

            if (!anySet)
            {
                InkGoldUI.DrawText(new Rect(r.x, setY, r.width, 22f * s), "套装共鸣 · 尚未激活",
                    InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
                InkGoldUI.DrawWrappedText(new Rect(r.x, setY + 26f * s, r.width - 6f * s, 68f * s),
                    "九重天可依次收集【初始云纹 → 玄铁 → 玄金云龙 → 炽焰赤金 → 镇岳玄铜重甲】，佩齐 2 / 4 件激活强力共鸣。",
                    InkGoldUI.SansFont, F(11.5f), InkGoldUI.InkMuted, TextAnchor.UpperLeft);
            }
        }

        void DrawSymmetricEquipSlot(Rect r, ItemType slotType, float s, System.Func<float, int> F)
        {
            int eqId = Inventory.GetEquippedId(slotType);
            var def = eqId != 0 ? ItemDb.Get(eqId) : null;
            bool selected = selectedEquipSlot == slotType;
            bool hovered = r.Contains(Event.current.mousePosition);
            Color rarityCol = eqId != 0 ? ItemDb.RarityColor(eqId) : InkGoldUI.KunlunCyanBorder;

            // 干净的乌丝栏无重框器物槽（零黄色斜涂！）
            InkGoldUI.DrawUisilanSlot(r, selected, hovered, def != null, rarityCol);

            float pad = r.width * 0.16f;
            Rect iconR = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            if (def != null)
                InkGoldUI.DrawTex(iconR, InkGoldUI.ItemIconTex(eqId, slotType), 0.96f);
            else
                InkGoldUI.DrawTex(iconR, InkGoldUI.EquipSlotSilhouette(slotType), 0.34f);

            // 若有特殊遗珍词条，右上微末朱砂「珍」或「佩」小印；左下微绘 1–3 枚小品级星点（下/中/上品）
            if (def != null)
            {
                if (!string.IsNullOrEmpty(def.specialEffectId) || selected)
                {
                    float sealSz = 17f * s;
                    string glyph = !string.IsNullOrEmpty(def.specialEffectId) ? "珍" : "佩";
                    InkGoldUI.DrawCinnabarSeal(new Rect(r.xMax - sealSz - 3f, r.y + 3f, sealSz, sealSz), glyph, 0.90f);
                }
                DrawSubGradePips(r, eqId, rarityCol, s);
            }

            // 槽位下方极简部位名（若已佩装且选中，则淡淡显出器物名）
            string caption = def != null && selected ? def.name : ItemDb.SlotLabel(slotType);
            InkGoldUI.DrawText(new Rect(r.x - 24f * s, r.yMax + 4f * s, r.width + 48f * s, 20f * s),
                caption, InkGoldUI.ScrollFont, F(12.5f),
                selected ? InkGoldUI.GoldBright : (def != null ? InkGoldUI.Ivory : InkGoldUI.PrepMuted), TextAnchor.MiddleCenter);

            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                selectedEquipSlot = slotType;
                previewCandidateBagIdx = -1;
            }
        }

        void DrawRightStatsAndPicker(Rect r, float s, System.Func<float, int> F)
        {
            float cy = r.y;

            // 境界抬头 + 极细 1.5px 灵蕴进度丝线（零厚重框）
            InkGoldUI.DrawText(new Rect(r.x, cy, r.width * 0.65f, 28f * s),
                $"第{InkGoldUI.ToChineseNumeral(Progress.Level, false)}境 · 修行",
                InkGoldUI.ScrollFont, F(20f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(r.x, cy + 2f * s, r.width, 24f * s),
                $"Lv.{Progress.Level}", InkGoldUI.SansFont, F(14f), InkGoldUI.Ivory, TextAnchor.MiddleRight);
            cy += 32f * s;

            float expFrac = Mathf.Clamp01(Progress.Essence / (float)Mathf.Max(1, Progress.EssenceToNext));
            InkGoldUI.Fill(new Rect(r.x, cy, r.width, 2f), new Color(1f, 1f, 1f, 0.12f));
            if (expFrac > 0.005f)
                InkGoldUI.Fill(new Rect(r.x, cy, r.width * expFrac, 2f), InkGoldUI.GoldSoft);
            cy += 14f * s;

            // 当前基础属性 + 候选装备实时对比计算
            Inventory.GetBonuses(out float curAtk, out float curHp, out float curMp);
            float baseHp = 120f + Progress.MaxHealthBonus + curHp;
            float baseMp = 100f + Progress.MaxManaBonus + curMp;
            float baseAtkMul = (1f + curAtk) * Progress.DamageMultiplier;
            float baseCrit = Inventory.CriticalChance;

            bool hasPreview = previewCandidateBagIdx >= 0 && previewCandidateBagIdx < Inventory.SlotCount
                           && Inventory.Slots[previewCandidateBagIdx].id != 0;
            float preHp = baseHp, preMp = baseMp, preAtkMul = baseAtkMul, preCrit = baseCrit;
            if (hasPreview)
            {
                int candId = Inventory.Slots[previewCandidateBagIdx].id;
                Inventory.PreviewBonusesWith(selectedEquipSlot, candId, out float pAtk, out float pHp, out float pMp, out float pCrit);
                preHp = 120f + Progress.MaxHealthBonus + pHp;
                preMp = 100f + Progress.MaxManaBonus + pMp;
                preAtkMul = (1f + pAtk) * Progress.DamageMultiplier;
                preCrit = pCrit;
            }

            DrawEditorialStatRow(new Rect(r.x, cy, r.width, 26f * s), "气血上限", $"{baseHp:0}", hasPreview ? preHp - baseHp : 0f, $"{preHp:0}", s, F); cy += 28f * s;
            DrawEditorialStatRow(new Rect(r.x, cy, r.width, 26f * s), "法力上限", $"{baseMp:0}", hasPreview ? preMp - baseMp : 0f, $"{preMp:0}", s, F); cy += 28f * s;
            DrawEditorialStatRow(new Rect(r.x, cy, r.width, 26f * s), "攻击倍率", $"{baseAtkMul:P0}", hasPreview ? preAtkMul - baseAtkMul : 0f, $"{preAtkMul:P0}", s, F); cy += 28f * s;
            DrawEditorialStatRow(new Rect(r.x, cy, r.width, 26f * s), "暴击率", $"{baseCrit:P1}", hasPreview ? preCrit - baseCrit : 0f, $"{preCrit:P1}", s, F); cy += 28f * s;
            DrawEditorialStatRow(new Rect(r.x, cy, r.width, 26f * s), "幸运", $"{Inventory.Luck}", 0f, "", s, F); cy += 34f * s;

            // 分隔线 → 当前选中槽位「择装」候选列表（多件装备挑最好的直接穿！）
            InkGoldUI.DrawFadeHairline(new Rect(r.x, cy, r.width, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.42f));
            cy += 10f * s;

            int eqId = Inventory.GetEquippedId(selectedEquipSlot);
            var eqDef = eqId != 0 ? ItemDb.Get(eqId) : null;
            float eqScore = eqId != 0 ? ItemDb.ComputePowerScore(eqId) : 0f;

            InkGoldUI.DrawText(new Rect(r.x, cy, r.width * 0.65f, 22f * s),
                $"{ItemDb.SlotLabel(selectedEquipSlot)} · 择装", InkGoldUI.ScrollFont, F(15.5f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
            if (eqDef != null)
            {
                Rect unBtn = new Rect(r.xMax - 58f * s, cy, 58f * s, 22f * s);
                InkGoldUI.DrawText(unBtn, "[卸下]", InkGoldUI.SansFont, F(11.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleRight);
                if (GUI.Button(unBtn, GUIContent.none, GUIStyle.none))
                {
                    Inventory.Unequip(selectedEquipSlot);
                    previewCandidateBagIdx = -1;
                }
            }
            cy += 28f * s;

            // 当前已佩装行 + 特殊词条简述
            if (eqDef != null)
            {
                InkGoldUI.DrawText(new Rect(r.x + 8f * s, cy, r.width - 68f * s, 22f * s),
                    eqDef.name, InkGoldUI.ScrollFont, F(14f), ItemDb.RarityColor(eqId), TextAnchor.MiddleLeft);
                InkGoldUI.DrawText(new Rect(r.xMax - 60f * s, cy, 60f * s, 22f * s),
                    "已佩", InkGoldUI.SansFont, F(11.5f), InkGoldUI.Cinnabar, TextAnchor.MiddleRight);
                cy += 22f * s;
                if (!string.IsNullOrEmpty(eqDef.specialEffectName))
                {
                    InkGoldUI.DrawWrappedText(new Rect(r.x + 8f * s, cy, r.width - 8f * s, 32f * s),
                        $"【{eqDef.specialEffectName}】{eqDef.specialEffectDesc}", InkGoldUI.SansFont, F(11f), InkGoldUI.KunlunCyan, TextAnchor.UpperLeft);
                    cy += 34f * s;
                }
                else
                {
                    cy += 6f * s;
                }
            }

            // 行囊中同部位全部候选装备（按战力从高到低排序）
            var candidates = Inventory.GetCandidatesForSlot(selectedEquipSlot);
            float listH = Mathf.Max(60f * s, r.yMax - cy - 42f * s);
            if (candidates.Count == 0)
            {
                InkGoldUI.DrawWrappedText(new Rect(r.x, cy + 4f * s, r.width, 48f * s),
                    $"行囊中暂无其余{ItemDb.SlotLabel(selectedEquipSlot)}。\n击败九重天隐藏小 Boss 可得仙品特殊遗珍。",
                    InkGoldUI.SansFont, F(11.5f), InkGoldUI.InkMuted, TextAnchor.UpperLeft);
            }
            else
            {
                float rowH = 44f * s;
                Rect scrollArea = new Rect(r.x, cy, r.width, listH);
                candidateScroll = GUI.BeginScrollView(scrollArea, candidateScroll, new Rect(0f, 0f, r.width - 14f, candidates.Count * rowH));
                for (int i = 0; i < candidates.Count; i++)
                {
                    int bagIdx = candidates[i];
                    int candId = Inventory.Slots[bagIdx].id;
                    var candDef = ItemDb.Get(candId);
                    if (candDef == null) continue;

                    Rect row = new Rect(0f, i * rowH, r.width - 14f, rowH - 4f * s);
                    bool hov = row.Contains(Event.current.mousePosition);
                    if (hov) previewCandidateBagIdx = bagIdx;
                    bool isPrev = previewCandidateBagIdx == bagIdx;
                    bool isBetter = ItemDb.ComputePowerScore(candId) > eqScore + 0.5f;

                    if (isPrev)
                    {
                        InkGoldUI.Fill(row, new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.10f));
                        InkGoldUI.Fill(new Rect(row.x, row.y + 4f, 2f, row.height - 8f), InkGoldUI.GoldBright);
                    }
                    InkGoldUI.DrawFadeHairline(new Rect(row.x, row.yMax, row.width, 1f), new Color(1f, 1f, 1f, 0.08f));

                    InkGoldUI.DrawText(new Rect(row.x + 8f * s, row.y + 2f * s, row.width - 96f * s, 20f * s),
                        candDef.name, InkGoldUI.ScrollFont, F(13.5f), ItemDb.RarityColor(candId), TextAnchor.MiddleLeft);
                    InkGoldUI.DrawText(new Rect(row.xMax - 92f * s, row.y + 2f * s, 88f * s, 20f * s),
                        isBetter ? $"较优·{ItemDb.SubGradeName(candId)}" : ItemDb.FullQualityLabel(candId), InkGoldUI.SansFont, F(10.5f),
                        isBetter ? InkGoldUI.KunlunCyan : InkGoldUI.InkMuted, TextAnchor.MiddleRight);

                    string subSpec = !string.IsNullOrEmpty(candDef.specialEffectName)
                        ? $"特效 · {candDef.specialEffectName}"
                        : candDef.desc;
                    InkGoldUI.DrawText(new Rect(row.x + 8f * s, row.y + 22f * s, row.width - 12f * s, 16f * s),
                        subSpec, InkGoldUI.SansFont, F(10.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

                    if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        Inventory.ToggleEquipAt(bagIdx);
                        previewCandidateBagIdx = -1;
                        break;
                    }
                }
                GUI.EndScrollView();
            }

            // 底部极简一键最优按钮
            Rect bestBtn = new Rect(r.x, r.yMax - 32f * s, r.width, 30f * s);
            if (InkGoldUI.DrawPrepButton(bestBtn, "[F] 一键最优配装", F(13f), true))
            {
                Inventory.EquipBestAll();
                previewCandidateBagIdx = -1;
            }
        }

        static void DrawEditorialStatRow(Rect r, string label, string curText, float delta, string nextText, float s, System.Func<float, int> F)
        {
            InkGoldUI.DrawText(new Rect(r.x, r.y, r.width * 0.45f, r.height), label,
                InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

            if (Mathf.Abs(delta) > 0.0005f)
            {
                Color diffCol = delta > 0f ? InkGoldUI.KunlunCyan : InkGoldUI.Cinnabar;
                InkGoldUI.DrawText(new Rect(r.x + r.width * 0.35f, r.y, r.width * 0.65f, r.height),
                    $"{curText}  →  {nextText}", InkGoldUI.SansFont, F(13f), diffCol, TextAnchor.MiddleRight, FontStyle.Bold);
            }
            else
            {
                InkGoldUI.DrawText(new Rect(r.x + r.width * 0.45f, r.y, r.width * 0.55f, r.height),
                    curText, InkGoldUI.SansFont, F(13.5f), InkGoldUI.Ivory, TextAnchor.MiddleRight);
            }
            InkGoldUI.DrawFadeHairline(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(1f, 1f, 1f, 0.07f));
        }

        // =====================================================================
        // 二、随身行囊页（宋版乌丝栏 6×4 24 格 + 右侧「一笔水墨禅圆」鉴赏台）
        // =====================================================================

        void DrawBagPage(Rect area, float s, System.Func<float, int> F)
        {
            // 顶部 5 档无框分类筛选：全部 · 披挂 · 丹药 · 天书 · 灵材
            float fx = area.x;
            for (int c = 0; c < BagCategories.Length; c++)
            {
                bool active = bagCategory == c;
                Rect tr = new Rect(fx, area.y, 58f * s, 28f * s);
                bool hov = tr.Contains(Event.current.mousePosition);
                InkGoldUI.DrawText(tr, BagCategories[c], InkGoldUI.ScrollFont, F(14.5f),
                    active ? InkGoldUI.GoldBright : (hov ? InkGoldUI.JadeWhite : InkGoldUI.PrepMuted), TextAnchor.MiddleCenter);
                if (active)
                    InkGoldUI.DrawFadeHairline(new Rect(tr.x + 6f, tr.yMax - 2f, tr.width - 12f, 1.5f), InkGoldUI.GoldBright);
                if (GUI.Button(tr, GUIContent.none, GUIStyle.none))
                    bagCategory = c;
                fx += 66f * s;
            }

            // 左侧 54%：宋版乌丝栏 6×4（24 格）极细界格
            float gridTop = area.y + 42f * s;
            float gridW = area.width * 0.55f;
            float gridH = area.height - 52f * s;
            const int cols = 6, rows = 4;
            float gap = 8f * s;
            float cellSz = Mathf.Min((gridW - gap * (cols - 1)) / cols, (gridH - gap * (rows - 1)) / rows);

            var filteredIndices = CollectFilteredBagIndices();
            for (int cell = 0; cell < cols * rows; cell++)
            {
                int row = cell / cols;
                int col = cell % cols;
                Rect cr = new Rect(area.x + col * (cellSz + gap), gridTop + row * (cellSz + gap), cellSz, cellSz);

                int bagIdx = cell < filteredIndices.Count ? filteredIndices[cell] : -1;
                int itemId = bagIdx >= 0 ? Inventory.Slots[bagIdx].id : 0;
                int count = bagIdx >= 0 ? Inventory.Slots[bagIdx].count : 0;
                var def = itemId != 0 ? ItemDb.Get(itemId) : null;

                bool sel = bagIdx >= 0 && selectedBagIdx == bagIdx;
                bool hov = cr.Contains(Event.current.mousePosition);
                Color rarityCol = itemId != 0 ? ItemDb.RarityColor(itemId) : InkGoldUI.KunlunCyanBorder;

                InkGoldUI.DrawUisilanSlot(cr, sel, hov, def != null, rarityCol);

                if (def != null)
                {
                    float pad = cellSz * 0.16f;
                    InkGoldUI.DrawTex(new Rect(cr.x + pad, cr.y + pad, cellSz - pad * 2f, cellSz - pad * 2f),
                        InkGoldUI.ItemIconTex(itemId, def.type), 0.96f);

                    if (!string.IsNullOrEmpty(def.specialEffectId))
                        InkGoldUI.DrawCinnabarSeal(new Rect(cr.x + 3f, cr.y + 3f, 16f * s, 16f * s), "珍", 0.90f);

                    if (ItemDb.IsEquipment(def.type))
                        DrawSubGradePips(cr, itemId, rarityCol, s);

                    if (count > 1)
                    {
                        InkGoldUI.DrawText(new Rect(cr.x, cr.yMax - 20f * s, cr.width - 5f * s, 18f * s),
                            $"×{count}", InkGoldUI.SansFont, F(11.5f), InkGoldUI.Ivory, TextAnchor.MiddleRight, FontStyle.Bold, true);
                    }

                    var ev = Event.current;
                    if (ev.type == EventType.MouseDown && ev.button == 0 && cr.Contains(ev.mousePosition))
                    {
                        selectedBagIdx = bagIdx;
                        if (ev.clickCount >= 2)
                        {
                            if (def.type == ItemType.Consumable) Inventory.UseAt(bagIdx);
                            else if (ItemDb.IsEquipment(def.type)) Inventory.ToggleEquipAt(bagIdx);
                            selectedBagIdx = FindFirstOccupiedBagIndex();
                        }
                        ev.Use();
                    }
                }
            }

            // 中间一根发丝级乌丝栏竖线
            float splitX = area.x + cols * (cellSz + gap) + 18f * s;
            InkGoldUI.DrawFadeHairline(new Rect(splitX, area.y + 10f * s, 1f, area.height - 20f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));

            // 右侧：一笔水墨禅圆宝物鉴赏手记（无框排版）
            Rect detailR = new Rect(splitX + 28f * s, area.y + 8f * s, area.xMax - splitX - 28f * s, area.height - 16f * s);
            DrawBagEnsoStudy(detailR, s, F);
        }

        void DrawBagEnsoStudy(Rect r, float s, System.Func<float, int> F)
        {
            if (selectedBagIdx < 0 || selectedBagIdx >= Inventory.SlotCount || Inventory.Slots[selectedBagIdx].id == 0)
            {
                InkGoldUI.DrawText(new Rect(r.x, r.y + r.height * 0.45f, r.width, 30f * s),
                    "择取行囊器物，以观其源流与效用", InkGoldUI.ScrollFont, F(15f), InkGoldUI.PrepMuted, TextAnchor.MiddleCenter);
                return;
            }

            int itemId = Inventory.Slots[selectedBagIdx].id;
            var def = ItemDb.Get(itemId);
            if (def == null) return;

            // 上半：器物居中浮于背景「一笔水墨禅圆」之中
            float showcaseH = r.height * 0.44f;
            float iconSz = Mathf.Min(showcaseH * 0.64f, 152f * s);
            Rect heroIcon = new Rect(r.center.x - iconSz * 0.5f, r.y + (showcaseH - iconSz) * 0.52f, iconSz, iconSz);
            InkGoldUI.DrawTex(heroIcon, InkGoldUI.ItemIconTex(itemId, def.type), 1f);

            // 下半：无框古籍手记排版（完整显示「大品阶 · 小品级」如「仙品 · 上品」）
            float cy = r.y + showcaseH + 6f * s;
            string fullQuality = ItemDb.FullQualityLabel(itemId);
            InkGoldUI.DrawCinnabarSeal(new Rect(r.x, cy + 5f * s, 22f * s, 26f * s), ItemDb.QualitySealGlyph(itemId), 0.92f);
            InkGoldUI.DrawText(new Rect(r.x + 30f * s, cy, r.width - 30f * s, 36f * s),
                def.name, InkGoldUI.BrushFont, F(28f), ItemDb.RarityColor(itemId), TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 36f * s;

            string meta = ItemDb.SlotLabel(def.type) + "  ·  " + fullQuality;
            if (!string.IsNullOrEmpty(def.dropSource)) meta += "  ·  " + def.dropSource;
            InkGoldUI.DrawText(new Rect(r.x, cy, r.width, 20f * s), meta,
                InkGoldUI.SansFont, F(11.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            cy += 24f * s;

            InkGoldUI.DrawFadeHairline(new Rect(r.x, cy, r.width, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));
            cy += 10f * s;

            // 数值行
            if (def.atkPct > 0.001f) { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "攻击加成", $"+{def.atkPct:P0}", 0f, "", s, F); cy += 25f * s; }
            if (def.hpFlat > 0.1f)   { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "气血上限", $"+{def.hpFlat:0}", 0f, "", s, F); cy += 25f * s; }
            if (def.mpFlat > 0.1f)   { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "法力上限", $"+{def.mpFlat:0}", 0f, "", s, F); cy += 25f * s; }
            if (def.critBonus > 0.001f) { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "暴击率", $"+{def.critBonus:P1}", 0f, "", s, F); cy += 25f * s; }
            if (def.heal > 0)        { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "回复气血", $"+{def.heal}", 0f, "", s, F); cy += 25f * s; }
            if (def.mana > 0)        { DrawEditorialStatRow(new Rect(r.x, cy, r.width, 24f * s), "回复法力", $"+{def.mana}", 0f, "", s, F); cy += 25f * s; }

            // 特殊遗珍词条 + 所属套装
            if (!string.IsNullOrEmpty(def.specialEffectName))
            {
                cy += 4f * s;
                InkGoldUI.DrawWrappedText(new Rect(r.x, cy, r.width, 38f * s),
                    $"【特殊效果 · {def.specialEffectName}】{def.specialEffectDesc}",
                    InkGoldUI.SansFont, F(12f), InkGoldUI.KunlunCyan, TextAnchor.UpperLeft);
                cy += 40f * s;
            }
            var setDef = ItemDb.GetSet(def.setId);
            if (setDef != null)
            {
                int cnt = Inventory.GetSetEquippedCount(setDef.id);
                InkGoldUI.DrawText(new Rect(r.x, cy, r.width, 20f * s),
                    $"所属套装：{setDef.name}（已佩 {cnt}/4）",
                    InkGoldUI.ScrollFont, F(12.5f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft);
                cy += 22f * s;
            }

            cy += 4f * s;
            InkGoldUI.DrawWrappedText(new Rect(r.x, cy, r.width, 52f * s),
                def.desc, InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.Ivory, TextAnchor.UpperLeft);

            // 底部极简操作按钮（含九重天灵材「淬炼进阶」升级外观与品阶！）
            float btnY = r.yMax - 34f * s;
            float btnW = 112f * s;
            if (def.type == ItemType.Consumable)
            {
                if (InkGoldUI.DrawPrepButton(new Rect(r.x, btnY, btnW, 32f * s), "服用丹药", F(13.5f), true))
                {
                    Inventory.UseAt(selectedBagIdx);
                    selectedBagIdx = FindFirstOccupiedBagIndex();
                }
            }
            else if (ItemDb.IsEquipment(def.type))
            {
                bool hasPolish = ItemDb.GetPolishRecipe(itemId, out int pMatId, out int pMatNeed, out int pEssNeed);
                bool hasEvolve = def.evolveToId > 0;
                int btnCount = 1 + (hasPolish ? 1 : 0) + (hasEvolve ? 1 : 0);
                float gapBtn = 8f * s;
                float eachW = (r.width - gapBtn * (btnCount - 1)) / btnCount;

                // 上方简洁双行提示：打磨 / 破境所需灵材与重位
                float hintY = btnY - 22f * s;
                if (hasPolish)
                {
                    int pHave = pMatId > 0 ? Inventory.CountOf(pMatId) : 99;
                    bool canP = pHave >= pMatNeed && Progress.Essence >= pEssNeed;
                    string nextSub = ItemDb.SubGrade(itemId) == 0 ? "中品" : "上品";
                    InkGoldUI.DrawText(new Rect(r.x, hintY - (hasEvolve ? 18f * s : 0f), r.width, 18f * s),
                        $"同阶打磨 → {nextSub}（需 {ItemDb.NameOf(pMatId)} {pHave}/{pMatNeed} · {pEssNeed}灵蕴）",
                        InkGoldUI.SansFont, F(10.5f), canP ? InkGoldUI.GoldSoft : InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
                }
                if (hasEvolve)
                {
                    var nextDef = ItemDb.Get(def.evolveToId);
                    bool lockedForCelestial = def.evolveMinTier >= 10;
                    int eHave = def.evolveMatId > 0 ? Inventory.CountOf(def.evolveMatId) : 99;
                    bool sandboxOn = NineHeavenDevSandbox.Instance != null && NineHeavenDevSandbox.Instance.IsActive;
                    bool tierOk = !lockedForCelestial && (def.evolveMinTier <= 1 || sandboxOn || Inventory.GetHighestReachedNineHeavenTier() >= def.evolveMinTier);
                    bool canE = tierOk && eHave >= def.evolveMatCount && Progress.Essence >= def.evolveEssenceCost;
                    string hintLine = lockedForCelestial
                        ? $"终极神珍 → {(nextDef != null ? nextDef.name : "")}（后续【天庭 · 凌霄宝殿】篇章解锁）"
                        : $"破境升阶 → {(nextDef != null ? nextDef.name : "")}（需 第{InkGoldUI.ToChineseNumeral(def.evolveMinTier, false)}重 · {ItemDb.NameOf(def.evolveMatId)} {eHave}/{def.evolveMatCount} · {def.evolveEssenceCost}灵蕴）";
                    InkGoldUI.DrawText(new Rect(r.x, hintY, r.width, 18f * s),
                        hintLine, InkGoldUI.SansFont, F(10.5f), canE ? InkGoldUI.KunlunCyan : InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
                }

                float bx = r.x;
                if (InkGoldUI.DrawPrepButton(new Rect(bx, btnY, eachW, 32f * s), "立即换装", F(12.5f), true))
                {
                    Inventory.ToggleEquipAt(selectedBagIdx);
                    selectedBagIdx = FindFirstOccupiedBagIndex();
                    return;
                }
                bx += eachW + gapBtn;

                if (hasPolish)
                {
                    int pHave = pMatId > 0 ? Inventory.CountOf(pMatId) : 99;
                    bool canP = pHave >= pMatNeed && Progress.Essence >= pEssNeed;
                    string pLabel = ItemDb.SubGrade(itemId) == 0 ? "打磨至中品" : "打磨至上品";
                    if (InkGoldUI.DrawPrepButton(new Rect(bx, btnY, eachW, 32f * s), pLabel, F(12.5f), canP))
                        Inventory.TryPolishBagItem(selectedBagIdx);
                    bx += eachW + gapBtn;
                }

                if (hasEvolve)
                {
                    bool lockedForCelestial = def.evolveMinTier >= 10;
                    int eHave = def.evolveMatId > 0 ? Inventory.CountOf(def.evolveMatId) : 99;
                    bool sandboxOn = NineHeavenDevSandbox.Instance != null && NineHeavenDevSandbox.Instance.IsActive;
                    bool tierOk = !lockedForCelestial && (def.evolveMinTier <= 1 || sandboxOn || Inventory.GetHighestReachedNineHeavenTier() >= def.evolveMinTier);
                    bool canE = tierOk && eHave >= def.evolveMatCount && Progress.Essence >= def.evolveEssenceCost;
                    string eLabel = lockedForCelestial ? "天庭解锁" : (tierOk ? "破境升阶" : $"第{def.evolveMinTier}重解锁");
                    if (InkGoldUI.DrawPrepButton(new Rect(bx, btnY, eachW, 32f * s), eLabel, F(12.5f), canE))
                        Inventory.TryEvolveBagItem(selectedBagIdx);
                }
            }
        }

        /// <summary>在装备槽左下角绘制极克制的 1–3 枚小品级微点（下品 1 点 / 中品 2 点 / 上品 3 点）。</summary>
        static void DrawSubGradePips(Rect slotR, int itemId, Color col, float s)
        {
            int pips = ItemDb.SubGrade(itemId) + 1; // 1=下品, 2=中品, 3=上品
            float sz = 3.5f * s;
            float gap = 3.5f * s;
            float px = slotR.x + 6f * s;
            float py = slotR.yMax - 9f * s;
            for (int i = 0; i < pips; i++)
            {
                InkGoldUI.Fill(new Rect(px + i * (sz + gap), py, sz, sz), new Color(col.r, col.g, col.b, 0.88f));
            }
        }

        List<int> CollectFilteredBagIndices()
        {
            var result = new List<int>(Inventory.SlotCount);
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                int id = Inventory.Slots[i].id;
                if (id == 0) continue;
                var d = ItemDb.Get(id);
                if (d == null) continue;
                if (MatchesBagCategory(d.type, bagCategory))
                    result.Add(i);
            }
            return result;
        }

        static bool MatchesBagCategory(ItemType t, int cat)
        {
            switch (cat)
            {
                case 1: return ItemDb.IsEquipment(t);
                case 2: return t == ItemType.Consumable;
                case 3: return t == ItemType.KeyItem || t == ItemType.Collectible;
                case 4: return t == ItemType.Material;
                default: return true;
            }
        }

        static int CountUsedBagSlots()
        {
            int n = 0;
            for (int i = 0; i < Inventory.SlotCount; i++)
                if (Inventory.Slots[i].id != 0) n++;
            return n;
        }

        void HandleModelDrag(Rect stageR)
        {
            Event ev = Event.current;
            if (ev == null) return;
            if (ev.type == EventType.MouseDown && ev.button == 0 && stageR.Contains(ev.mousePosition))
            {
                draggingModel = true;
                lastDragX = ev.mousePosition.x;
                ev.Use();
            }
            else if (ev.type == EventType.MouseDrag && draggingModel)
            {
                float dx = ev.mousePosition.x - lastDragX;
                lastDragX = ev.mousePosition.x;
                previewYaw -= dx * 0.65f;
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp && draggingModel)
            {
                draggingModel = false;
                ev.Use();
            }
        }
    }
}
