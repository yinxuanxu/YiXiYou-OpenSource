using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Zaomeng.UI3A
{
    /// <summary>
    /// 《忆西游》商业级 3A 水墨鎏金 UGUI 统一构建工厂：
    /// - 100% 脱离 OnGUI 直角色块，统一生成 ScreenSpaceOverlay + CanvasScaler (1920x1080) 响应式画布；
    /// - 统一加载与缓存 Resources/UI3A/Textures/ 6 张高精宣纸/墨晕/飞白/金箔/朱印纹理、
    ///   4 支原生 URP 14 UI HLSL Shader（含金缮破墨四境影画 UI3A_KintsugiMindscape）、
    ///   13 枚 V3.1 单色银金神通/法宝/奇术徽章与亮景防眩极柔径向暗晕；
    /// - 保留 UseLegacyOnGuiFallback 应急回退开关（默认 false，全走新 3A UGUI），所有组件对外公共 API 100% 零破坏。
    /// </summary>
    public static class Ui3ACanvasFactory
    {
        /// <summary>应急回退旧 OnGUI 开关（默认关闭，全走新 3A 水墨鎏金 UGUI）。</summary>
        public static bool UseLegacyOnGuiFallback { get; set; }

        public const int SortHudBase = 100;
        public const int SortBossBar = 140;
        public const int SortZoneBanner = 180;
        public const int SortDialogue = 220;
        public const int SortMilestone = 260;
        public const int SortMainMenu = 320;
        public const int SortSceneLoading = 420;

        public static readonly Color PaperDarkTint = new Color(0.026f, 0.036f, 0.042f, 0.86f);
        public static readonly Color GoldBright = new Color(0.95f, 0.82f, 0.46f, 1f);
        public static readonly Color GoldSoft = new Color(0.78f, 0.66f, 0.40f, 0.88f);
        public static readonly Color CinnabarSeal = new Color(0.80f, 0.21f, 0.15f, 0.96f);
        public static readonly Color IvoryText = new Color(0.94f, 0.91f, 0.85f, 1f);
        public static readonly Color KunlunCyan = new Color(0.52f, 0.78f, 0.75f, 1f);
        public static readonly Color DelayedDamageRed = new Color(0.90f, 0.62f, 0.42f, 0.85f);

        // V3.1 东方极简高定色板（92% 黑/白/石炭灰 + <=3% 朱砂微点缀）
        public static readonly Color PureWhite = new Color(0.961f, 0.953f, 0.933f, 1f);
        public static readonly Color SoftWhite = new Color(0.831f, 0.824f, 0.800f, 0.94f);
        public static readonly Color StoneGrey = new Color(0.596f, 0.604f, 0.612f, 0.90f);
        public static readonly Color DimGrey = new Color(0.424f, 0.439f, 0.455f, 0.82f);
        public static readonly Color HairlineFaint = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color HairlineSoft = new Color(1f, 1f, 1f, 0.26f);
        public static readonly Color HairlineBright = new Color(0.961f, 0.953f, 0.933f, 0.84f);
        public static readonly Color CinnabarAccent = new Color(0.776f, 0.220f, 0.173f, 0.96f);
        public static readonly Color WarmGoldAccent = new Color(0.847f, 0.753f, 0.549f, 0.92f);
        public static readonly Color ObsidianSlot = new Color(0.055f, 0.063f, 0.075f, 0.84f);
        public static readonly Color SelectedFrost = new Color(1f, 1f, 1f, 0.085f);

        static Font fontSerifBold;
        static Font fontSansMedium;
        static Texture2D texV3SilkBackdrop;
        static Texture2D texV3SettingsPreview;
        static Texture2D texV3IconDash;
        static Texture2D texV3IconBind;
        static Texture2D texV3IconBell;
        static Texture2D texV3IconSweep;

        // V3.1 四大西游法宝单色银金图标 + 五大经典奇术单色银金符印（0-GC 缓存）
        static Texture2D texV3TalGourd;
        static Texture2D texV3TalBell;
        static Texture2D texV3TalUmbrella;
        static Texture2D texV3TalFan;
        static Texture2D texV3ClassicImm;
        static Texture2D texV3ClassicEyes;
        static Texture2D texV3ClassicIron;
        static Texture2D texV3ClassicSafe;
        static Texture2D texV3ClassicCloud;

        // 亮景（T5 暴雪白崖 / T9 亮云海）无框常驻 HUD 边缘 100% 透明极柔径向暗晕
        static Texture2D texReadabilityHalo;

        static readonly int PropInkProgress = Shader.PropertyToID("_InkProgress");
        static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        static readonly int PropEdgeWidth = Shader.PropertyToID("_EdgeWidth");
        static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int PropPaperTex = Shader.PropertyToID("_PaperTex");
        static readonly int PropGoldTex = Shader.PropertyToID("_GoldTex");
        static readonly int PropFlowSpeed = Shader.PropertyToID("_FlowSpeed");
        static readonly int PropFlowIntensity = Shader.PropertyToID("_FlowIntensity");
        static readonly int PropChargeLevel = Shader.PropertyToID("_ChargeLevel");
        static readonly int PropEdgeSoftnessX = Shader.PropertyToID("_EdgeSoftnessX");
        static readonly int PropEdgeSoftnessY = Shader.PropertyToID("_EdgeSoftnessY");
        static readonly int PropBorderColor = Shader.PropertyToID("_BorderColor");
        static readonly int PropBorderWidth = Shader.PropertyToID("_BorderWidth");

        // 金缮破墨四境影画 Shader 属性 ID（0-GC 高频更新）
        static readonly int PropUnlock0 = Shader.PropertyToID("_Unlock0");
        static readonly int PropUnlock1 = Shader.PropertyToID("_Unlock1");
        static readonly int PropUnlock2 = Shader.PropertyToID("_Unlock2");
        static readonly int PropUnlock3 = Shader.PropertyToID("_Unlock3");
        static readonly int PropSelectedQuad = Shader.PropertyToID("_SelectedQuad");
        static readonly int PropFullAwakened = Shader.PropertyToID("_FullAwakened");
        static readonly int PropPulseBoost = Shader.PropertyToID("_PulseBoost");

        static Texture2D texXuanPaper;
        static Texture2D texInkNoise;
        static Texture2D texBrushEdge;
        static Texture2D texGoldFoil;
        static Texture2D texCinnabarSeal;
        static Texture2D texBarTrim;
        static Texture2D texWhiteFallback;

        static Sprite sprWhite;
        static Sprite sprBrushEdge;
        static Sprite sprCinnabarSeal;
        static Sprite sprBarTrim;

        static Shader shInkDissolve;
        static Shader shGoldFoil;
        static Shader shFrostedPaper;
        static Shader shKintsugiMindscape;
        static bool assetsLoaded;

        public struct DualFillBarRefs
        {
            public RectTransform root;
            public Image bgImage;
            public Image ghostFill;
            public Image mainFill;
            public Image trimImage;
            public Material mainMat;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            assetsLoaded = false;
            texXuanPaper = null;
            texInkNoise = null;
            texBrushEdge = null;
            texGoldFoil = null;
            texCinnabarSeal = null;
            texBarTrim = null;
            texWhiteFallback = null;
            sprWhite = null;
            sprBrushEdge = null;
            sprCinnabarSeal = null;
            sprBarTrim = null;
            shInkDissolve = null;
            shGoldFoil = null;
            shFrostedPaper = null;
            shKintsugiMindscape = null;
            fontSerifBold = null;
            fontSansMedium = null;
            texV3SilkBackdrop = null;
            texV3SettingsPreview = null;
            texV3IconDash = null;
            texV3IconBind = null;
            texV3IconBell = null;
            texV3IconSweep = null;
            texV3TalGourd = null;
            texV3TalBell = null;
            texV3TalUmbrella = null;
            texV3TalFan = null;
            texV3ClassicImm = null;
            texV3ClassicEyes = null;
            texV3ClassicIron = null;
            texV3ClassicSafe = null;
            texV3ClassicCloud = null;
            texReadabilityHalo = null;
        }

        public static Font SerifBoldFont
        {
            get
            {
                EnsureAssetsLoaded();
                return fontSerifBold != null ? fontSerifBold : InkGoldUI.ScrollFont;
            }
        }

        public static Font SansMediumFont
        {
            get
            {
                EnsureAssetsLoaded();
                return fontSansMedium != null ? fontSansMedium : InkGoldUI.SansFont;
            }
        }

        public static Texture2D V3SilkBackdrop { get { EnsureAssetsLoaded(); return texV3SilkBackdrop; } }
        public static Texture2D V3SettingsPreview { get { EnsureAssetsLoaded(); return texV3SettingsPreview; } }
        public static Texture2D V3IconDash { get { EnsureAssetsLoaded(); return texV3IconDash; } }
        public static Texture2D V3IconBind { get { EnsureAssetsLoaded(); return texV3IconBind; } }
        public static Texture2D V3IconBell { get { EnsureAssetsLoaded(); return texV3IconBell; } }
        public static Texture2D V3IconSweep { get { EnsureAssetsLoaded(); return texV3IconSweep; } }

        public static Texture2D GetV3TalismanIcon(string talismanId)
        {
            EnsureAssetsLoaded();
            if (string.IsNullOrEmpty(talismanId)) return texV3TalGourd ?? texV3IconBell;
            switch (talismanId)
            {
                case "T_GOURD": return texV3TalGourd ?? texV3IconBell;
                case "T_THUNDER_BELL": return texV3TalBell ?? texV3IconBell;
                case "T_PEARL_UMBRELLA": return texV3TalUmbrella ?? texV3IconBind;
                case "T_BANANA_FAN": return texV3TalFan ?? texV3IconSweep;
                default: return texV3TalGourd ?? texV3IconBell;
            }
        }

        public static Texture2D GetV3ClassicIcon(int classicIndex)
        {
            EnsureAssetsLoaded();
            switch (classicIndex)
            {
                case 0: return texV3ClassicImm ?? texV3IconBind;
                case 1: return texV3ClassicEyes ?? texV3IconBind;
                case 2: return texV3ClassicIron ?? texV3IconBell;
                case 3: return texV3ClassicSafe ?? texV3IconBell;
                case 4: return texV3ClassicCloud ?? texV3IconDash;
                default: return texV3IconBind;
            }
        }

        public static void EnsureAssetsLoaded()
        {
            if (assetsLoaded) return;
            assetsLoaded = true;

            texXuanPaper = Resources.Load<Texture2D>("UI3A/Textures/UI3A_XuanPaper_Fiber");
            texInkNoise = Resources.Load<Texture2D>("UI3A/Textures/UI3A_InkWash_Noise");
            texBrushEdge = Resources.Load<Texture2D>("UI3A/Textures/UI3A_BrushEdge_Mask");
            texGoldFoil = Resources.Load<Texture2D>("UI3A/Textures/UI3A_GoldFoil_Grain");
            texCinnabarSeal = Resources.Load<Texture2D>("UI3A/Textures/UI3A_CinnabarSeal_Stamp");
            texBarTrim = Resources.Load<Texture2D>("UI3A/Textures/UI3A_BarFrame_GoldTrim");

            texWhiteFallback = Texture2D.whiteTexture;
            if (texXuanPaper == null) texXuanPaper = texWhiteFallback;
            if (texInkNoise == null) texInkNoise = BuildFallbackNoiseTexture();
            if (texBrushEdge == null) texBrushEdge = BuildFallbackBrushMask();
            if (texGoldFoil == null) texGoldFoil = texWhiteFallback;
            if (texCinnabarSeal == null) texCinnabarSeal = BuildFallbackSealTexture();
            if (texBarTrim == null) texBarTrim = texWhiteFallback;

            sprWhite = CreateSprite(texWhiteFallback);
            sprBrushEdge = CreateSprite(texBrushEdge);
            sprCinnabarSeal = CreateSprite(texCinnabarSeal);
            sprBarTrim = CreateSprite(texBarTrim);

            shInkDissolve = Resources.Load<Shader>("UI3A/Shaders/UI3A_InkWashDissolve")
                         ?? Shader.Find("Zaomeng/UI3A/InkWashDissolve");
            shGoldFoil = Resources.Load<Shader>("UI3A/Shaders/UI3A_GoldFoilFlow")
                      ?? Shader.Find("Zaomeng/UI3A/GoldFoilFlow");
            shFrostedPaper = Resources.Load<Shader>("UI3A/Shaders/UI3A_FrostedPaperPanel")
                          ?? Shader.Find("Zaomeng/UI3A/FrostedPaperPanel");
            shKintsugiMindscape = Resources.Load<Shader>("UI3A/Shaders/UI3A_KintsugiMindscape")
                               ?? Shader.Find("Zaomeng/UI3A/KintsugiMindscape");

            fontSerifBold = Resources.Load<Font>("UI/Fonts/NotoSerifSC-SemiBold");
            fontSansMedium = Resources.Load<Font>("UI/Fonts/NotoSansSC-Medium");
            texV3SilkBackdrop = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_SilkBackdrop");
            texV3SettingsPreview = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_SettingsPreview");
            texV3IconDash = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Icon_Dash");
            texV3IconBind = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Icon_Bind");
            texV3IconBell = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Icon_Bell");
            texV3IconSweep = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Icon_Sweep");

            texV3TalGourd = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Talisman_Gourd");
            texV3TalBell = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Talisman_ThunderBell");
            texV3TalUmbrella = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Talisman_PearlUmbrella");
            texV3TalFan = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Talisman_BananaFan");

            texV3ClassicImm = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Classic_Immobilize");
            texV3ClassicEyes = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Classic_FieryEyes");
            texV3ClassicIron = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Classic_IronBody");
            texV3ClassicSafe = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Classic_SafeCircle");
            texV3ClassicCloud = Resources.Load<Texture2D>("UI3A/V3/UI3A_V3_Classic_Cloud");
        }

        public static bool AreShadersAndTexturesReady()
        {
            EnsureAssetsLoaded();
            return shInkDissolve != null && shGoldFoil != null && shFrostedPaper != null
                && shKintsugiMindscape != null
                && texXuanPaper != null && texInkNoise != null && texBrushEdge != null
                && texGoldFoil != null && texCinnabarSeal != null;
        }

        public static Sprite WhiteSprite { get { EnsureAssetsLoaded(); return sprWhite; } }
        public static Sprite BrushEdgeSprite { get { EnsureAssetsLoaded(); return sprBrushEdge; } }
        public static Sprite CinnabarSealSprite { get { EnsureAssetsLoaded(); return sprCinnabarSeal; } }
        public static Sprite BarTrimSprite { get { EnsureAssetsLoaded(); return sprBarTrim; } }

        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder, bool interactive, out CanvasGroup group)
        {
            EnsureAssetsLoaded();
            if (interactive) EnsureEventSystem();

            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (interactive)
                go.AddComponent<GraphicRaycaster>();

            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = interactive;
            group.interactable = interactive;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var existing = UnityEngine.Object.FindObjectOfType<EventSystem>();
            if (existing != null) return;

            var esGo = new GameObject("UI3A_EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        public static Material CreateInkWashMaterial(Color tint, Color rimColor, float initialProgress = 1f)
        {
            EnsureAssetsLoaded();
            if (shInkDissolve == null) return null;
            var mat = new Material(shInkDissolve) { name = "Mat_UI3A_InkWashDissolve" };
            mat.color = tint;
            mat.SetTexture(PropNoiseTex, texInkNoise);
            mat.SetTexture(PropPaperTex, texXuanPaper);
            mat.SetFloat(PropInkProgress, Mathf.Clamp01(initialProgress));
            mat.SetColor(PropEdgeColor, rimColor);
            mat.SetFloat(PropEdgeWidth, 0.16f);
            return mat;
        }

        public static void SetInkProgress(Material mat, float progress01)
        {
            if (mat != null) mat.SetFloat(PropInkProgress, Mathf.Clamp01(progress01));
        }

        public static Material CreateGoldFoilMaterial(Color baseGold, float flowSpeed = 0.55f, float flowIntensity = 0.85f, float chargeLevel = 0f)
        {
            EnsureAssetsLoaded();
            if (shGoldFoil == null) return null;
            var mat = new Material(shGoldFoil) { name = "Mat_UI3A_GoldFoilFlow" };
            mat.color = baseGold;
            mat.SetTexture(PropGoldTex, texGoldFoil);
            mat.SetFloat(PropFlowSpeed, flowSpeed);
            mat.SetFloat(PropFlowIntensity, flowIntensity);
            mat.SetFloat(PropChargeLevel, Mathf.Clamp01(chargeLevel));
            return mat;
        }

        public static void SetGoldCharge(Material mat, float charge01)
        {
            if (mat != null) mat.SetFloat(PropChargeLevel, Mathf.Clamp01(charge01));
        }

        public static Material CreateFrostedPaperMaterial(Color tint, float softX = 0.16f, float softY = 0.18f, float borderWidth = 0.014f, Color? borderColor = null)
        {
            EnsureAssetsLoaded();
            if (shFrostedPaper == null) return null;
            var mat = new Material(shFrostedPaper) { name = "Mat_UI3A_FrostedPaperPanel" };
            mat.color = tint;
            mat.SetTexture(PropPaperTex, texXuanPaper);
            mat.SetTexture(PropNoiseTex, texInkNoise);
            mat.SetFloat(PropEdgeSoftnessX, softX);
            mat.SetFloat(PropEdgeSoftnessY, softY);
            mat.SetFloat(PropBorderWidth, borderWidth);
            mat.SetColor(PropBorderColor, borderColor ?? new Color(0.84f, 0.70f, 0.40f, 0.42f));
            return mat;
        }

        /// <summary>创建「金缮破墨 · 四境影画」原生 URP 14 UI Shader 材质实例（需在 OnDestroy 中调用 SafeDestroyMaterial）。</summary>
        public static Material CreateKintsugiMindscapeMaterial()
        {
            EnsureAssetsLoaded();
            if (shKintsugiMindscape == null) return null;
            var mat = new Material(shKintsugiMindscape) { name = "Mat_UI3A_KintsugiMindscape" };
            mat.SetFloat(PropUnlock0, 0f);
            mat.SetFloat(PropUnlock1, 0f);
            mat.SetFloat(PropUnlock2, 0f);
            mat.SetFloat(PropUnlock3, 0f);
            mat.SetFloat(PropSelectedQuad, 0f);
            mat.SetFloat(PropFullAwakened, 0f);
            mat.SetFloat(PropPulseBoost, 0f);
            return mat;
        }

        /// <summary>0-GC 实时刷新四境破墨进度、选中象限与熔金涌动强度。</summary>
        public static void UpdateKintsugiMindscape(Material mat, float u0, float u1, float u2, float u3,
            int selectedQuad, float fullAwakened, float pulseBoost)
        {
            if (mat == null) return;
            mat.SetFloat(PropUnlock0, Mathf.Clamp01(u0));
            mat.SetFloat(PropUnlock1, Mathf.Clamp01(u1));
            mat.SetFloat(PropUnlock2, Mathf.Clamp01(u2));
            mat.SetFloat(PropUnlock3, Mathf.Clamp01(u3));
            mat.SetFloat(PropSelectedQuad, Mathf.Clamp(selectedQuad, 0, 3));
            mat.SetFloat(PropFullAwakened, Mathf.Clamp01(fullAwakened));
            mat.SetFloat(PropPulseBoost, Mathf.Clamp01(pulseBoost));
        }

        /// <summary>
        /// 在无框纯白常驻 HUD 后方垫一层边缘 100% 透明的极柔径向暗晕（alpha 0.38 → 0），
        /// 保证在大太阳第一重亮石板、T5 暴雪白崖与 T9 亮云海背景下依然锐利清晰、毫无黑框感。
        /// </summary>
        public static RawImage CreateSoftDarkReadabilityHalo(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, float maxAlpha = 0.38f)
        {
            EnsureReadabilityHaloTex();
            var raw = CreateRawImage(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta,
                texReadabilityHalo, new Color(0.015f, 0.022f, 0.030f, Mathf.Clamp01(maxAlpha)), null, raycast: false);
            raw.transform.SetAsFirstSibling();
            return raw;
        }

        static void EnsureReadabilityHaloTex()
        {
            if (texReadabilityHalo != null) return;
            const int N = 128;
            texReadabilityHalo = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                float dy = (y - half) / half;
                int row = y * N;
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // 中心柔和托底，边缘 100% 透明平滑归零（平滑五次曲线，彻底杜绝可见轮廓）
                    float u = Mathf.Clamp01(1f - r);
                    float a = u * u * u * (u * (u * 6f - 15f) + 10f);
                    px[row + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            texReadabilityHalo.SetPixels32(px);
            texReadabilityHalo.Apply(false, true);
        }

        public static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        public static Image CreateImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color color, Sprite sprite = null, Material mat = null, bool raycast = false)
        {
            EnsureAssetsLoaded();
            var rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : sprWhite;
            img.color = color;
            img.material = mat;
            img.raycastTarget = raycast;
            return img;
        }

        public static RawImage CreateRawImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Texture texture, Color color, Material mat = null, bool raycast = false)
        {
            var rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.color = color;
            raw.material = mat;
            raw.raycastTarget = raycast;
            return raw;
        }

        public static Text CreateText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, string content, Font font, int fontSize, Color color, TextAnchor alignment, bool addShadow = true, bool wrap = false, bool raycast = false)
        {
            var rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.text = content ?? string.Empty;
            txt.font = font != null ? font : InkGoldUI.SansFont;
            txt.fontSize = Mathf.Max(10, fontSize);
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.supportRichText = true;
            txt.raycastTarget = raycast;

            if (addShadow)
            {
                var shadow = rt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
                shadow.effectDistance = new Vector2(1.4f, -1.6f);
            }
            return txt;
        }

        public static RectTransform CreateCinnabarSeal(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, float size, string glyph, out Image stampImg, out Text glyphTxt)
        {
            EnsureAssetsLoaded();
            var rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, new Vector2(size, size));
            stampImg = rt.gameObject.AddComponent<Image>();
            stampImg.sprite = sprCinnabarSeal;
            stampImg.color = Color.white;
            stampImg.raycastTarget = false;

            glyphTxt = CreateText(rt, "Glyph", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                glyph, InkGoldUI.BrushFont, Mathf.RoundToInt(size * 0.56f), IvoryText, TextAnchor.MiddleCenter, addShadow: false);
            return rt;
        }

        public static DualFillBarRefs CreateDualFillBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color fillColor, Color ghostColor, bool useGoldFoilOnMain)
        {
            EnsureAssetsLoaded();
            var root = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);

            var bg = CreateImage(root, "Back", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.05f, 0.06f, 0.07f, 0.88f), sprWhite, null, false);

            var ghost = CreateImage(root, "GhostFill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(-2f, -2f),
                ghostColor, sprWhite, null, false);
            ghost.type = Image.Type.Filled;
            ghost.fillMethod = Image.FillMethod.Horizontal;
            ghost.fillOrigin = (int)Image.OriginHorizontal.Left;
            ghost.fillAmount = 1f;

            Material mainMat = useGoldFoilOnMain ? CreateGoldFoilMaterial(fillColor, 0.45f, 0.55f, 0.2f) : null;
            var main = CreateImage(root, "MainFill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(-2f, -2f),
                useGoldFoilOnMain ? Color.white : fillColor, sprWhite, mainMat, false);
            main.type = Image.Type.Filled;
            main.fillMethod = Image.FillMethod.Horizontal;
            main.fillOrigin = (int)Image.OriginHorizontal.Left;
            main.fillAmount = 1f;

            var trim = CreateImage(root, "GoldTrim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f),
                new Color(0.92f, 0.78f, 0.44f, 0.86f), sprBarTrim, null, false);

            return new DualFillBarRefs
            {
                root = root,
                bgImage = bg,
                ghostFill = ghost,
                mainFill = main,
                trimImage = trim,
                mainMat = mainMat
            };
        }

        public static RectTransform CreateV3TinySeal(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, float size, string glyph, out Text glyphTxt)
        {
            EnsureAssetsLoaded();
            var rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, new Vector2(size, size));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = sprWhite;
            bg.color = CinnabarAccent;
            bg.raycastTarget = false;

            CreateBorderFrame(rt, new Color(0.96f, 0.92f, 0.88f, 0.42f), 1f, 2f);
            glyphTxt = CreateText(rt, "Glyph", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero,
                glyph, SerifBoldFont, Mathf.RoundToInt(size * 0.60f), PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            return rt;
        }

        public static void CreateBorderFrame(Transform parent, Color color, float thickness = 1f, float inset = 0f)
        {
            CreateImage(parent, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -inset), new Vector2(-inset * 2f, thickness), color, sprWhite, null, false);
            CreateImage(parent, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, inset), new Vector2(-inset * 2f, thickness), color, sprWhite, null, false);
            CreateImage(parent, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(inset, 0f), new Vector2(thickness, -inset * 2f), color, sprWhite, null, false);
            CreateImage(parent, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-inset, 0f), new Vector2(thickness, -inset * 2f), color, sprWhite, null, false);
        }

        public static Image CreateHairline(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color? color = null)
        {
            return CreateImage(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, color ?? HairlineFaint, sprWhite, null, false);
        }

        public static void SafeDestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                UnityEngine.Object.Destroy(mat);
                mat = null;
            }
        }

        static Sprite CreateSprite(Texture2D tex)
        {
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D BuildFallbackNoiseTexture()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f;
                    float v = y / 63f;
                    float n = Mathf.PerlinNoise(u * 5.2f + 1.3f, v * 5.2f + 2.7f);
                    float n2 = Mathf.PerlinNoise(u * 11.4f + 4.1f, v * 11.4f + 0.9f);
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 1.4f;
                    tex.SetPixel(x, y, new Color(n, 1f - Mathf.Abs(n2 * 2f - 1f), n2, Mathf.Clamp01(1f - d)));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildFallbackBrushMask()
        {
            var tex = new Texture2D(128, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float dy = Mathf.Abs(y / 31f - 0.5f) * 2f;
                for (int x = 0; x < 128; x++)
                {
                    float dx = Mathf.Abs(x / 127f - 0.5f) * 2f;
                    float a = Mathf.Clamp01((1f - dx) * 2.2f) * Mathf.Clamp01((1f - dy) * 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildFallbackSealTexture()
        {
            var tex = new Texture2D(48, 48, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 48; y++)
            {
                float ny = Mathf.Abs(y / 47f * 2f - 1f);
                for (int x = 0; x < 48; x++)
                {
                    float nx = Mathf.Abs(x / 47f * 2f - 1f);
                    float d = Mathf.Max(nx, ny);
                    bool groove = d > 0.78f && d < 0.84f;
                    float a = d <= 0.95f ? (groove ? 0.25f : 0.96f) : 0f;
                    tex.SetPixel(x, y, new Color(0.78f, 0.20f, 0.14f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
