using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Cutscene;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》3A 电影级大事件书法横幅与斩杀慢镜导演（UGUI + UI3A_InkWashDissolve + UI3A_GoldFoilFlow 版）：
    /// - 击败 Boss / 秘境异兽瞬间：0.52s 电影级 0.28x 斩杀慢镜 + 浑厚古钟长鸣 + 全屏水墨毛边晕染烫金大字；
    /// - 首次点燃星官云台：温润古金横幅「星 官 云 台 已 燃」+ 朱砂方印；
    /// - 保留 UseLegacyOnGuiFallback 开关与全部既有公共接口。
    /// </summary>
    public sealed class CinematicMilestoneBannerHUD : MonoBehaviour
    {
        public static CinematicMilestoneBannerHUD Instance { get; private set; }
        public static bool IsShowing => Instance != null && Instance.remaining > 0.01f;

        string activeTitle = "";
        string activeSubtitle = "";
        string activeSeal = "破";
        Color activeAccent = new Color(0.95f, 0.78f, 0.34f, 1f);
        float remaining;
        float totalDuration = 3.2f;

        float slowMoRemaining;
        const float SlowMoTotal = 0.52f;
        bool ownsTimeScale;

        // 3A UGUI 节点缓存
        Canvas mileCanvas;
        CanvasGroup mileGroup;
        RectTransform bandRoot;
        Material inkRibbonMat;
        Material goldTrimMat;
        Text sealGlyphText;
        Text titleText;
        Text subText;

        public bool HasUguiBuilt => mileCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static CinematicMilestoneBannerHUD EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CinematicMilestoneBannerHUD>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CinematicMilestoneBannerHUD>();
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
            if (!Application.isBatchMode) EnsureUgui();
        }

        void OnEnable()
        {
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;
        }

        void OnDisable()
        {
            CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            ReleaseSlowMoIfOwned();
        }

        void OnDestroy()
        {
            ReleaseSlowMoIfOwned();
            Ui3ACanvasFactory.SafeDestroyMaterial(ref inkRibbonMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref goldTrimMat);
            if (Instance == this) Instance = null;
        }

        void EnsureUgui()
        {
            if (mileCanvas != null) return;
            mileCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_MilestoneBannerCanvas",
                Ui3ACanvasFactory.SortMilestone, interactive: false, out mileGroup);
            mileGroup.alpha = 0f;

            bandRoot = Ui3ACanvasFactory.CreateRect(mileCanvas.transform, "MilestoneBand",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 110f), new Vector2(1460f, 178f));

            inkRibbonMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.012f, 0.016f, 0.022f, 0.88f),
                new Color(0.95f, 0.78f, 0.34f, 0.85f), 0f);
            Ui3ACanvasFactory.CreateImage(bandRoot, "InkWashBand",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.BrushEdgeSprite, inkRibbonMat);

            goldTrimMat = Ui3ACanvasFactory.CreateGoldFoilMaterial(
                Ui3ACanvasFactory.GoldBright, flowSpeed: 0.72f, flowIntensity: 1.05f, chargeLevel: 0.55f);
            Ui3ACanvasFactory.CreateImage(bandRoot, "TopGoldTrim",
                new Vector2(0.14f, 1f), new Vector2(0.86f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f), new Vector2(0f, 2.5f), Color.white, Ui3ACanvasFactory.BarTrimSprite, goldTrimMat);
            Ui3ACanvasFactory.CreateImage(bandRoot, "BottomGoldTrim",
                new Vector2(0.14f, 0f), new Vector2(0.86f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(0f, 2.5f), Color.white, Ui3ACanvasFactory.BarTrimSprite, goldTrimMat);

            Ui3ACanvasFactory.CreateCinnabarSeal(bandRoot, "MilestoneSeal",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-430f, 0f), 46f, "破", out _, out sealGlyphText);

            titleText = Ui3ACanvasFactory.CreateText(bandRoot, "MilestoneTitle",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 22f), new Vector2(0f, 82f), "", InkGoldUI.BrushFont, 68,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter, addShadow: true);

            subText = Ui3ACanvasFactory.CreateText(bandRoot, "MilestoneSub",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -42f), new Vector2(0f, 38f), "", InkGoldUI.ScrollFont, 22,
                Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, addShadow: true);
        }

        void HandleEnemyDefeated(string monsterId, string zoneId, Vector3 pos, bool isBoss)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            var def = BestiaryCatalog.Get(monsterId);
            bool isMiniBoss = def != null && def.IsMiniBoss;
            if (!isBoss && !isMiniBoss) return;

            string displayName = def != null && !string.IsNullOrEmpty(def.name) ? def.name : monsterId;
            string title = isBoss ? "大　妖　伏　诛" : "秘　境　异　兽　已　破";
            string sub = isBoss
                ? (monsterId == "MON_JULINGSHEN_BOSS" ? "第九重双阙守将 · 巨灵神 败退" : $"{displayName} · 镇关已破")
                : $"{displayName} · 昆仑秘境已解";

            ShowMilestone(isBoss ? "诛" : "破", title, sub, InkGoldUI.GoldBright, durationSec: 3.4f, triggerKillSlowMo: true);
        }

        public void ShowShrineLit(string shrineName)
        {
            string name = string.IsNullOrEmpty(shrineName) ? "星官云台" : shrineName;
            ShowMilestone("燃", "星　官　云　台　已　燃", $"{name} · 檀香既起，缩地可归",
                new Color(0.92f, 0.78f, 0.44f, 1f), durationSec: 3.0f, triggerKillSlowMo: false);
        }

        public void ShowMilestone(string seal, string title, string subtitle, Color accent, float durationSec = 3.2f, bool triggerKillSlowMo = false)
        {
            activeSeal = string.IsNullOrEmpty(seal) ? "破" : seal;
            activeTitle = title ?? "";
            activeSubtitle = subtitle ?? "";
            activeAccent = accent;
            totalDuration = Mathf.Max(1.6f, durationSec);
            remaining = totalDuration;

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && !Application.isBatchMode)
            {
                EnsureUgui();
                if (titleText != null)
                {
                    titleText.text = activeTitle;
                    titleText.color = activeAccent;
                }
                if (subText != null) subText.text = activeSubtitle;
                if (sealGlyphText != null) sealGlyphText.text = activeSeal;
                if (goldTrimMat != null) goldTrimMat.color = activeAccent;
            }

            NineHeavenAudioDirector.EnsureExists().PlayOneShot(
                "NineHeavenAudio/SFX_RealmGate_Bell", triggerKillSlowMo ? 0.56f : 0.38f, triggerKillSlowMo ? 0.72f : 0.94f);

            if (triggerKillSlowMo && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal && !PhotoModeController.IsOpen)
            {
                slowMoRemaining = SlowMoTotal;
                ownsTimeScale = true;
                Time.timeScale = 0.28f;
            }
        }

        void ReleaseSlowMoIfOwned()
        {
            if (!ownsTimeScale) return;
            ownsTimeScale = false;
            slowMoRemaining = 0f;
            if (!InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal && !PhotoModeController.IsOpen && !MainMenu.IsOpen)
                Time.timeScale = 1f;
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (remaining > 0f)
                remaining = Mathf.Max(0f, remaining - udt);

            if (ownsTimeScale)
            {
                if (InkGoldUI.ShouldPauseWorld || GameFlow.IsPausedModal || PhotoModeController.IsOpen || MainMenu.IsOpen)
                {
                    ownsTimeScale = false;
                    slowMoRemaining = 0f;
                    return;
                }

                slowMoRemaining -= udt;
                if (slowMoRemaining <= 0f)
                {
                    ReleaseSlowMoIfOwned();
                }
                else
                {
                    float progress = 1f - Mathf.Clamp01(slowMoRemaining / SlowMoTotal);
                    Time.timeScale = progress < 0.55f ? 0.28f : Mathf.Lerp(0.28f, 1f, (progress - 0.55f) / 0.45f);
                }
            }

            UpdateUguiVisual();
        }

        void UpdateUguiVisual()
        {
            if (mileGroup == null) return;
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback || remaining <= 0.01f || string.IsNullOrEmpty(activeTitle)
                || MainMenu.IsOpen || StoryVideoPlayer.IsPlaying || PhotoModeController.IsOpen)
            {
                if (mileGroup.alpha > 0.001f) mileGroup.alpha = 0f;
                return;
            }

            float elapsed = totalDuration - remaining;
            float fadeIn = Mathf.Clamp01(elapsed / 0.45f);
            float fadeOut = Mathf.Clamp01(remaining / 0.85f);
            float easeIn = 1f - Mathf.Pow(1f - fadeIn, 3f);

            mileGroup.alpha = Mathf.Clamp01(easeIn * fadeOut);
            Ui3ACanvasFactory.SetInkProgress(inkRibbonMat, Mathf.Min(easeIn, fadeOut));
            if (bandRoot != null)
            {
                float sx = Mathf.Lerp(0.84f, 1.0f, easeIn);
                bandRoot.localScale = new Vector3(sx, 1f, 1f);
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (remaining <= 0.01f || string.IsNullOrEmpty(activeTitle)) return;
            if (MainMenu.IsOpen || StoryVideoPlayer.IsPlaying || PhotoModeController.IsOpen) return;

            GUI.depth = -28;
            float s = InkGoldUI.FitScale;
            float sw = Screen.width;
            float sh = Screen.height;

            float elapsed = totalDuration - remaining;
            float fadeIn = Mathf.Clamp01(elapsed / 0.42f);
            float fadeOut = Mathf.Clamp01(remaining / 0.85f);
            float easeIn = 1f - Mathf.Pow(1f - fadeIn, 3f);
            float a = easeIn * fadeOut;
            if (a <= 0.01f) return;

            float bandH = 148f * s;
            float bandY = sh * 0.34f;
            float expandW = Mathf.Lerp(sw * 0.52f, sw * 0.82f, easeIn);
            float bandX = (sw - expandW) * 0.5f;

            InkGoldUI.DrawInkBrushBack(new Rect(bandX, bandY, expandW, bandH),
                new Color(0.012f, 0.016f, 0.020f, 0.78f * a));

            Color lineCol = new Color(activeAccent.r, activeAccent.g, activeAccent.b, 0.62f * a);
            float lineW = expandW * 0.68f;
            float lineX = (sw - lineW) * 0.5f;
            InkGoldUI.DrawFadeHairline(new Rect(lineX, bandY + 8f * s, lineW, 1.5f * s), lineCol);
            InkGoldUI.DrawFadeHairline(new Rect(lineX, bandY + bandH - 8f * s, lineW, 1.5f * s), lineCol);

            float titleY = bandY + 26f * s + (1f - easeIn) * 10f * s;
            InkGoldUI.DrawText(new Rect(0f, titleY, sw, 64f * s), activeTitle,
                InkGoldUI.BrushFont, Mathf.RoundToInt(54f * s),
                new Color(activeAccent.r, activeAccent.g, activeAccent.b, a),
                TextAnchor.MiddleCenter, FontStyle.Normal, true, a);

            if (!string.IsNullOrEmpty(activeSubtitle))
            {
                InkGoldUI.DrawText(new Rect(0f, bandY + 94f * s, sw, 30f * s), activeSubtitle,
                    InkGoldUI.ScrollFont, Mathf.RoundToInt(17.5f * s),
                    new Color(InkGoldUI.Ivory.r, InkGoldUI.Ivory.g, InkGoldUI.Ivory.b, 0.92f * a),
                    TextAnchor.MiddleCenter, FontStyle.Normal, false, a);
            }

            float sealSz = 30f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(lineX - sealSz - 12f * s, bandY + (bandH - sealSz) * 0.5f, sealSz, sealSz),
                activeSeal, 0.90f * a);
        }
    }
}
