using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Flight
{
    /// <summary>
    /// 筋斗云 V3.1 极简东方 3A 云力 HUD（100% 统一 UGUI + GPU Radial360 零 CPU 像素重绘）：
    /// - 右侧偏下 60×60 极细银白圆环（Image.FillMethod.Radial360，彻底告别每帧 256×256 SetPixels32）；
    /// - 罡风警告采用顶部朱砂小印「风」+ 1px 朱砂细线 + 净白提示，零黑框；
    /// - 底部腾云键位条采用 1px 上银线 + 纯白状态标签 + 石炭灰操控说明，落地回满后平滑淡出。
    /// </summary>
    public sealed class CloudFlightHUD : MonoBehaviour
    {
        CloudSomersaultController controller;
        float nextResolveAt;
        float visibleAlpha;

        static Texture2D ringTex;
        static Sprite ringSprite;

        Canvas flightCanvas;
        CanvasGroup flightGroup;
        Image ringFillImage;
        Text ringGlyphText;
        CanvasGroup warnGroup;
        CanvasGroup stripGroup;
        Text stateTagText;
        CloudFlightState lastState = (CloudFlightState)(-1);
        bool lastPadActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            ringTex = null;
            ringSprite = null;
        }

        void Awake()
        {
            EnsureUguiBuilt();
        }

        void OnDestroy()
        {
            if (flightCanvas != null) Destroy(flightCanvas.gameObject);
        }

        static Sprite GetThinRingSprite()
        {
            if (ringSprite != null) return ringSprite;
            const int sz = 128;
            ringTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            const float innerR = 0.78f;
            const float outerR = 0.90f;
            const float aa = 0.025f;

            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float r = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float a = SmoothEdge(innerR - aa, innerR + aa, r) * (1f - SmoothEdge(outerR - aa, outerR + aa, r));
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
            ringTex.SetPixels(px);
            ringTex.Apply(false, true);
            ringSprite = Sprite.Create(ringTex, new Rect(0f, 0f, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            return ringSprite;
        }

        void EnsureUguiBuilt()
        {
            if (flightCanvas != null) return;
            var spr = GetThinRingSprite();

            flightCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_CloudFlightCanvas",
                Ui3ACanvasFactory.SortHudBase + 10, false, out flightGroup);
            flightGroup.alpha = 0f;

            // 1. 右侧外围 60×60 极细云力圆环（不遮挡猴哥）
            var ringRoot = Ui3ACanvasFactory.CreateRect(flightCanvas.transform, "CloudRingRoot",
                new Vector2(0.59f, 0.43f), new Vector2(0.59f, 0.43f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(60f, 60f));

            var trackImg = Ui3ACanvasFactory.CreateImage(ringRoot, "RingTrack",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.08f, 0.09f, 0.10f, 0.55f), spr);
            trackImg.raycastTarget = false;

            ringFillImage = Ui3ACanvasFactory.CreateImage(ringRoot, "RingFill",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Ui3ACanvasFactory.PureWhite, spr);
            ringFillImage.type = Image.Type.Filled;
            ringFillImage.fillMethod = Image.FillMethod.Radial360;
            ringFillImage.fillOrigin = (int)Image.Origin360.Top;
            ringFillImage.fillClockwise = true;
            ringFillImage.fillAmount = 1f;

            ringGlyphText = Ui3ACanvasFactory.CreateText(ringRoot, "CloudGlyph",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "云",
                Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleCenter, addShadow: true);

            // 2. 高空罡风警告（顶部居中极简朱砂印 + 净白字）
            var warnRt = Ui3ACanvasFactory.CreateRect(flightCanvas.transform, "WindWarn",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -192f), new Vector2(310f, 36f));
            warnGroup = warnRt.gameObject.AddComponent<CanvasGroup>();
            warnGroup.alpha = 0f;

            Ui3ACanvasFactory.CreateV3TinySeal(warnRt, "WindSeal",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), 22f, "风", out _);
            Ui3ACanvasFactory.CreateText(warnRt, "WarnText",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(14f, 0f), new Vector2(-40f, 0f), "高空罡风凛冽 · 请降低高度",
                Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleCenter, addShadow: true);
            Ui3ACanvasFactory.CreateHairline(warnRt, "WarnLine",
                new Vector2(0.06f, 0f), new Vector2(0.94f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1.5f), Ui3ACanvasFactory.CinnabarAccent);

            // 3. 底部腾云操控极简提示栏（零黑块）
            var stripRt = Ui3ACanvasFactory.CreateRect(flightCanvas.transform, "FlightControlsStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(780f, 34f));
            stripGroup = stripRt.gameObject.AddComponent<CanvasGroup>();
            stripGroup.alpha = 0f;

            Ui3ACanvasFactory.CreateHairline(stripRt, "StripTopLine",
                new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            stateTagText = Ui3ACanvasFactory.CreateText(stripRt, "ControlsText",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -2f), Vector2.zero, "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite,
                TextAnchor.MiddleCenter, addShadow: true);
        }

        void Update()
        {
            if (controller == null)
            {
                controller = CloudSomersaultController.Instance;
                if (controller == null && Time.unscaledTime >= nextResolveAt)
                {
                    nextResolveAt = Time.unscaledTime + 0.6f;
                    controller = FindObjectOfType<CloudSomersaultController>();
                }
            }

            bool shouldShow = controller != null && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen
                              && (controller.IsFlying || controller.CloudPower01 < 0.995f);

            float target = shouldShow ? 1f : 0f;
            visibleAlpha = Mathf.MoveTowards(visibleAlpha, target, Time.unscaledDeltaTime * (shouldShow ? 5.5f : 2.2f));

            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (flightGroup != null) flightGroup.alpha = 0f;
                return;
            }

            EnsureUguiBuilt();
            flightGroup.alpha = visibleAlpha;
            if (visibleAlpha <= 0.01f || controller == null) return;

            float frac = Mathf.Clamp01(controller.CloudPower01);
            bool warn = controller.IsInWindWarning;
            ringFillImage.fillAmount = frac;
            Color ringCol = warn
                ? Ui3ACanvasFactory.CinnabarAccent
                : (frac < 0.25f ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.PureWhite);
            ringFillImage.color = ringCol;
            ringGlyphText.color = warn ? Ui3ACanvasFactory.CinnabarAccent : Ui3ACanvasFactory.PureWhite;

            warnGroup.alpha = warn ? 1f : 0f;
            stripGroup.alpha = controller.IsFlying ? 1f : 0f;

            bool padNow = InputPromptAdapter.IsGamepadActive;
            if (controller.IsFlying && (controller.State != lastState || padNow != lastPadActive))
            {
                lastState = controller.State;
                lastPadActive = padNow;
                string stateTag = lastState == CloudFlightState.CloudBoost ? "疾 驰"
                                : (lastState == CloudFlightState.CloudDive ? "俯 冲"
                                : (lastState == CloudFlightState.CloudSlamLanding ? "落云震地" : "腾云巡航"));
                if (lastState == CloudFlightState.CloudSlamLanding)
                {
                    stateTagText.text = padNow ? "落云震地    |    L3 接云取消 · 15 云力" : "落云震地    |    C 接云取消 · 15 云力";
                    return;
                }
                stateTagText.text = padNow
                    ? $"<color=#F5F3EE>{stateTag}</color>    |    前推随镜头爬山   ·   B 疾驰   ·   A/LT 升降   ·   X 落云震地   ·   L3 收云"
                    : $"<color=#F5F3EE>{stateTag}</color>    |    前推随镜头爬山   ·   Shift 疾驰   ·   Space/Ctrl 升降   ·   左键 落云震地   ·   C 收云";
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (visibleAlpha <= 0.02f || controller == null) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;
            GUI.depth = 8;
            float s = InkGoldUI.FitScale;
            Rect r = new Rect(Screen.width * 0.59f - 29f * s, Screen.height * 0.57f - 29f * s, 58f * s, 58f * s);
            InkGoldUI.DrawText(r, $"云 {Mathf.RoundToInt(controller.CloudPower01 * 100f)}%",
                InkGoldUI.ScrollFont, Mathf.RoundToInt(14f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
