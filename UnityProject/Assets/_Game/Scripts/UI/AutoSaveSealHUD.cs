using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 3A 静默自动存盘朱砂印微光提示（右上角极克制浮现「存」字朱砂印 + 自动退出存盘保护）。
    /// </summary>
    public sealed class AutoSaveSealHUD : MonoBehaviour
    {
        public static AutoSaveSealHUD Instance { get; private set; }

        float sealTimer;
        const float TotalShowSec = 2.15f;

        // V3.1 右上角极克制朱砂存盘印 UGUI 缓存（零 OnGUI、零每帧 GC）
        Canvas sealCanvas;
        CanvasGroup sealGroup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static AutoSaveSealHUD EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<AutoSaveSealHUD>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<AutoSaveSealHUD>();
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
            if (!Application.isBatchMode) EnsureSealUgui();
        }

        void EnsureSealUgui()
        {
            if (sealCanvas != null) return;
            sealCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_AutoSaveSealCanvas",
                Ui3ACanvasFactory.SortMilestone + 6, interactive: false, out sealGroup);
            sealGroup.alpha = 0f;
            sealCanvas.enabled = false;

            var root = Ui3ACanvasFactory.CreateRect(sealCanvas.transform, "SealRoot",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -24f), new Vector2(118f, 32f));

            Ui3ACanvasFactory.CreateV3TinySeal(root, "Seal",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, 28f, "存", out _);

            Ui3ACanvasFactory.CreateText(root, "Label",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-38f, 0f), new Vector2(-38f, 24f), "已存盘",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight);
        }

        void OnEnable()
        {
            UnifiedSaveManager.SavedToDisk += HandleSaved;
        }

        void OnDisable()
        {
            UnifiedSaveManager.SavedToDisk -= HandleSaved;
        }

        void OnApplicationQuit()
        {
            if (!Application.isBatchMode && !MainMenu.IsOpen && FindObjectOfType<TravelController>() != null)
            {
                UnifiedSaveManager.AutoSave();
            }
        }

        void HandleSaved(int slot)
        {
            sealTimer = TotalShowSec;
        }

        void Update()
        {
            if (sealTimer > 0f)
                sealTimer = Mathf.Max(0f, sealTimer - Time.unscaledDeltaTime);

            if (sealCanvas != null)
            {
                bool show = !Ui3ACanvasFactory.UseLegacyOnGuiFallback && sealTimer > 0.01f && !HudImmersionCoordinator.ShouldHideAllHud;
                if (sealCanvas.enabled != show) sealCanvas.enabled = show;
                if (show)
                {
                    float elapsed = TotalShowSec - sealTimer;
                    float fadeIn = Mathf.Clamp01(elapsed / 0.25f);
                    float fadeOut = Mathf.Clamp01(sealTimer / 0.65f);
                    float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * 7.5f);
                    sealGroup.alpha = fadeIn * fadeOut * pulse;
                }
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (sealTimer <= 0.01f || HudImmersionCoordinator.ShouldHideAllHud) return;

            GUI.depth = -35;
            float s = InkGoldUI.FitScale;
            float elapsed = TotalShowSec - sealTimer;
            float fadeIn = Mathf.Clamp01(elapsed / 0.25f);
            float fadeOut = Mathf.Clamp01(sealTimer / 0.65f);
            float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * 7.5f);
            float a = fadeIn * fadeOut * pulse;

            float sz = 30f * s;
            float rx = Screen.width - sz - 24f * s;
            float ry = 22f * s;

            InkGoldUI.DrawCinnabarSeal(new Rect(rx, ry, sz, sz), "存", 0.92f * a);
            InkGoldUI.DrawText(new Rect(rx - 78f * s, ry, 70f * s, sz), "已存盘",
                InkGoldUI.SansFont, Mathf.RoundToInt(12.5f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.82f * a),
                TextAnchor.MiddleRight);
        }
    }
}
