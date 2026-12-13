using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems
{
    public enum CampaignActId
    {
        ColdOpenAndMenu = 0,
        Act1_UnderworldPrologue = 1,
        Act2_NineHeavenLower = 2,
        Act3_NineHeavenUpper = 3,
        Epilogue_CloudSouthGate = 4
    }

    [Serializable]
    public sealed class SceneFlowEntry
    {
        public CampaignActId actId;
        public string displayTitle;
        public string subtitle;
        public string primaryUrpScene;
        public string[] fallbackScenes;
        public string preCinemaMp4;
        public string postCinemaMp4;
    }

    /// <summary>
    /// 《忆西游》全游三幕 URP 14 无缝主线路由清单与水墨加载罩导演：
    /// - 完整打通：冷开场大片 → 60fps 活体主界面 → Underworld_URP_Candidate（地府序章）→
    ///   NineHeaven_V6_T1_J1_T2（一至二重天）→ NineHeaven_V6_T3_to_T9_URP（三至九重天与双阙巨灵神终战）→
    ///   上篇终章大片《断斧唤云 · 遥望南天门》；
    /// - 内置 BuildSettings 安全探测：若目标候选 URP 场景暂未加入 BuildSettings，自动优雅降级回已注册场景并打印诊断日志，绝不卡死崩溃；
    /// - 切换期间展开 UI3A_InkWashDissolve 水墨晕染黑场加载罩，随机轮播《九门断史》古雅语录与鎏金进度条。
    /// </summary>
    public sealed class NineHeavenSceneRouter : MonoBehaviour
    {
        public static NineHeavenSceneRouter Instance { get; private set; }
        public static bool IsTransitioning => Instance != null && Instance.isTransitioning;

        public static readonly SceneFlowEntry[] SceneFlowManifest =
        {
            new SceneFlowEntry
            {
                actId = CampaignActId.ColdOpenAndMenu,
                displayTitle = "序 · 云崖听风",
                subtitle = "冷开场大片直化 60fps 活体主界面",
                primaryUrpScene = "NineHeaven_V6_T1_J1_T2",
                fallbackScenes = new[] { "NineHeaven_Travel" },
                preCinemaMp4 = "YiXiYou_ColdOpen_ToMainMenu_1080p.mp4",
                postCinemaMp4 = ""
            },
            new SceneFlowEntry
            {
                actId = CampaignActId.Act1_UnderworldPrologue,
                displayTitle = "第一幕 · 幽冥焚簿",
                subtitle = "地府森罗 · 破执寻源",
                primaryUrpScene = "Underworld_URP_Candidate",
                fallbackScenes = new[] { "Underworld_Travel", "NineHeaven_V6_T1_J1_T2", "NineHeaven_Travel" },
                preCinemaMp4 = "YiXiYou_Prologue01_DirectorCut_1080p.mp4",
                postCinemaMp4 = ""
            },
            new SceneFlowEntry
            {
                actId = CampaignActId.Act2_NineHeavenLower,
                displayTitle = "第二幕 · 云阶初踏",
                subtitle = "九重天第一至二重 · 青松古门至雨雾断桥",
                primaryUrpScene = "NineHeaven_V6_T1_J1_T2",
                fallbackScenes = new[] { "NineHeaven_Travel" },
                preCinemaMp4 = "",
                postCinemaMp4 = ""
            },
            new SceneFlowEntry
            {
                actId = CampaignActId.Act3_NineHeavenUpper,
                displayTitle = "第三幕 · 破霄问天",
                subtitle = "九重天第三至九重 · 建木古林至阊阖双阙巨灵神终战",
                primaryUrpScene = "NineHeaven_V6_T3_to_T9_URP",
                fallbackScenes = new[] { "NineHeaven_V6_T1_J1_T2", "NineHeaven_Travel" },
                preCinemaMp4 = "",
                postCinemaMp4 = "YiXiYou_Ending02_CloudSouthGate_1080p.mp4"
            },
            new SceneFlowEntry
            {
                actId = CampaignActId.Epilogue_CloudSouthGate,
                displayTitle = "上篇终章 · 断斧唤云",
                subtitle = "遥望南天门 · 九门断史未完待续",
                primaryUrpScene = "NineHeaven_V6_T3_to_T9_URP",
                fallbackScenes = new[] { "NineHeaven_V6_T1_J1_T2", "NineHeaven_Travel" },
                preCinemaMp4 = "YiXiYou_Ending02_CloudSouthGate_1080p.mp4",
                postCinemaMp4 = ""
            }
        };

        static readonly string[] NineDoorsQuotes =
        {
            "《九门断史 · 卷壹》：青松守云阶，凡踏石梯者，皆须以本心照影，莫问来路。",
            "《九门断史 · 卷叁》：建木昔为众帝登天之梯，今唯余枯荣相抱，听风叹五百年。",
            "《九门断史 · 卷伍》：寒峰雪亭墨未干，霜客留简问苍天——若天道无情，何必立九门？",
            "《九门断史 · 卷柒》：玉槛穿云见晴海，一粒金丹半卷书，原是旧时齐天影。",
            "《九门断史 · 卷捌》：史官墨尘记九史，敢留真字在朱廊，哪怕神斧悬顶不改一笔。",
            "《九门断史 · 卷玖》：阊阖双阙镇天南，巨灵单持宣花斧——唯大小随心者，可破万钧。"
        };

        bool isTransitioning;
        string lastRouteDiagnostic = "";

        // UGUI 水墨加载过渡罩
        Canvas loadCanvas;
        CanvasGroup loadGroup;
        Material inkBgMat;
        Material progressGoldMat;
        Text actTitleTxt;
        Text actSubTxt;
        Text quoteTxt;
        Image progressFillImg;
        Text sealGlyphTxt;

        public string LastRouteDiagnostic => lastRouteDiagnostic;
        public bool HasLoadingOverlayBuilt => loadCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static NineHeavenSceneRouter EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenSceneRouter>();
            if (Instance != null) return Instance;

            var go = new GameObject("NineHeaven_SceneRouter");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NineHeavenSceneRouter>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (!Application.isBatchMode) EnsureLoadingOverlay();
        }

        void OnDestroy()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref inkBgMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref progressGoldMat);
            if (Instance == this) Instance = null;
        }

        void EnsureLoadingOverlay()
        {
            if (loadCanvas != null) return;
            loadCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_SceneLoadingCanvas",
                Ui3ACanvasFactory.SortSceneLoading, interactive: false, out loadGroup);
            loadGroup.alpha = 0f;
            loadCanvas.enabled = false;

            inkBgMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.012f, 0.016f, 0.022f, 0.99f),
                new Color(0.86f, 0.70f, 0.36f, 0.72f), 0f);
            Ui3ACanvasFactory.CreateImage(loadCanvas.transform, "InkBlackout",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, inkBgMat);

            Ui3ACanvasFactory.CreateCinnabarSeal(loadCanvas.transform, "RouteSeal",
                new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f),
                new Vector2(-260f, 0f), 42f, "渡", out _, out sealGlyphTxt);

            actTitleTxt = Ui3ACanvasFactory.CreateText(loadCanvas.transform, "ActTitle",
                new Vector2(0f, 0.62f), new Vector2(1f, 0.62f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 68f), "", InkGoldUI.BrushFont, 54,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);

            actSubTxt = Ui3ACanvasFactory.CreateText(loadCanvas.transform, "ActSub",
                new Vector2(0f, 0.54f), new Vector2(1f, 0.54f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 34f), "", InkGoldUI.ScrollFont, 22,
                Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleCenter);

            quoteTxt = Ui3ACanvasFactory.CreateText(loadCanvas.transform, "NineDoorsQuote",
                new Vector2(0.14f, 0.22f), new Vector2(0.86f, 0.22f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 68f), "", InkGoldUI.ScrollFont, 20,
                Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, wrap: true);

            var track = Ui3ACanvasFactory.CreateImage(loadCanvas.transform, "ProgressTrack",
                new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(680f, 6f), new Color(0.14f, 0.16f, 0.18f, 0.85f));
            progressGoldMat = Ui3ACanvasFactory.CreateGoldFoilMaterial(
                Ui3ACanvasFactory.GoldBright, flowSpeed: 0.9f, flowIntensity: 1.2f, chargeLevel: 0.65f);
            progressFillImg = Ui3ACanvasFactory.CreateImage(track.transform, "ProgressFill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, progressGoldMat);
            progressFillImg.type = Image.Type.Filled;
            progressFillImg.fillMethod = Image.FillMethod.Horizontal;
            progressFillImg.fillAmount = 0f;
        }

        public static SceneFlowEntry GetEntry(CampaignActId actId)
        {
            for (int i = 0; i < SceneFlowManifest.Length; i++)
                if (SceneFlowManifest[i].actId == actId) return SceneFlowManifest[i];
            return SceneFlowManifest[0];
        }

        /// <summary>检测当前活动场景归属哪一幕。</summary>
        public static CampaignActId DetectCurrentAct()
        {
            string name = SceneManager.GetActiveScene().name;
            if (name.IndexOf("Underworld", StringComparison.OrdinalIgnoreCase) >= 0)
                return CampaignActId.Act1_UnderworldPrologue;
            if (name.IndexOf("T3_to_T9", StringComparison.OrdinalIgnoreCase) >= 0)
                return CampaignActId.Act3_NineHeavenUpper;
            return CampaignActId.Act2_NineHeavenLower;
        }

        /// <summary>解析该幕实际可安全加载的场景名（严格检查 BuildSettings，未注册则优雅降级不崩溃）。</summary>
        public static string ResolveLoadableScene(CampaignActId actId, out bool usedFallback, out string diagnostic)
        {
            var entry = GetEntry(actId);
            usedFallback = false;

            if (!string.IsNullOrEmpty(entry.primaryUrpScene) && Application.CanStreamedLevelBeLoaded(entry.primaryUrpScene))
            {
                diagnostic = $"[SceneRouter] 命中主 URP 场景：{entry.primaryUrpScene} ({entry.displayTitle})";
                return entry.primaryUrpScene;
            }

            if (entry.fallbackScenes != null)
            {
                for (int i = 0; i < entry.fallbackScenes.Length; i++)
                {
                    string fb = entry.fallbackScenes[i];
                    if (!string.IsNullOrEmpty(fb) && Application.CanStreamedLevelBeLoaded(fb))
                    {
                        usedFallback = true;
                        diagnostic = $"[SceneRouter] 候选 URP 场景 '{entry.primaryUrpScene}' 暂未加入 BuildSettings，优雅降级至已注册场景 '{fb}'";
                        return fb;
                    }
                }
            }

            string current = SceneManager.GetActiveScene().name;
            usedFallback = true;
            diagnostic = $"[SceneRouter] 目标幕场景均未注册于 BuildSettings，原地保持当前场景 '{current}'（安全兜底）";
            return current;
        }

        public bool RouteToAct(CampaignActId actId, bool playPreCinemaIfAvailable = false)
        {
            if (isTransitioning) return false;
            StartCoroutine(RouteRoutine(actId, playPreCinemaIfAvailable, null));
            return true;
        }

        /// <summary>跨幕切场并在新幕就绪后精确瞬移至指定重天星官云台（供三界山河图与 F7 直通车使用）。</summary>
        public bool RouteToActAndTeleport(CampaignActId actId, TeleportRequest? pendingTeleport)
        {
            if (isTransitioning) return false;
            StartCoroutine(RouteRoutine(actId, false, pendingTeleport));
            return true;
        }

        public bool RouteToNextAct()
        {
            CampaignActId cur = DetectCurrentAct();
            switch (cur)
            {
                case CampaignActId.Act1_UnderworldPrologue:
                    return RouteToAct(CampaignActId.Act2_NineHeavenLower, false);
                case CampaignActId.Act2_NineHeavenLower:
                    return RouteToAct(CampaignActId.Act3_NineHeavenUpper, false);
                default:
                    TriggerUpperActEndingCinema();
                    return true;
            }
        }

        public void TriggerUpperActEndingCinema()
        {
            UnifiedSaveManager.SetWorldFlag("FLAG_NH_COMPLETED", "1");
            UnifiedSaveManager.SetWorldFlag("FLAG_SOUTH_GATE_REVEALED", "1");
            UnifiedSaveManager.AutoSave();

            var entry = GetEntry(CampaignActId.Epilogue_CloudSouthGate);
            if (!string.IsNullOrEmpty(entry.preCinemaMp4) && StoryVideoPlayer.HasStreamingVideo(entry.preCinemaMp4))
            {
                StoryVideoPlayer.Play(entry.preCinemaMp4, "上篇终章 · 断斧唤云", null);
            }
            else
            {
                Toast.Show("上篇终章已完结 · 遥望南天门（可于影集重温终章大片）", 3.2f);
            }
        }

        IEnumerator RouteRoutine(CampaignActId actId, bool playPreCinema, TeleportRequest? pendingTeleport)
        {
            isTransitioning = true;
            var entry = GetEntry(actId);

            UnifiedSaveManager.AutoSave();

            if (playPreCinema && !string.IsNullOrEmpty(entry.preCinemaMp4) && StoryVideoPlayer.HasStreamingVideo(entry.preCinemaMp4))
            {
                bool videoDone = false;
                StoryVideoPlayer.Play(entry.preCinemaMp4, entry.displayTitle, () => videoDone = true);
                while (!videoDone && StoryVideoPlayer.IsPlaying)
                    yield return null;
            }

            string targetScene = ResolveLoadableScene(actId, out bool usedFallback, out string diag);
            lastRouteDiagnostic = diag;
            Debug.Log(diag);

            if (!Application.isBatchMode)
            {
                EnsureLoadingOverlay();
                loadCanvas.enabled = true;
                if (actTitleTxt != null) actTitleTxt.text = entry.displayTitle;
                if (actSubTxt != null) actSubTxt.text = entry.subtitle;
                if (quoteTxt != null) quoteTxt.text = NineDoorsQuotes[UnityEngine.Random.Range(0, NineDoorsQuotes.Length)];
                if (sealGlyphTxt != null) sealGlyphTxt.text = actId == CampaignActId.Act1_UnderworldPrologue ? "冥" : (actId == CampaignActId.Act3_NineHeavenUpper ? "霄" : "渡");
                if (progressFillImg != null) progressFillImg.fillAmount = 0.05f;

                // 水墨渐显黑场罩（0.55s）
                float t = 0f;
                while (t < 0.55f)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / 0.55f);
                    loadGroup.alpha = k;
                    Ui3ACanvasFactory.SetInkProgress(inkBgMat, k);
                    yield return null;
                }
                loadGroup.alpha = 1f;
                Ui3ACanvasFactory.SetInkProgress(inkBgMat, 1f);
            }

            Time.timeScale = 1f;
            string currentName = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(targetScene) && (!usedFallback || targetScene != currentName))
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Single);
                if (op != null)
                {
                    while (!op.isDone)
                    {
                        if (progressFillImg != null)
                            progressFillImg.fillAmount = Mathf.Clamp01(op.progress / 0.9f);
                        yield return null;
                    }
                }
            }
            else if (usedFallback)
            {
                Toast.Show($"已按 BuildSettings 安全路由保持于 {targetScene}", 2.2f);
            }

            if (progressFillImg != null) progressFillImg.fillAmount = 1f;
            yield return new WaitForSecondsRealtime(0.20f);

            // 若携带跨幕定点传送请求，等新场景角色与锚点完成 Start() 后再精准落位，并强制执行全场景贴地保险
            if (pendingTeleport.HasValue)
            {
                yield return null;
                yield return null;
                TeleportService.TryTeleport(pendingTeleport.Value);
            }
            else
            {
                yield return null;
                var tcAfterLoad = FindObjectOfType<TravelController>();
                if (tcAfterLoad != null) tcAfterLoad.SnapPlayerToGroundSafe(0.80f);
            }

            // 水墨渐散揭示新幕
            if (!Application.isBatchMode && loadCanvas != null)
            {
                float t = 0f;
                while (t < 0.60f)
                {
                    t += Time.unscaledDeltaTime;
                    float k = 1f - Mathf.Clamp01(t / 0.60f);
                    loadGroup.alpha = k;
                    Ui3ACanvasFactory.SetInkProgress(inkBgMat, k);
                    yield return null;
                }
                loadGroup.alpha = 0f;
                loadCanvas.enabled = false;
            }

            isTransitioning = false;
        }
    }
}
