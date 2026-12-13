using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.VFX3A
{
    /// <summary>
    /// 《忆西游》URP 3A 写实克制型瞬态打击后处理导演：
    /// 严禁廉价红绿重影全屏色散，仅在 [T] 铜头完美弹反与 Boss 重击瞬间给出 0.08~0.11s 极克制微色散、
    /// 轻微镜头呼吸与冷峻高对比暗角，结束即刻归零零常驻开销。
    /// </summary>
    public sealed class Vfx3AImpactPostFx : MonoBehaviour
    {
        public static Vfx3AImpactPostFx Instance { get; private set; }

        Volume impactVolume;
        VolumeProfile runtimeProfile;
        ChromaticAberration chroma;
        LensDistortion lens;
        Vignette vignette;
        ColorAdjustments colorAdj;

        float flashRemaining;
        float flashDuration = 0.09f;
        float flashIntensity;
        bool flashIsParry;

        Damageable cachedPlayerHealth;
        float nextPlayerFindAt;
        float lowHpWeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static Vfx3AImpactPostFx EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<Vfx3AImpactPostFx>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<Vfx3AImpactPostFx>();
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
        }

        void OnEnable()
        {
            Instance = this;
            CombatFeelJuice.ImpactScreenFxRequested += HandleImpactFlash;
        }

        void OnDisable()
        {
            CombatFeelJuice.ImpactScreenFxRequested -= HandleImpactFlash;
            if (impactVolume != null) impactVolume.weight = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (runtimeProfile != null) Destroy(runtimeProfile);
        }

        void SetupVolume()
        {
            var go = new GameObject("VFX3A_ImpactPostFxVolume");
            go.transform.SetParent(transform, false);
            impactVolume = go.AddComponent<Volume>();
            impactVolume.isGlobal = true;
            impactVolume.priority = 125f;
            impactVolume.weight = 0f;

            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            chroma = runtimeProfile.Add<ChromaticAberration>(true);
            chroma.intensity.overrideState = true;
            chroma.intensity.value = 0.12f;

            lens = runtimeProfile.Add<LensDistortion>(true);
            lens.intensity.overrideState = true;
            lens.intensity.value = -0.06f;
            lens.scale.overrideState = true;
            lens.scale.value = 1.015f;

            vignette = runtimeProfile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.22f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.55f;

            colorAdj = runtimeProfile.Add<ColorAdjustments>(true);
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 12f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -16f;

            impactVolume.profile = runtimeProfile;
        }

        void HandleImpactFlash(float intensity, float durationSec, bool isBossOrParry)
        {
            if (impactVolume == null) return;
            flashIntensity = Mathf.Clamp01(intensity);
            flashDuration = Mathf.Clamp(durationSec, 0.05f, 0.14f);
            flashRemaining = flashDuration;
            flashIsParry = isBossOrParry;

            // 写实 3A 克制上限：彻底杜绝廉价红绿花屏
            if (chroma != null) chroma.intensity.value = Mathf.Lerp(0.05f, 0.15f, flashIntensity);
            if (lens != null) lens.intensity.value = Mathf.Lerp(-0.03f, -0.08f, flashIntensity);
            if (colorAdj != null)
            {
                colorAdj.saturation.value = flashIsParry ? -18f : -6f;
                colorAdj.contrast.value = flashIsParry ? 14f : 7f;
            }
            impactVolume.weight = flashIntensity;
        }

        void Update()
        {
            if (impactVolume == null) return;

            // 1. 瞬态打击/弹反脉冲优先
            if (flashRemaining > 0f)
            {
                flashRemaining -= Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(flashRemaining / Mathf.Max(0.01f, flashDuration));
                impactVolume.weight = flashIntensity * Mathf.Pow(norm, 1.6f);
                return;
            }

            // 2. 濒死危殆沉浸氛围（气血 < 28% 时克制冷峻去饱和 + 慢速心跳暗角，回血或进菜单/拍照立刻消退）
            if (cachedPlayerHealth == null && Time.unscaledTime >= nextPlayerFindAt)
            {
                nextPlayerFindAt = Time.unscaledTime + 1.2f;
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) cachedPlayerHealth = tc.GetComponent<Damageable>();
            }

            bool inCrisis = cachedPlayerHealth != null && cachedPlayerHealth.IsAlive
                         && cachedPlayerHealth.HealthPercent < 0.28f
                         && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen;
            float targetCrisis = inCrisis ? Mathf.InverseLerp(0.28f, 0.06f, cachedPlayerHealth.HealthPercent) : 0f;
            lowHpWeight = Mathf.MoveTowards(lowHpWeight, targetCrisis, Time.unscaledDeltaTime * (inCrisis ? 2.4f : 3.5f));

            if (lowHpWeight > 0.01f)
            {
                float heartPulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 5.2f);
                if (chroma != null) chroma.intensity.value = 0.03f * lowHpWeight;
                if (lens != null) lens.intensity.value = 0f;
                if (vignette != null) vignette.intensity.value = Mathf.Lerp(0.22f, 0.42f, lowHpWeight * heartPulse);
                if (colorAdj != null)
                {
                    colorAdj.saturation.value = -24f * lowHpWeight;
                    colorAdj.contrast.value = 6f * lowHpWeight;
                }
                impactVolume.weight = lowHpWeight * 0.72f * heartPulse;
            }
            else if (impactVolume.weight > 0.001f)
            {
                impactVolume.weight = 0f;
            }
        }
    }
}
