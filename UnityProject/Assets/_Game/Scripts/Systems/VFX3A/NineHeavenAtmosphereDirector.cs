using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Map;

namespace Zaomeng.Systems.VFX3A
{
    /// <summary>
    /// 《忆西游》九重天 URP 14 电影级后处理还原与分境氛围导演（零改动任何 .unity / .asset 磁盘文件）：
    /// 1. 启动时自动检测场景现有 URP Global Volume Profile（如 NineHeaven_URP_PostProfile / T3_T9 / Underworld）；
    ///    若因编辑器序列化缺失 sub-asset 导致 components 全为 null（常见于未执行 AddObjectToAsset 的磁盘 Profile），
    ///    立即在内存中 1:1 完整重建主脑 SetupNineHeavenURP_V9 的 ACES 电影色调映射 + HDR Bloom + +0.24 曝光 +
    ///    +17 对比度 + +10 饱和度 + LiftGammaGain + SplitToning + Thin1 FilmGrain + Vignette，
    ///    让 Play Mode 实时画面 100% 还原主脑实拍级通透光影！
    /// 2. 随悟空登临九重天（T1–T9）在主脑基准之上做克制的分境微调（绝不压灰/降饱和），
    ///    Priority = 85，自动让位于瞬态打击后处理 (125) 与 F6 丹青留影拍照滤镜 (135)。
    /// </summary>
    public sealed class NineHeavenAtmosphereDirector : MonoBehaviour
    {
        public static NineHeavenAtmosphereDirector Instance { get; private set; }

        struct TierGrade
        {
            public Color filter;
            public float exposure;
            public float contrast;
            public float saturation;
            public float vignette;
        }

        // 严格以主脑 SetupNineHeavenURP_V9 基准（exposure=+0.24, contrast=+17, saturation=+10, pure white filter）为锚点，
        // T1/T2 100% 还原主脑实拍质感，深重天（T4~T9）仅在其上叠加克制的东方电影色温偏移。
        static readonly TierGrade[] Grades =
        {
            // T1 青松古门：100% 忠实主脑 V9 实拍基准（纯净通透、暖石苍松、零发灰零偏青）
            new TierGrade { filter = Color.white, exposure = 0.24f, contrast = 17f, saturation = 10f, vignette = 0.16f },
            // T2 雨雾断桥：忠实主脑 V17 基准，微留清透水汽
            new TierGrade { filter = new Color(0.99f, 1.00f, 1.01f, 1f), exposure = 0.22f, contrast = 17f, saturation = 8f, vignette = 0.17f },
            // T3 建木幽林：古林斑驳 · 温润青黛
            new TierGrade { filter = new Color(0.99f, 1.01f, 0.98f, 1f), exposure = 0.22f, contrast = 17f, saturation = 10f, vignette = 0.16f },
            // T4 炎火烽台：玄岩余烬 · 暖金赤焰
            new TierGrade { filter = new Color(1.03f, 0.98f, 0.95f, 1f), exposure = 0.20f, contrast = 19f, saturation = 11f, vignette = 0.19f },
            // T5 寒峰雪亭：雪岭孤亭 · 清冷霜银
            new TierGrade { filter = new Color(0.96f, 0.99f, 1.03f, 1f), exposure = 0.20f, contrast = 18f, saturation = 4f,  vignette = 0.18f },
            // T6 悬圃雷泽：黑云压城 · 沉郁雷靛
            new TierGrade { filter = new Color(0.96f, 0.98f, 1.03f, 1f), exposure = 0.18f, contrast = 19f, saturation = 6f,  vignette = 0.20f },
            // T7 玉槛丹庭：破云晴海 · 玉白通透
            new TierGrade { filter = new Color(1.01f, 1.00f, 0.98f, 1f), exposure = 0.25f, contrast = 16f, saturation = 11f, vignette = 0.14f },
            // T8 天街朱廊：秋廊落花 · 暗朱古金
            new TierGrade { filter = new Color(1.02f, 0.99f, 0.96f, 1f), exposure = 0.23f, contrast = 18f, saturation = 10f, vignette = 0.16f },
            // T9 阊阖双阙：九霄金顶 · 史诗暗金
            new TierGrade { filter = new Color(1.03f, 0.99f, 0.94f, 1f), exposure = 0.24f, contrast = 19f, saturation = 10f, vignette = 0.19f }
        };

        public int ActiveTierIndex { get; private set; }
        public bool RestoredMissingSceneProfile { get; private set; }

        Volume atmoVolume;
        VolumeProfile runtimeProfile;
        ColorAdjustments colorAdj;
        Vignette vignetteFx;

        Color curFilter = Color.white;
        float curExposure = 0.24f;
        float curContrast = 17f;
        float curSaturation = 10f;
        float curVignette = 0.16f;
        float nextPollAt;
        bool isUnderworldScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static NineHeavenAtmosphereDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenAtmosphereDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<NineHeavenAtmosphereDirector>();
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
            SetupVolume();
            InspectAndSyncSceneContext(SceneManager.GetActiveScene());
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (runtimeProfile != null) Destroy(runtimeProfile);
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            InspectAndSyncSceneContext(scene);
        }

