using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Zaomeng.Systems.Settings
{
    public enum GraphicsQualityPreset
    {
        CinemaNative = 0,        // 电影原画档：RenderScale 1.0 + 原生抗锯齿 + 极高阴影
        HighRefreshBalanced = 1, // 高画质均衡档：RenderScale 0.85 + URP 14 原生 FSR 1.0 锐化
        CompetitiveUltraFps = 2, // 中画质高刷档：RenderScale 0.75 + FSR 1.0 + 阴影距离微缩
        LowPerformance = 3       // 低画质流畅档：RenderScale 0.65 + FSR 1.0 + 轻量阴影
    }

    public enum ShadowQualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    /// <summary>
    /// 《忆西游》统一系统设置与高刷画质持久化中心（PlayerPrefs 零侵入存储，Standalone .exe 开箱生效）：
    /// - 实时驱动 5 路独立音量（主音量 / 音乐 / 配音 / 音效 / 环境）与鼠标/手柄视角灵敏度；
    /// - 彻底解除 60fps 硬锁：支持 60 / 90 / 120（默认）/ 144 / 无上限（-1）+ 垂直同步（VSync）开关；
    /// - 实时驱动 URP 14 画质四档（低/中/高/电影原画）、原生 AMD FSR 1.0 超分、4× MSAA 开关与阴影四档热切！
    /// </summary>
    public static class GameSettingsManager
    {
        const string KeyMaster = "zm_set_master_vol";
        const string KeyBgm = "zm_set_bgm_vol";
        const string KeySfx = "zm_set_sfx_vol";
        const string KeyVoice = "zm_set_voice_vol";
        const string KeyAmbient = "zm_set_ambient_vol";
        const string KeySens = "zm_set_mouse_sens";
        const string KeyFpsCap = "zm_set_fps_cap";
        const string KeyVSync = "zm_set_vsync";
        const string KeyQuality = "zm_set_urp_quality_v2";
        const string KeyMsaa4x = "zm_set_msaa4x";
        const string KeyShadowTier = "zm_set_shadow_tier";
        const string KeyRumble = "zm_set_gamepad_rumble";
        const string KeyDmgNumbers = "zm_set_floating_dmg_nums";

        public static readonly int[] SupportedFpsCaps = { 60, 90, 120, 144, -1 };
        public static readonly GraphicsQualityPreset[] QualityOrderLowToUltra =
        {
            GraphicsQualityPreset.LowPerformance,
            GraphicsQualityPreset.CompetitiveUltraFps,
            GraphicsQualityPreset.HighRefreshBalanced,
            GraphicsQualityPreset.CinemaNative
        };

        static bool loaded;
        static bool sceneHooked;
        static float baseThirdPersonSens = -1f;
        static float baseShadowDistance = -1f;

        public static float MasterVolume { get; private set; } = 0.92f;
        public static float BgmVolume { get; private set; } = 0.85f;
        public static float SfxVolume { get; private set; } = 0.90f;
        public static float VoiceVolume { get; private set; } = 0.96f;
        public static float AmbientVolume { get; private set; } = 0.88f;
        public static float MouseSensitivityScale { get; private set; } = 1.0f;

        /// <summary>目标帧率上限（默认 120fps，-1 代表无上限随屏幕刷新率）。</summary>
        public static int TargetFrameRateCap { get; private set; } = 120;
        public static bool VSyncEnabled { get; private set; } = false;
        public static GraphicsQualityPreset QualityPreset { get; private set; } = GraphicsQualityPreset.CinemaNative;
        public static bool Msaa4xEnabled { get; private set; } = true;
        public static ShadowQualityTier ShadowTier { get; private set; } = ShadowQualityTier.High;
        public static float ActiveRenderScale { get; private set; } = 1.0f;
        public static float GamepadRumbleIntensity { get; private set; } = 0.85f;
        public static bool ShowFloatingDamageNumbers { get; private set; } = true;

        public static event Action SettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            if (sceneHooked)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                sceneHooked = false;
            }
            baseThirdPersonSens = -1f;
            baseShadowDistance = -1f;
            SettingsChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootstrapApplyOnLaunch()
        {
            EnsureLoaded();
        }

        static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Application.isPlaying)
                ApplyUrpQualityPreset();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            if (!sceneHooked)
            {
                SceneManager.sceneLoaded += HandleSceneLoaded;
                sceneHooked = true;
            }
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 0.92f));
            BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBgm, 0.85f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.90f));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVoice, 0.96f));
            AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbient, 0.88f));
            MouseSensitivityScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeySens, 1.0f), 0.4f, 2.2f);
            TargetFrameRateCap = SanitizeFpsCap(PlayerPrefs.GetInt(KeyFpsCap, 120));
            VSyncEnabled = PlayerPrefs.GetInt(KeyVSync, 0) != 0;
            QualityPreset = (GraphicsQualityPreset)Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, (int)GraphicsQualityPreset.CinemaNative), 0, 3);
            Msaa4xEnabled = PlayerPrefs.GetInt(KeyMsaa4x, QualityPreset == GraphicsQualityPreset.CinemaNative ? 1 : 0) != 0;
            ShadowTier = (ShadowQualityTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyShadowTier, (int)ShadowQualityTier.High), 0, 3);
            GamepadRumbleIntensity = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyRumble, 0.85f));
            ShowFloatingDamageNumbers = PlayerPrefs.GetInt(KeyDmgNumbers, 1) != 0;
            ApplyAll();
        }

        static int SanitizeFpsCap(int fps)
        {
            for (int i = 0; i < SupportedFpsCaps.Length; i++)
                if (SupportedFpsCaps[i] == fps) return fps;
            return 120;
        }

        public static void SetMasterVolume(float v)
        {
            EnsureLoaded();
            MasterVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            ApplyAll();
        }

        public static void SetBgmVolume(float v)
        {
            EnsureLoaded();
            BgmVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyBgm, BgmVolume);
            ApplyAll();
        }

        public static void SetSfxVolume(float v)
        {
            EnsureLoaded();
            SfxVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            ApplyAll();
        }

        public static void SetVoiceVolume(float v)
        {
            EnsureLoaded();
            VoiceVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyVoice, VoiceVolume);
            ApplyAll();
        }

        public static void SetAmbientVolume(float v)
        {
            EnsureLoaded();
            AmbientVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyAmbient, AmbientVolume);
            ApplyAll();
        }

        public static void SetMouseSensitivityScale(float v)
        {
            EnsureLoaded();
            MouseSensitivityScale = Mathf.Clamp(v, 0.4f, 2.2f);
            PlayerPrefs.SetFloat(KeySens, MouseSensitivityScale);
            ApplyAll();
        }

        public static void SetTargetFrameRateCap(int fps)
        {
            EnsureLoaded();
            TargetFrameRateCap = SanitizeFpsCap(fps);
            PlayerPrefs.SetInt(KeyFpsCap, TargetFrameRateCap);
            ApplyAll();
        }

        public static void SetVSyncEnabled(bool enabled)
        {
            EnsureLoaded();
            VSyncEnabled = enabled;
            PlayerPrefs.SetInt(KeyVSync, enabled ? 1 : 0);
            ApplyAll();
        }

        public static void SetQualityPreset(GraphicsQualityPreset preset)
        {
            EnsureLoaded();
            QualityPreset = preset;
            // 同步联动默认 MSAA 4× 与阴影档位（玩家随后仍可单独覆盖微调）
            switch (preset)
            {
                case GraphicsQualityPreset.CinemaNative:
                    Msaa4xEnabled = true;
                    ShadowTier = ShadowQualityTier.Ultra;
                    break;
                case GraphicsQualityPreset.HighRefreshBalanced:
                    Msaa4xEnabled = false;
                    ShadowTier = ShadowQualityTier.High;
                    break;
                case GraphicsQualityPreset.CompetitiveUltraFps:
                    Msaa4xEnabled = false;
                    ShadowTier = ShadowQualityTier.Medium;
                    break;
                case GraphicsQualityPreset.LowPerformance:
                    Msaa4xEnabled = false;
                    ShadowTier = ShadowQualityTier.Low;
                    break;
            }
            PlayerPrefs.SetInt(KeyQuality, (int)preset);
            PlayerPrefs.SetInt(KeyMsaa4x, Msaa4xEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyShadowTier, (int)ShadowTier);
            ApplyAll();
        }

        public static void SetMsaa4xEnabled(bool enabled)
        {
            EnsureLoaded();
            Msaa4xEnabled = enabled;
            PlayerPrefs.SetInt(KeyMsaa4x, enabled ? 1 : 0);
            ApplyAll();
        }

        public static void SetShadowTier(ShadowQualityTier tier)
        {
            EnsureLoaded();
            ShadowTier = (ShadowQualityTier)Mathf.Clamp((int)tier, 0, 3);
            PlayerPrefs.SetInt(KeyShadowTier, (int)ShadowTier);
            ApplyAll();
        }

        public static void SetGamepadRumbleIntensity(float v)
        {
            EnsureLoaded();
            GamepadRumbleIntensity = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyRumble, GamepadRumbleIntensity);
            ApplyAll();
        }

        public static void SetShowFloatingDamageNumbers(bool show)
        {
            EnsureLoaded();
            ShowFloatingDamageNumbers = show;
            PlayerPrefs.SetInt(KeyDmgNumbers, show ? 1 : 0);
            ApplyAll();
        }

        public static string GetQualityPresetLabel(GraphicsQualityPreset preset)
        {
            switch (preset)
            {
                case GraphicsQualityPreset.CinemaNative: return "电影原画 (原生 1.0×)";
                case GraphicsQualityPreset.HighRefreshBalanced: return "高画质 (FSR 0.85×)";
                case GraphicsQualityPreset.CompetitiveUltraFps: return "中画质 (FSR 0.75×)";
                case GraphicsQualityPreset.LowPerformance: return "低画质 (FSR 0.65×)";
                default: return "电影原画";
            }
        }

        public static string GetShadowTierLabel(ShadowQualityTier tier)
        {
            switch (tier)
            {
                case ShadowQualityTier.Low: return "低 (轻影 · 45m)";
                case ShadowQualityTier.Medium: return "中 (双级 · 75m)";
                case ShadowQualityTier.High: return "高 (三级 · 110m)";
                case ShadowQualityTier.Ultra: return "极高 (四级 · 150m)";
                default: return "高";
            }
        }

        public static string GetFpsCapLabel(int fps)
        {
            return fps <= 0 ? "无上限" : (fps + " FPS");
        }

        public static void ResetDefaults()
        {
            loaded = true;
            MasterVolume = 0.92f;
            BgmVolume = 0.85f;
            SfxVolume = 0.90f;
            VoiceVolume = 0.96f;
            AmbientVolume = 0.88f;
            MouseSensitivityScale = 1.0f;
            TargetFrameRateCap = 120;
            VSyncEnabled = false;
            QualityPreset = GraphicsQualityPreset.CinemaNative;
            Msaa4xEnabled = true;
            ShadowTier = ShadowQualityTier.High;
            GamepadRumbleIntensity = 0.85f;
            ShowFloatingDamageNumbers = true;

            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            PlayerPrefs.SetFloat(KeyBgm, BgmVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetFloat(KeyVoice, VoiceVolume);
            PlayerPrefs.SetFloat(KeyAmbient, AmbientVolume);
            PlayerPrefs.SetFloat(KeySens, MouseSensitivityScale);
            PlayerPrefs.SetInt(KeyFpsCap, TargetFrameRateCap);
            PlayerPrefs.SetInt(KeyVSync, 0);
            PlayerPrefs.SetInt(KeyQuality, (int)QualityPreset);
            PlayerPrefs.SetInt(KeyMsaa4x, 1);
            PlayerPrefs.SetInt(KeyShadowTier, (int)ShadowTier);
            PlayerPrefs.SetFloat(KeyRumble, GamepadRumbleIntensity);
            PlayerPrefs.SetInt(KeyDmgNumbers, 1);
            PlayerPrefs.Save();
            ApplyAll();
        }

        public static void SaveNow()
        {
            PlayerPrefs.Save();
        }

        public static void ApplyAll()
        {
            AudioListener.volume = MasterVolume;

            // 1. 高刷帧率解放与垂直同步控制
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            Application.targetFrameRate = VSyncEnabled ? -1 : TargetFrameRateCap;

            // 2. URP 14 原生画质、AMD FSR 1.0、4× MSAA 与阴影四档实时热切
            ApplyUrpQualityPreset();

            // 3. 相机灵敏度安全缩放
            var tpc = UnityEngine.Object.FindObjectOfType<ThirdPersonCamera>();
            if (tpc != null)
            {
                if (baseThirdPersonSens <= 0.05f)
                    baseThirdPersonSens = Mathf.Max(0.4f, tpc.mouseSensitivity);
                tpc.mouseSensitivity = baseThirdPersonSens * MouseSensitivityScale;
            }

            SettingsChanged?.Invoke();
        }

        static void ApplyUrpQualityPreset()
        {
            float targetScale = 1.0f;
            UpscalingFilterSelection targetFilter = UpscalingFilterSelection.Auto;
            bool overrideFsrSharpness = false;
            float targetFsrSharpness = 0.55f;

            switch (QualityPreset)
            {
                case GraphicsQualityPreset.CinemaNative:
                    targetScale = 1.0f;
                    targetFilter = UpscalingFilterSelection.Auto;
                    overrideFsrSharpness = false;
                    break;
                case GraphicsQualityPreset.HighRefreshBalanced:
                    targetScale = 0.85f;
                    targetFilter = UpscalingFilterSelection.FSR;
                    overrideFsrSharpness = true;
                    targetFsrSharpness = 0.55f;
                    break;
                case GraphicsQualityPreset.CompetitiveUltraFps:
                    targetScale = 0.75f;
                    targetFilter = UpscalingFilterSelection.FSR;
                    overrideFsrSharpness = true;
                    targetFsrSharpness = 0.45f;
                    break;
                case GraphicsQualityPreset.LowPerformance:
                    targetScale = 0.65f;
                    targetFilter = UpscalingFilterSelection.FSR;
                    overrideFsrSharpness = true;
                    targetFsrSharpness = 0.40f;
                    break;
            }

            int targetMsaa = Msaa4xEnabled ? 4 : 1;
            float shadowMul = 1.0f;
            int shadowCascades = 4;
            switch (ShadowTier)
            {
                case ShadowQualityTier.Low:    shadowMul = 0.45f; shadowCascades = 1; break;
                case ShadowQualityTier.Medium: shadowMul = 0.72f; shadowCascades = 2; break;
                case ShadowQualityTier.High:   shadowMul = 1.00f; shadowCascades = 3; break;
                case ShadowQualityTier.Ultra:  shadowMul = 1.25f; shadowCascades = 4; break;
            }

            ActiveRenderScale = targetScale;

            if (!Application.isPlaying) return;

            QualitySettings.anisotropicFiltering = QualityPreset == GraphicsQualityPreset.LowPerformance
                ? AnisotropicFiltering.Enable
                : AnisotropicFiltering.ForceEnable;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                if (baseShadowDistance <= 1f)
                    baseShadowDistance = Mathf.Max(40f, urp.shadowDistance);
                urp.renderScale = targetScale;
                urp.upscalingFilter = targetFilter;
                urp.msaaSampleCount = targetMsaa;
                urp.fsrOverrideSharpness = overrideFsrSharpness;
                if (overrideFsrSharpness)
                    urp.fsrSharpness = targetFsrSharpness;
                urp.shadowDistance = Mathf.Clamp(baseShadowDistance * shadowMul, 35f, 180f);
                urp.shadowCascadeCount = shadowCascades;
            }

            // 运行时柔和压低过重胶片颗粒（只改内存克隆 vol.profile，绝不改写磁盘上的场景后处理资产）
            SoftenRuntimeFilmGrain(QualityPreset == GraphicsQualityPreset.CinemaNative ? 0.02f : 0.04f);
        }

        static void SoftenRuntimeFilmGrain(float maxIntensity)
        {
            var volumes = UnityEngine.Object.FindObjectsOfType<Volume>(false);
            for (int i = 0; i < volumes.Length; i++)
            {
                var vol = volumes[i];
                if (vol == null || !vol.isGlobal || vol.sharedProfile == null) continue;
                if (vol.sharedProfile.TryGet<FilmGrain>(out var sharedGrain)
                    && sharedGrain != null
                    && sharedGrain.active
                    && sharedGrain.intensity.value > maxIntensity)
                {
                    var instProfile = vol.profile;
                    if (instProfile != null && instProfile.TryGet<FilmGrain>(out var runtimeGrain) && runtimeGrain != null)
                    {
                        runtimeGrain.intensity.overrideState = true;
                        runtimeGrain.intensity.value = maxIntensity;
                    }
                }
            }
        }
    }
}