        void InspectAndSyncSceneContext(Scene scene)
        {
            isUnderworldScene = scene.name.IndexOf("Underworld", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool sceneHasHealthyToneProfile = false;

            var allVolumes = FindObjectsOfType<Volume>(true);
            for (int i = 0; i < allVolumes.Length; i++)
            {
                var v = allVolumes[i];
                if (v == null || v == atmoVolume || !v.isGlobal || !v.enabled) continue;
                var prof = v.sharedProfile;
                if (prof == null || prof.components == null || prof.components.Count == 0) continue;

                int validCount = 0;
                for (int c = 0; c < prof.components.Count; c++)
                {
                    if (prof.components[c] != null) validCount++;
                }
                if (validCount > 0 && prof.TryGet<Tonemapping>(out _))
                {
                    sceneHasHealthyToneProfile = true;
                    break;
                }
            }

            RestoredMissingSceneProfile = !sceneHasHealthyToneProfile;
            if (atmoVolume != null)
            {
                // 若场景磁盘 PostProfile 缺失 sub-asset（全为 null），立即满权重接管还原完整 ACES + Bloom + 曝光；
                // 即使在主界面冷开场背后也保持 100% 电影级曝光通透。
                atmoVolume.weight = RestoredMissingSceneProfile ? 1f : 0.35f;
            }

            if (isUnderworldScene)
            {
                curFilter = new Color(0.92f, 0.97f, 1.03f, 1f);
                curExposure = 0.14f;
                curContrast = 18f;
                curSaturation = 4f;
                curVignette = 0.22f;
            }
            else
            {
                TierGrade t0 = Grades[0];
                curFilter = t0.filter;
                curExposure = t0.exposure;
                curContrast = t0.contrast;
                curSaturation = t0.saturation;
                curVignette = t0.vignette;
            }
            ApplyCurrentColorGrade();
        }

        void SetupVolume()
        {
            var go = new GameObject("NineHeaven_TierAtmosphereVolume");
            go.transform.SetParent(transform, false);
            atmoVolume = go.AddComponent<Volume>();
            atmoVolume.isGlobal = true;
            atmoVolume.priority = 85f;
            atmoVolume.weight = 1f;

            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

            // 1:1 完整重建主脑 SetupNineHeavenURP_V9 电影级 URP 后处理链（ACES + HDR Bloom + SplitToning + LGG + Grain）
            var tone = runtimeProfile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = runtimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.74f);
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(8.0f);

            var wb = runtimeProfile.Add<WhiteBalance>(true);
            wb.temperature.Override(0f);
            wb.tint.Override(0f);

            colorAdj = runtimeProfile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.24f);
            colorAdj.colorFilter.Override(Color.white);
            colorAdj.contrast.Override(17f);
            colorAdj.saturation.Override(10f);

            var lgg = runtimeProfile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1.000f, 1.000f, 1.000f, -0.014f));
            lgg.gamma.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.004f));
            lgg.gain.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.024f));

            var split = runtimeProfile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.98f, 0.98f, 0.99f, 1f));
            split.highlights.Override(new Color(1.00f, 1.00f, 0.99f, 1f));
            split.balance.Override(0f);

            var grain = runtimeProfile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.14f);
            grain.response.Override(0.80f);

            vignetteFx = runtimeProfile.Add<Vignette>(true);
            vignetteFx.intensity.Override(0.18f);
            vignetteFx.smoothness.Override(0.50f);
            vignetteFx.rounded.Override(false);

            atmoVolume.profile = runtimeProfile;
        }

        void Update()
        {
            if (atmoVolume == null) return;

            // 仅在拍照模式或全屏视频播放时让位；主界面与实玩始终保持完整 ACES 通透光影
            bool yieldToOther = StoryVideoPlayer.IsPlaying || PhotoModeController.IsOpen;
            float baseWeight = RestoredMissingSceneProfile ? 1.0f : 0.35f;
            float targetWeight = yieldToOther ? 0f : baseWeight;
            atmoVolume.weight = Mathf.MoveTowards(atmoVolume.weight, targetWeight, Time.unscaledDeltaTime * 3.0f);
            if (atmoVolume.weight <= 0.005f) return;

            if (isUnderworldScene)
            {
                ApplyCurrentColorGrade();
                return;
            }

            if (Time.unscaledTime >= nextPollAt)
            {
                nextPollAt = Time.unscaledTime + 0.55f;
                var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
                if (tier != null)
                    ActiveTierIndex = Mathf.Clamp(tier.activeOrder - 1, 0, Grades.Length - 1);
            }

            TierGrade target = Grades[Mathf.Clamp(ActiveTierIndex, 0, Grades.Length - 1)];
            float blend = 1f - Mathf.Exp(-1.6f * Time.unscaledDeltaTime);
            curFilter = Color.Lerp(curFilter, target.filter, blend);
            curExposure = Mathf.Lerp(curExposure, target.exposure, blend);
            curContrast = Mathf.Lerp(curContrast, target.contrast, blend);
            curSaturation = Mathf.Lerp(curSaturation, target.saturation, blend);
            curVignette = Mathf.Lerp(curVignette, target.vignette, blend);

            ApplyCurrentColorGrade();
        }

        void ApplyCurrentColorGrade()
        {
            if (colorAdj != null)
            {
                colorAdj.postExposure.value = curExposure;
                colorAdj.colorFilter.value = curFilter;
                colorAdj.contrast.value = curContrast;
                colorAdj.saturation.value = curSaturation;
            }
            if (vignetteFx != null)
                vignetteFx.intensity.value = curVignette;
        }
    }
}
