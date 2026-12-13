using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V78 AAA Real-Time 24-Hour Day/Night & Time-of-Day Scenic Controller for Nine Heaven Outdoor Realms (Act 2 & Act 3):
    /// - Drives continuous 24h solar & lunar orbital lighting, volumetric raymarched clouds, sea-of-clouds tinting,
    ///   twinkling starry night sky + carved full moon, wet puddle reflection calibration, atmospheric scattering,
    ///   and automatic warm amber lantern/brazier/palace-window illumination at dusk & night!
    /// - Zero-conflict hotkeys (V79 audited against SettingsUI/PhotoMode/CloudSomersault):
    ///     [F10] or click top-center pill : Toggle sleek Eastern Ink-Wash Time-of-Day panel (slider + 5 presets + speed control)
    ///     [F5]                           : One-key scenic cycle (晨曦 Dawn -> 清昼 Day -> 暮金 Sunset -> 月夜 Night -> 自动流转)
    ///     [-] / [=]                      : Hold or tap to scrub time smoothly backward / forward live!
    /// - Strictly isolated in Zaomeng.Realms (zero conflict with Session A/B/C/D/E & Act 1 Underworld eternal cavern).
    /// </summary>
    public sealed class NineHeavenTimeOfDayController : MonoBehaviour
    {
        public static NineHeavenTimeOfDayController Instance { get; private set; }
        /// <summary>Current night practical-light multiplier (1.0 day .. ~3.85 night) so flickering braziers cooperate instead of fighting ToD!</summary>
        public static float ActivePracticalLightMultiplier { get; private set; } = 1.0f;

        [Header("Time-of-Day State")]
        [Range(0f, 24f)] public float timeOfDayHours = 10.5f;
        public bool enableDayNightFlow = true;
        [Tooltip("Real seconds for one full 24-hour cycle at 1x speed (default 1080s = 18 min).")]
        public float dayLengthSeconds = 1080f;
        public float timeSpeedMultiplier = 1.0f;
        public bool useCuratedDefault = false;

        [Header("Scene References (Auto-Resolved if Empty)")]
        public Light keyDirectionalLight;
        public Volume globalVolume;
        public NineHeavenURPRealmController realmController;

        [Header("HUD Visibility")]
        public bool showTopShichenBadge = true;

        // Global Shader Property IDs (zero GC, shared across PanoramaSky, SoftCloudSea, VolumetricCloudWisp, RealistPBR)
        static readonly int IdTodActive         = Shader.PropertyToID("_NH_TOD_Active");
        static readonly int IdTodNightAmount    = Shader.PropertyToID("_NH_TOD_NightAmount");
        static readonly int IdTodStarStrength   = Shader.PropertyToID("_NH_TOD_StarStrength");
        static readonly int IdTodSunVis         = Shader.PropertyToID("_NH_TOD_SunVis");
        static readonly int IdTodZenith         = Shader.PropertyToID("_NH_TOD_Zenith");
        static readonly int IdTodMid            = Shader.PropertyToID("_NH_TOD_Mid");
        static readonly int IdTodHorizon        = Shader.PropertyToID("_NH_TOD_Horizon");
        static readonly int IdTodLowerMist      = Shader.PropertyToID("_NH_TOD_LowerMist");
        static readonly int IdTodCloudLit       = Shader.PropertyToID("_NH_TOD_CloudLit");
        static readonly int IdTodCloudDark      = Shader.PropertyToID("_NH_TOD_CloudDark");
        static readonly int IdTodSunCol         = Shader.PropertyToID("_NH_TOD_SunCol");
        static readonly int IdTodSunDir         = Shader.PropertyToID("_NH_TOD_SunDir");
        static readonly int IdTodMoonDir        = Shader.PropertyToID("_NH_TOD_MoonDir");
        static readonly int IdTodMoonCol        = Shader.PropertyToID("_NH_TOD_MoonCol");
        static readonly int IdTodCloudSeaCrest  = Shader.PropertyToID("_NH_TOD_CloudSeaCrest");
        static readonly int IdTodCloudSeaShadow = Shader.PropertyToID("_NH_TOD_CloudSeaShadow");
        static readonly int IdTodSkyReflTint    = Shader.PropertyToID("_NH_TOD_SkyReflTint");
        static readonly int IdEmissionColor     = Shader.PropertyToID("_EmissionColor");

        struct TodKeyframe
        {
            public float hour;
            public Color zenith, mid, horizon, lowerMist;
            public Color cloudLit, cloudDark;
            public Color cloudSeaCrest, cloudSeaShadow;
            public Color sunCol, moonCol;
            public Color keyLightCol;
            public float keyLightIntensity;
            public float keyShadowStrength;
            public Color ambSky, ambEq, ambGnd;
            public Color fogCol, aerialCol, aerialWarm, heightFogCol;
            public float aerialMax, sunScatter, heightFogMax, godRay, cloudShadow;
            public float starStrength, nightAmount, lanternBoost, reflIntensity, postExposure;
            public Color skyReflTint;
        }

        // 9 curated artistic + physically grounded 24h keyframes tuned for ACES Filmic URP 14
        static readonly TodKeyframe[] Keyframes =
        {
            // 00:00 深夜 (True Linear-HDR Velvet Starry Moonlit Night -> glittering stars, silver moonlight, glowing amber lanterns!)
            new TodKeyframe
            {
                hour = 0.0f,
                zenith = new Color(0.0025f, 0.0060f, 0.0190f), mid = new Color(0.0065f, 0.0145f, 0.0420f),
                horizon = new Color(0.0160f, 0.0320f, 0.0720f), lowerMist = new Color(0.0100f, 0.0200f, 0.0480f),
                cloudLit = new Color(0.062f, 0.094f, 0.160f), cloudDark = new Color(0.008f, 0.014f, 0.032f),
                cloudSeaCrest = new Color(0.070f, 0.105f, 0.175f), cloudSeaShadow = new Color(0.012f, 0.022f, 0.050f),
                sunCol = new Color(0.95f, 0.55f, 0.25f), moonCol = new Color(0.88f, 0.94f, 1.06f),
                keyLightCol = new Color(0.46f, 0.68f, 1.00f), keyLightIntensity = 0.68f, keyShadowStrength = 0.62f,
                ambSky = new Color(0.028f, 0.048f, 0.096f), ambEq = new Color(0.018f, 0.028f, 0.056f), ambGnd = new Color(0.008f, 0.012f, 0.024f),
                fogCol = new Color(0.012f, 0.024f, 0.054f), aerialCol = new Color(0.014f, 0.028f, 0.062f),
                aerialWarm = new Color(0.052f, 0.084f, 0.155f), heightFogCol = new Color(0.016f, 0.032f, 0.068f),
                aerialMax = 0.18f, sunScatter = 0.08f, heightFogMax = 0.20f, godRay = 0.04f, cloudShadow = 0.16f,
                starStrength = 1.00f, nightAmount = 1.00f, lanternBoost = 3.85f, reflIntensity = 0.22f, postExposure = -0.32f,
                skyReflTint = new Color(0.14f, 0.22f, 0.40f)
            },
            // 04:45 拂晓 (Indigo-Rose Pre-Dawn)
            new TodKeyframe
            {
                hour = 4.75f,
                zenith = new Color(0.014f, 0.028f, 0.082f), mid = new Color(0.080f, 0.085f, 0.180f),
                horizon = new Color(0.36f, 0.20f, 0.22f), lowerMist = new Color(0.14f, 0.12f, 0.19f),
                cloudLit = new Color(0.42f, 0.28f, 0.34f), cloudDark = new Color(0.045f, 0.052f, 0.110f),
                cloudSeaCrest = new Color(0.42f, 0.32f, 0.38f), cloudSeaShadow = new Color(0.075f, 0.088f, 0.165f),
                sunCol = new Color(1.04f, 0.62f, 0.38f), moonCol = new Color(0.84f, 0.90f, 1.02f),
                keyLightCol = new Color(0.68f, 0.68f, 0.92f), keyLightIntensity = 0.82f, keyShadowStrength = 0.56f,
                ambSky = new Color(0.10f, 0.12f, 0.22f), ambEq = new Color(0.11f, 0.09f, 0.14f), ambGnd = new Color(0.045f, 0.040f, 0.062f),
                fogCol = new Color(0.16f, 0.13f, 0.20f), aerialCol = new Color(0.14f, 0.13f, 0.22f),
                aerialWarm = new Color(0.46f, 0.26f, 0.28f), heightFogCol = new Color(0.18f, 0.15f, 0.22f),
                aerialMax = 0.22f, sunScatter = 0.22f, heightFogMax = 0.24f, godRay = 0.14f, cloudShadow = 0.22f,
                starStrength = 0.55f, nightAmount = 0.68f, lanternBoost = 2.75f, reflIntensity = 0.42f, postExposure = -0.14f,
                skyReflTint = new Color(0.38f, 0.32f, 0.46f)
            },
            // 06:15 晨曦 (Golden-Rose Sunrise)
            new TodKeyframe
            {
                hour = 6.25f,
                zenith = new Color(0.14f, 0.28f, 0.58f), mid = new Color(0.52f, 0.54f, 0.72f),
                horizon = new Color(0.98f, 0.68f, 0.46f), lowerMist = new Color(0.76f, 0.64f, 0.58f),
                cloudLit = new Color(1.08f, 0.82f, 0.60f), cloudDark = new Color(0.34f, 0.35f, 0.48f),
                cloudSeaCrest = new Color(1.04f, 0.85f, 0.70f), cloudSeaShadow = new Color(0.44f, 0.46f, 0.60f),
                sunCol = new Color(1.18f, 0.82f, 0.50f), moonCol = new Color(0.78f, 0.86f, 0.98f),
                keyLightCol = new Color(1.00f, 0.78f, 0.54f), keyLightIntensity = 2.48f, keyShadowStrength = 0.68f,
                ambSky = new Color(0.44f, 0.48f, 0.60f), ambEq = new Color(0.44f, 0.38f, 0.35f), ambGnd = new Color(0.20f, 0.17f, 0.16f),
                fogCol = new Color(0.80f, 0.70f, 0.64f), aerialCol = new Color(0.66f, 0.68f, 0.76f),
                aerialWarm = new Color(1.02f, 0.80f, 0.56f), heightFogCol = new Color(0.86f, 0.74f, 0.66f),
                aerialMax = 0.28f, sunScatter = 0.52f, heightFogMax = 0.30f, godRay = 0.46f, cloudShadow = 0.34f,
                starStrength = 0.04f, nightAmount = 0.10f, lanternBoost = 1.48f, reflIntensity = 0.86f, postExposure = 0.02f,
                skyReflTint = new Color(0.96f, 0.82f, 0.70f)
            },
            // 09:00 朝日 (Fresh Crisp Mountain Morning)
            new TodKeyframe
            {
                hour = 9.0f,
                zenith = new Color(0.14f, 0.35f, 0.70f), mid = new Color(0.46f, 0.67f, 0.89f),
                horizon = new Color(0.82f, 0.88f, 0.94f), lowerMist = new Color(0.76f, 0.82f, 0.88f),
                cloudLit = new Color(1.06f, 1.02f, 0.96f), cloudDark = new Color(0.36f, 0.44f, 0.56f),
                cloudSeaCrest = new Color(0.98f, 0.98f, 0.98f), cloudSeaShadow = new Color(0.54f, 0.64f, 0.76f),
                sunCol = new Color(1.20f, 1.06f, 0.86f), moonCol = new Color(0.75f, 0.85f, 0.98f),
                keyLightCol = new Color(1.00f, 0.95f, 0.86f), keyLightIntensity = 2.75f, keyShadowStrength = 0.68f,
                ambSky = new Color(0.48f, 0.58f, 0.72f), ambEq = new Color(0.40f, 0.42f, 0.42f), ambGnd = new Color(0.21f, 0.20f, 0.18f),
                fogCol = new Color(0.78f, 0.84f, 0.90f), aerialCol = new Color(0.72f, 0.80f, 0.88f),
                aerialWarm = new Color(0.96f, 0.94f, 0.88f), heightFogCol = new Color(0.84f, 0.88f, 0.94f),
                aerialMax = 0.27f, sunScatter = 0.44f, heightFogMax = 0.29f, godRay = 0.36f, cloudShadow = 0.38f,
                starStrength = 0.00f, nightAmount = 0.00f, lanternBoost = 1.00f, reflIntensity = 1.00f, postExposure = 0.00f,
                skyReflTint = new Color(1.00f, 1.00f, 1.00f)
            },
            // 12:00 清昼 (Clear High Alpine Noon)
            new TodKeyframe
            {
                hour = 12.0f,
                zenith = new Color(0.12f, 0.32f, 0.68f), mid = new Color(0.44f, 0.66f, 0.88f),
                horizon = new Color(0.84f, 0.90f, 0.95f), lowerMist = new Color(0.78f, 0.84f, 0.90f),
                cloudLit = new Color(1.06f, 1.04f, 1.00f), cloudDark = new Color(0.36f, 0.45f, 0.58f),
                cloudSeaCrest = new Color(0.98f, 0.99f, 1.00f), cloudSeaShadow = new Color(0.54f, 0.64f, 0.76f),
                sunCol = new Color(1.22f, 1.12f, 0.96f), moonCol = new Color(0.75f, 0.85f, 0.98f),
                keyLightCol = new Color(1.00f, 0.97f, 0.92f), keyLightIntensity = 2.82f, keyShadowStrength = 0.66f,
                ambSky = new Color(0.50f, 0.60f, 0.74f), ambEq = new Color(0.42f, 0.44f, 0.44f), ambGnd = new Color(0.22f, 0.21f, 0.19f),
                fogCol = new Color(0.80f, 0.86f, 0.92f), aerialCol = new Color(0.74f, 0.82f, 0.90f),
                aerialWarm = new Color(0.96f, 0.95f, 0.92f), heightFogCol = new Color(0.86f, 0.90f, 0.95f),
                aerialMax = 0.26f, sunScatter = 0.40f, heightFogMax = 0.28f, godRay = 0.32f, cloudShadow = 0.38f,
                starStrength = 0.00f, nightAmount = 0.00f, lanternBoost = 0.92f, reflIntensity = 1.00f, postExposure = -0.02f,
                skyReflTint = new Color(1.00f, 1.00f, 1.00f)
            },
            // 15:30 暖阳 (Warm Golden Afternoon)
            new TodKeyframe
            {
                hour = 15.5f,
                zenith = new Color(0.14f, 0.30f, 0.62f), mid = new Color(0.50f, 0.60f, 0.78f),
                horizon = new Color(0.92f, 0.82f, 0.68f), lowerMist = new Color(0.80f, 0.74f, 0.66f),
                cloudLit = new Color(1.08f, 0.96f, 0.80f), cloudDark = new Color(0.36f, 0.40f, 0.52f),
                cloudSeaCrest = new Color(1.02f, 0.92f, 0.80f), cloudSeaShadow = new Color(0.50f, 0.54f, 0.66f),
                sunCol = new Color(1.22f, 0.96f, 0.66f), moonCol = new Color(0.78f, 0.86f, 0.98f),
                keyLightCol = new Color(1.00f, 0.89f, 0.72f), keyLightIntensity = 2.74f, keyShadowStrength = 0.70f,
                ambSky = new Color(0.46f, 0.52f, 0.64f), ambEq = new Color(0.44f, 0.40f, 0.36f), ambGnd = new Color(0.22f, 0.19f, 0.16f),
                fogCol = new Color(0.82f, 0.76f, 0.68f), aerialCol = new Color(0.70f, 0.72f, 0.78f),
                aerialWarm = new Color(1.00f, 0.88f, 0.68f), heightFogCol = new Color(0.86f, 0.80f, 0.72f),
                aerialMax = 0.28f, sunScatter = 0.50f, heightFogMax = 0.29f, godRay = 0.44f, cloudShadow = 0.38f,
                starStrength = 0.00f, nightAmount = 0.00f, lanternBoost = 1.15f, reflIntensity = 0.96f, postExposure = 0.00f,
                skyReflTint = new Color(1.02f, 0.92f, 0.80f)
            },
            // 17:45 暮金 (Imperial Molten-Gold Sunset)
            new TodKeyframe
            {
                hour = 17.75f,
                zenith = new Color(0.10f, 0.17f, 0.38f), mid = new Color(0.62f, 0.36f, 0.36f),
                horizon = new Color(1.04f, 0.54f, 0.24f), lowerMist = new Color(0.76f, 0.44f, 0.30f),
                cloudLit = new Color(1.16f, 0.64f, 0.32f), cloudDark = new Color(0.26f, 0.21f, 0.34f),
                cloudSeaCrest = new Color(1.08f, 0.66f, 0.38f), cloudSeaShadow = new Color(0.34f, 0.26f, 0.40f),
                sunCol = new Color(1.28f, 0.66f, 0.28f), moonCol = new Color(0.82f, 0.90f, 1.02f),
                keyLightCol = new Color(1.00f, 0.62f, 0.30f), keyLightIntensity = 2.68f, keyShadowStrength = 0.74f,
                ambSky = new Color(0.36f, 0.30f, 0.42f), ambEq = new Color(0.48f, 0.30f, 0.24f), ambGnd = new Color(0.20f, 0.14f, 0.12f),
                fogCol = new Color(0.76f, 0.48f, 0.36f), aerialCol = new Color(0.58f, 0.44f, 0.48f),
                aerialWarm = new Color(1.06f, 0.66f, 0.32f), heightFogCol = new Color(0.82f, 0.54f, 0.38f),
                aerialMax = 0.30f, sunScatter = 0.62f, heightFogMax = 0.30f, godRay = 0.56f, cloudShadow = 0.34f,
                starStrength = 0.08f, nightAmount = 0.20f, lanternBoost = 1.90f, reflIntensity = 0.78f, postExposure = 0.04f,
                skyReflTint = new Color(1.04f, 0.70f, 0.44f)
            },
            // 19:15 幽暮 (Blue Hour Mythic Twilight)
            new TodKeyframe
            {
                hour = 19.25f,
                zenith = new Color(0.008f, 0.018f, 0.058f), mid = new Color(0.036f, 0.050f, 0.125f),
                horizon = new Color(0.16f, 0.10f, 0.15f), lowerMist = new Color(0.065f, 0.060f, 0.115f),
                cloudLit = new Color(0.18f, 0.16f, 0.26f), cloudDark = new Color(0.025f, 0.032f, 0.072f),
                cloudSeaCrest = new Color(0.18f, 0.19f, 0.30f), cloudSeaShadow = new Color(0.040f, 0.054f, 0.110f),
                sunCol = new Color(0.95f, 0.46f, 0.24f), moonCol = new Color(0.88f, 0.94f, 1.06f),
                keyLightCol = new Color(0.50f, 0.66f, 0.98f), keyLightIntensity = 0.72f, keyShadowStrength = 0.58f,
                ambSky = new Color(0.065f, 0.088f, 0.165f), ambEq = new Color(0.058f, 0.060f, 0.105f), ambGnd = new Color(0.024f, 0.026f, 0.044f),
                fogCol = new Color(0.062f, 0.072f, 0.130f), aerialCol = new Color(0.060f, 0.082f, 0.145f),
                aerialWarm = new Color(0.22f, 0.16f, 0.24f), heightFogCol = new Color(0.075f, 0.088f, 0.155f),
                aerialMax = 0.20f, sunScatter = 0.14f, heightFogMax = 0.22f, godRay = 0.08f, cloudShadow = 0.18f,
                starStrength = 0.78f, nightAmount = 0.82f, lanternBoost = 3.25f, reflIntensity = 0.32f, postExposure = -0.22f,
                skyReflTint = new Color(0.24f, 0.30f, 0.48f)
            },
            // 22:00 月夜 (Peak Velvet Starry Moonlit Night)
            new TodKeyframe
            {
                hour = 22.0f,
                zenith = new Color(0.0025f, 0.0060f, 0.0190f), mid = new Color(0.0065f, 0.0145f, 0.0420f),
                horizon = new Color(0.0160f, 0.0320f, 0.0720f), lowerMist = new Color(0.0100f, 0.0200f, 0.0480f),
                cloudLit = new Color(0.062f, 0.094f, 0.160f), cloudDark = new Color(0.008f, 0.014f, 0.032f),
                cloudSeaCrest = new Color(0.070f, 0.105f, 0.175f), cloudSeaShadow = new Color(0.012f, 0.022f, 0.050f),
                sunCol = new Color(0.95f, 0.55f, 0.25f), moonCol = new Color(0.88f, 0.94f, 1.06f),
                keyLightCol = new Color(0.46f, 0.68f, 1.00f), keyLightIntensity = 0.68f, keyShadowStrength = 0.62f,
                ambSky = new Color(0.028f, 0.048f, 0.096f), ambEq = new Color(0.018f, 0.028f, 0.056f), ambGnd = new Color(0.008f, 0.012f, 0.024f),
                fogCol = new Color(0.012f, 0.024f, 0.054f), aerialCol = new Color(0.014f, 0.028f, 0.062f),
                aerialWarm = new Color(0.052f, 0.084f, 0.155f), heightFogCol = new Color(0.016f, 0.032f, 0.068f),
                aerialMax = 0.18f, sunScatter = 0.08f, heightFogMax = 0.20f, godRay = 0.04f, cloudShadow = 0.16f,
                starStrength = 1.00f, nightAmount = 1.00f, lanternBoost = 3.85f, reflIntensity = 0.22f, postExposure = -0.32f,
                skyReflTint = new Color(0.14f, 0.22f, 0.40f)
            },
            // 24:00 Wrap -> identical to 00:00
            new TodKeyframe
            {
                hour = 24.0f,
                zenith = new Color(0.0025f, 0.0060f, 0.0190f), mid = new Color(0.0065f, 0.0145f, 0.0420f),
                horizon = new Color(0.0160f, 0.0320f, 0.0720f), lowerMist = new Color(0.0100f, 0.0200f, 0.0480f),
                cloudLit = new Color(0.062f, 0.094f, 0.160f), cloudDark = new Color(0.008f, 0.014f, 0.032f),
                cloudSeaCrest = new Color(0.070f, 0.105f, 0.175f), cloudSeaShadow = new Color(0.012f, 0.022f, 0.050f),
                sunCol = new Color(0.95f, 0.55f, 0.25f), moonCol = new Color(0.88f, 0.94f, 1.06f),
                keyLightCol = new Color(0.46f, 0.68f, 1.00f), keyLightIntensity = 0.68f, keyShadowStrength = 0.62f,
                ambSky = new Color(0.028f, 0.048f, 0.096f), ambEq = new Color(0.018f, 0.028f, 0.056f), ambGnd = new Color(0.008f, 0.012f, 0.024f),
                fogCol = new Color(0.012f, 0.024f, 0.054f), aerialCol = new Color(0.014f, 0.028f, 0.062f),
                aerialWarm = new Color(0.052f, 0.084f, 0.155f), heightFogCol = new Color(0.016f, 0.032f, 0.068f),
                aerialMax = 0.18f, sunScatter = 0.08f, heightFogMax = 0.20f, godRay = 0.04f, cloudShadow = 0.16f,
                starStrength = 1.00f, nightAmount = 1.00f, lanternBoost = 3.85f, reflIntensity = 0.22f, postExposure = -0.32f,
                skyReflTint = new Color(0.14f, 0.22f, 0.40f)
            }
        };

        struct PracticalLightRec
        {
            public Light light;
            public float baseIntensity;
            public float baseRange;
        }

        struct EmissiveMatRec
        {
            public Material mat;
            public Color baseEmission;
        }

        // Captured original scene baseline so "重天默认" restores Act 2 / Act 3 100% cleanly!
        bool _capturedDefaults;
        Color _defSunCol, _defAmbSky, _defAmbEq, _defAmbGnd, _defFogCol;
        float _defSunInt, _defSunShad, _defReflInt, _defPostExp;
        Quaternion _defSunRot;

        readonly List<PracticalLightRec> _practicalLights = new List<PracticalLightRec>();
        readonly List<EmissiveMatRec> _emissiveMats = new List<EmissiveMatRec>();
        bool _userPinnedTime;

        // UI State (0-GC cached GUIStyles & textures)
        bool _panelOpen;
        int _cycleStep = -1;
        string _toastText = "";
        float _toastUntil;
        CursorLockMode _prevLock;
        bool _prevVisible;

        Texture2D _texBg, _texBorder, _texBtn, _texBtnActive, _texSliderBg, _texThumb;
        GUIStyle _stBadge, _stPanel, _stTitle, _stTimeBig, _stLabel, _stBtn, _stBtnActive, _stToast;
        bool _uiInit;

        static readonly float[] TierSuggestedHours = { 9.5f, 17.85f, 13.0f, 16.5f, 6.30f, 17.30f, 17.75f };

        void Awake()
        {
            Instance = this;
            ResolveReferences();
            CaptureSceneDefaultsAndPracticalLights();
        }

        void OnEnable()
        {
            if (realmController != null)
                realmController.OnTierProfileApplied += HandleTierProfileApplied;
            if (Application.isPlaying)
                InkGoldUI.RegisterModal("NineHeaven_TimeOfDay", () => _panelOpen, () => false, () => SetPanelOpen(false), escPriority: 85);
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (!useCuratedDefault)
                ApplyTimeImmediate(timeOfDayHours);
            else
                ResetGlobalShaderUniforms();
        }

        void OnDisable()
        {
            if (realmController != null)
                realmController.OnTierProfileApplied -= HandleTierProfileApplied;
            InkGoldUI.UnregisterModal("NineHeaven_TimeOfDay");
            if (_panelOpen) SetPanelOpen(false);
            RestorePracticalLightsAndEmissives();
            ResetGlobalShaderUniforms();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal("NineHeaven_TimeOfDay");
            RestorePracticalLightsAndEmissives();
            ResetGlobalShaderUniforms();
            DestroyTex(ref _texBg); DestroyTex(ref _texBorder); DestroyTex(ref _texBtn);
            DestroyTex(ref _texBtnActive); DestroyTex(ref _texSliderBg); DestroyTex(ref _texThumb);
        }

        static void DestroyTex(ref Texture2D t)
        {
            if (t != null) { Destroy(t); t = null; }
        }

        public static void ResetGlobalShaderUniforms()
        {
            ActivePracticalLightMultiplier = 1.0f;
            Shader.SetGlobalFloat(IdTodActive, 0f);
            Shader.SetGlobalFloat(IdTodNightAmount, 0f);
            Shader.SetGlobalFloat(IdTodStarStrength, 0f);
            Shader.SetGlobalFloat(IdTodSunVis, 1f);
            Shader.SetGlobalColor(IdTodSkyReflTint, Color.white);
            RenderSettings.reflectionIntensity = 1.0f;
        }

        void ResolveReferences()
        {
            if (realmController == null)
                realmController = FindObjectOfType<NineHeavenURPRealmController>(true);
            if (keyDirectionalLight == null && realmController != null && realmController.keySun != null)
                keyDirectionalLight = realmController.keySun;
            if (keyDirectionalLight == null)
            {
                foreach (var l in FindObjectsOfType<Light>(true))
                {
                    if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                    {
                        keyDirectionalLight = l;
                        break;
                    }
                }
            }
            if (globalVolume == null && realmController != null && realmController.globalVolume != null)
                globalVolume = realmController.globalVolume;
            if (globalVolume == null)
            {
                foreach (var v in FindObjectsOfType<Volume>(true))
                {
                    if (v != null && v.isGlobal && v.gameObject.activeInHierarchy)
                    {
                        globalVolume = v;
                        break;
                    }
                }
            }
        }

        void CaptureSceneDefaultsAndPracticalLights()
        {
            if (!_capturedDefaults)
            {
                _capturedDefaults = true;
                _defAmbSky = RenderSettings.ambientSkyColor;
                _defAmbEq  = RenderSettings.ambientEquatorColor;
                _defAmbGnd = RenderSettings.ambientGroundColor;
                _defFogCol = RenderSettings.fogColor;
                _defReflInt = RenderSettings.reflectionIntensity;
                if (keyDirectionalLight != null)
                {
                    _defSunCol  = keyDirectionalLight.color;
                    _defSunInt  = keyDirectionalLight.intensity;
                    _defSunShad = keyDirectionalLight.shadowStrength;
                    _defSunRot  = keyDirectionalLight.transform.rotation;
                }
                if (globalVolume != null && globalVolume.sharedProfile != null &&
                    globalVolume.sharedProfile.TryGet<ColorAdjustments>(out var ca))
                {
                    _defPostExp = ca.postExposure.value;
                }
            }

            _practicalLights.Clear();
            foreach (var l in FindObjectsOfType<Light>(true))
            {
                if (l == null || l.type == LightType.Directional) continue;
                string ln = l.name.ToLowerInvariant();
                if (ln.Contains("beacon") || ln.Contains("lantern") || ln.Contains("lamp") || ln.Contains("warm") ||
                    ln.Contains("brazier") || ln.Contains("fire") || ln.Contains("arch") || ln.Contains("accent") ||
                    ln.Contains("pool") || ln.Contains("glow"))
                {
                    _practicalLights.Add(new PracticalLightRec
                    {
                        light = l,
                        baseIntensity = l.intensity,
                        baseRange = l.range
                    });
                }
            }

            _emissiveMats.Clear();
            var seen = new HashSet<Material>();
            foreach (var r in FindObjectsOfType<Renderer>(true))
            {
                if (r == null) continue;
                var mats = Application.isPlaying ? r.sharedMaterials : r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !seen.Add(m)) continue;
                    string mn = m.name.ToLowerInvariant();
                    if ((mn.Contains("lantern") || mn.Contains("lamp") || mn.Contains("window") || mn.Contains("core") || mn.Contains("paper")) &&
                        m.HasProperty(IdEmissionColor))
                    {
                        Color ec = m.GetColor(IdEmissionColor);
                        if (ec.maxColorComponent > 0.02f)
                            _emissiveMats.Add(new EmissiveMatRec { mat = m, baseEmission = ec });
                    }
                }
            }
        }

        void RestorePracticalLightsAndEmissives()
        {
            for (int i = 0; i < _practicalLights.Count; i++)
            {
                var r = _practicalLights[i];
                if (r.light != null) { r.light.intensity = r.baseIntensity; r.light.range = r.baseRange; }
            }
            for (int i = 0; i < _emissiveMats.Count; i++)
            {
                var e = _emissiveMats[i];
                if (e.mat != null) e.mat.SetColor(IdEmissionColor, e.baseEmission);
            }
        }

        void HandleTierProfileApplied(int tierIdx)
        {
            if (useCuratedDefault)
            {
                ResetGlobalShaderUniforms();
                return;
            }
            if (!_userPinnedTime && tierIdx >= 0 && tierIdx < TierSuggestedHours.Length)
                timeOfDayHours = TierSuggestedHours[tierIdx];
            ApplyTimeImmediate(timeOfDayHours);
        }

        bool IsHudOrInputBlocked()
        {
            if (MainMenu.IsOpen || HudImmersionCoordinator.ShouldHideAllHud) return true;
            if (!_panelOpen && InkGoldUI.IsAnyModalOpen) return true;
            return false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            if (_panelOpen && (MainMenu.IsOpen || HudImmersionCoordinator.ShouldHideAllHud))
                SetPanelOpen(false);

            // Conflict-free hotkeys: F10 (toggle panel), F5 (cycle 5 presets), -/= (live scrub)
            if (!IsHudOrInputBlocked())
            {
                if (Input.GetKeyDown(KeyCode.F10))
                    SetPanelOpen(!_panelOpen);

                if (Input.GetKeyDown(KeyCode.F5))
                    CycleScenicPreset();

                // Tap or hold '-' / '=' to scrub time smoothly in real-time
                bool subHeld = Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus);
                bool addHeld = Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus);
                if (subHeld || addHeld)
                {
                    useCuratedDefault = false;
                    _userPinnedTime = true;
                    float deltaH = (addHeld ? 1f : -1f) * Time.unscaledDeltaTime * 2.2f;
                    timeOfDayHours = Wrap24(timeOfDayHours + deltaH);
                    ApplyTimeImmediate(timeOfDayHours);
                    ShowToast($"{GetShichenAndPeriod(timeOfDayHours)}  {FormatHHMM(timeOfDayHours)}");
                }
            }

            // Continuous gentle natural day/night cycle
            if (!useCuratedDefault && enableDayNightFlow && timeSpeedMultiplier > 0.001f && dayLengthSeconds > 1f)
            {
                float hoursPerSec = (24f / dayLengthSeconds) * timeSpeedMultiplier;
                timeOfDayHours = Wrap24(timeOfDayHours + Time.deltaTime * hoursPerSec);
                ApplyTimeImmediate(timeOfDayHours);
            }
        }

        void SetPanelOpen(bool open)
        {
            if (_panelOpen == open) return;
            _panelOpen = open;
            if (open)
            {
                _prevLock = Cursor.lockState;
                _prevVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                InkGoldUI.SyncCursorState();
            }
            else
            {
                Cursor.lockState = _prevLock;
                Cursor.visible = _prevVisible;
                InkGoldUI.NotifyModalClosed(0.18f);
            }
        }

        void CycleScenicPreset()
        {
            _cycleStep = (_cycleStep + 1) % 5;
            switch (_cycleStep)
            {
                case 0: SetPresetHour(6.25f,  "晨曦 · 卯时 06:15"); break;
                case 1: SetPresetHour(11.50f, "清昼 · 午时 11:30"); break;
                case 2: SetPresetHour(17.75f, "暮金 · 酉时 17:45"); break;
                case 3: SetPresetHour(22.50f, "月夜 · 亥时 22:30"); break;
                case 4:
                    useCuratedDefault = false;
                    _userPinnedTime = false;
                    enableDayNightFlow = true;
                    timeSpeedMultiplier = 1.0f;
                    ApplyTimeImmediate(timeOfDayHours);
                    ShowToast("天时恢复自然昼夜流转 (1×)");
                    break;
            }
        }

        public void SetPresetHour(float hours, string toastLabel = null)
        {
            useCuratedDefault = false;
            _userPinnedTime = true;
            timeOfDayHours = Wrap24(hours);
            ApplyTimeImmediate(timeOfDayHours);
            if (!string.IsNullOrEmpty(toastLabel))
                ShowToast(toastLabel);
        }

        public void RestoreCuratedDefault()
        {
            useCuratedDefault = true;
            _userPinnedTime = false;
            RestorePracticalLightsAndEmissives();
            ResetGlobalShaderUniforms();

            if (realmController != null && realmController.ActiveProfileIndex >= 0)
            {
                realmController.ApplyProfileImmediate(realmController.ActiveProfileIndex);
            }
            else if (_capturedDefaults)
            {
                if (keyDirectionalLight != null)
                {
                    keyDirectionalLight.color = _defSunCol;
                    keyDirectionalLight.intensity = _defSunInt;
                    keyDirectionalLight.shadowStrength = _defSunShad;
                    keyDirectionalLight.transform.rotation = _defSunRot;
                }
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientSkyColor = _defAmbSky;
                RenderSettings.ambientEquatorColor = _defAmbEq;
                RenderSettings.ambientGroundColor = _defAmbGnd;
                RenderSettings.ambientProbe = BuildTrilightSH(_defAmbSky, _defAmbEq, _defAmbGnd);
                RenderSettings.fogColor = _defFogCol;
                RenderSettings.reflectionIntensity = _defReflInt;
                NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
                if (globalVolume != null && globalVolume.sharedProfile != null &&
                    globalVolume.sharedProfile.TryGet<ColorAdjustments>(out var ca))
                    ca.postExposure.Override(_defPostExp);
            }
            ShowToast("已恢复本重天默认天时");
        }

        void ShowToast(string msg)
        {
            _toastText = msg;
            _toastUntil = Time.unscaledTime + 2.6f;
        }

        /// <summary>
        /// Immediately evaluates and applies ALL 24-hour celestial, sky, volumetric cloud, sea-of-clouds,
        /// directional shadow, ambient SH, reflection probe, volumetric mist & night lantern parameters.
        /// Safe in both EditMode (for deterministic QA rendering) and PlayMode!
        /// </summary>
        public void ApplyTimeImmediate(float hours)
        {
            ResolveReferences();
            if (!_capturedDefaults) CaptureSceneDefaultsAndPracticalLights();

            float h = Wrap24(hours);
            timeOfDayHours = h;
            TodKeyframe k = SampleKeyframes(h);

            // 1. Compute physical Sun & Moon world directions (pointing FROM origin TOWARD celestial body!)
            // Scenic forward-hemisphere solar arc: rises East-Front (+62 deg) at 06:00, peaks high (+10 deg, 54 deg elev) at 12:00,
            // sets West-Front (-44 deg) at 18:00 so Dawn, Noon, Sunset AND Moonlit Night all frame gloriously over the cloud sea & palaces!
            float sunPhase = (h - 6.0f) / 12.0f * Mathf.PI;
            float sunElevRad = Mathf.Sin(sunPhase) * (54f * Mathf.Deg2Rad);
            float dayFrac = Mathf.Clamp01((h - 5.2f) / 13.6f);
            float sunAzimRad = Mathf.Lerp(64f, -46f, dayFrac) * Mathf.Deg2Rad;
            if (h < 5.2f) sunAzimRad = 64f * Mathf.Deg2Rad;
            else if (h > 18.8f) sunAzimRad = -46f * Mathf.Deg2Rad;

            Vector3 sunDir = new Vector3(
                Mathf.Cos(sunElevRad) * Mathf.Sin(sunAzimRad),
                Mathf.Sin(sunElevRad),
                Mathf.Cos(sunElevRad) * Mathf.Cos(sunAzimRad)).normalized;

            // Luminous Moon arcs cleanly across the forward night sky (+36 deg -> -24 deg, elev peaking ~26 deg right above palaces & peaks!)
            float nightFrac = Mathf.Clamp01(Wrap24(h - 18.0f) / 12.0f);
            float moonElevDeg = Mathf.Lerp(12f, 26f, Mathf.Sin(nightFrac * Mathf.PI));
            float moonAzimDeg = Mathf.Lerp(38f, -22f, nightFrac);
            float mEl = moonElevDeg * Mathf.Deg2Rad;
            float mAz = moonAzimDeg * Mathf.Deg2Rad;
            Vector3 moonDir = new Vector3(
                Mathf.Cos(mEl) * Mathf.Sin(mAz),
                Mathf.Sin(mEl),
                Mathf.Cos(mEl) * Mathf.Cos(mAz)).normalized;

            float sunVis = Mathf.SmoothStep(-0.08f, 0.14f, sunDir.y);

            // 2. Drive Main Shadow-Casting Directional Light (smooth zero-pop handoff from Sun to Moon around dusk/dawn!)
            if (keyDirectionalLight != null)
            {
                bool useMoonAsKey = sunDir.y < 0.04f;
                Vector3 lightDirToBody = useMoonAsKey ? moonDir : sunDir;
                // Keep grazing elevation >= 9 deg so long shadows never stretch to infinity or clip artifacts
                if (lightDirToBody.y < 0.16f)
                {
                    lightDirToBody.y = 0.16f;
                    lightDirToBody.Normalize();
                }
                // Crossfade intensity smoothly across the horizon handoff window (sunDir.y in [-0.02..+0.09])
                float handoffDip = 1.0f - 0.35f * Mathf.Exp(-Mathf.Pow((sunDir.y - 0.04f) / 0.045f, 2f));
                keyDirectionalLight.transform.rotation = Quaternion.LookRotation(-lightDirToBody, Vector3.up);
                keyDirectionalLight.color = k.keyLightCol;
                keyDirectionalLight.intensity = k.keyLightIntensity * handoffDip;
                keyDirectionalLight.shadowStrength = k.keyShadowStrength;
            }

            // 3. Upload Global Shader Uniforms (Sky + 3D Clouds + Moon + Stars + Cloud Sea + Puddle Reflections)
            Shader.SetGlobalFloat(IdTodActive, 1.0f);
            Shader.SetGlobalFloat(IdTodNightAmount, k.nightAmount);
            Shader.SetGlobalFloat(IdTodStarStrength, k.starStrength);
            Shader.SetGlobalFloat(IdTodSunVis, sunVis);
            Shader.SetGlobalColor(IdTodZenith, k.zenith);
            Shader.SetGlobalColor(IdTodMid, k.mid);
            Shader.SetGlobalColor(IdTodHorizon, k.horizon);
            Shader.SetGlobalColor(IdTodLowerMist, k.lowerMist);
            Shader.SetGlobalColor(IdTodCloudLit, k.cloudLit);
            Shader.SetGlobalColor(IdTodCloudDark, k.cloudDark);
            Shader.SetGlobalColor(IdTodSunCol, k.sunCol);
            Shader.SetGlobalVector(IdTodSunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            Shader.SetGlobalVector(IdTodMoonDir, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            Shader.SetGlobalColor(IdTodMoonCol, k.moonCol);
            Shader.SetGlobalColor(IdTodCloudSeaCrest, k.cloudSeaCrest);
            Shader.SetGlobalColor(IdTodCloudSeaShadow, k.cloudSeaShadow);
            Shader.SetGlobalColor(IdTodSkyReflTint, k.skyReflTint);

            // 4. Instant Zero-Stutter GPU Ambient SH, Fog & Reflection Intensity
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientSkyColor = k.ambSky;
            RenderSettings.ambientEquatorColor = k.ambEq;
            RenderSettings.ambientGroundColor = k.ambGnd;
            RenderSettings.ambientProbe = BuildTrilightSH(k.ambSky, k.ambEq, k.ambGnd);
            RenderSettings.fog = true;
            RenderSettings.fogColor = k.fogCol;
            RenderSettings.reflectionIntensity = k.reflIntensity;

            // 5. Volumetric Atmosphere Feature (Rayleigh/Mie scatter, God Rays & Valley Mist)
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialColor = k.aerialCol;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialWarmColor = k.aerialWarm;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialStart = 58f;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialRange = 235f;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = k.aerialMax;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = k.sunScatter;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogColor = k.heightFogCol;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = k.heightFogMax;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogDensity = 0.0064f;
            NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.72f;
            NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = k.cloudShadow;
            NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = k.godRay;
            NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0f;

            // 6. Subtle Global Volume Exposure Balance (clones instance in PlayMode so disk VolumeProfile asset stays clean!)
            if (globalVolume != null)
            {
                var prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
                if (prof != null && prof.TryGet<ColorAdjustments>(out var ca))
                    ca.postExposure.Override(k.postExposure);
            }

            // 7. Automatic Warm Lantern, Pavilion Lamp, Brazier & Palace Window Night Bloom!
            ActivePracticalLightMultiplier = k.lanternBoost;
            float rangeScale = Mathf.Lerp(1.0f, 1.24f, k.nightAmount);
            for (int i = 0; i < _practicalLights.Count; i++)
            {
                var r = _practicalLights[i];
                if (r.light == null) continue;
                r.light.intensity = r.baseIntensity * k.lanternBoost;
                r.light.range = r.baseRange * rangeScale;
            }
            float emissiveBoost = Mathf.Lerp(1.0f, 4.20f, Mathf.SmoothStep(0.05f, 0.85f, k.nightAmount));
            for (int i = 0; i < _emissiveMats.Count; i++)
            {
                var e = _emissiveMats[i];
                if (e.mat != null) e.mat.SetColor(IdEmissionColor, e.baseEmission * emissiveBoost);
            }
        }

        static TodKeyframe SampleKeyframes(float h)
        {
            for (int i = 0; i < Keyframes.Length - 1; i++)
            {
                if (h >= Keyframes[i].hour && h <= Keyframes[i + 1].hour)
                {
                    float span = Mathf.Max(0.0001f, Keyframes[i + 1].hour - Keyframes[i].hour);
                    float t = Mathf.SmoothStep(0f, 1f, (h - Keyframes[i].hour) / span);
                    return LerpKF(Keyframes[i], Keyframes[i + 1], t);
                }
            }
            return Keyframes[0];
        }

        static TodKeyframe LerpKF(TodKeyframe a, TodKeyframe b, float t)
        {
            return new TodKeyframe
            {
                hour = Mathf.Lerp(a.hour, b.hour, t),
                zenith = Color.Lerp(a.zenith, b.zenith, t),
                mid = Color.Lerp(a.mid, b.mid, t),
                horizon = Color.Lerp(a.horizon, b.horizon, t),
                lowerMist = Color.Lerp(a.lowerMist, b.lowerMist, t),
                cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t),
                cloudDark = Color.Lerp(a.cloudDark, b.cloudDark, t),
                cloudSeaCrest = Color.Lerp(a.cloudSeaCrest, b.cloudSeaCrest, t),
                cloudSeaShadow = Color.Lerp(a.cloudSeaShadow, b.cloudSeaShadow, t),
                sunCol = Color.Lerp(a.sunCol, b.sunCol, t),
                moonCol = Color.Lerp(a.moonCol, b.moonCol, t),
                keyLightCol = Color.Lerp(a.keyLightCol, b.keyLightCol, t),
                keyLightIntensity = Mathf.Lerp(a.keyLightIntensity, b.keyLightIntensity, t),
                keyShadowStrength = Mathf.Lerp(a.keyShadowStrength, b.keyShadowStrength, t),
                ambSky = Color.Lerp(a.ambSky, b.ambSky, t),
                ambEq = Color.Lerp(a.ambEq, b.ambEq, t),
                ambGnd = Color.Lerp(a.ambGnd, b.ambGnd, t),
                fogCol = Color.Lerp(a.fogCol, b.fogCol, t),
                aerialCol = Color.Lerp(a.aerialCol, b.aerialCol, t),
                aerialWarm = Color.Lerp(a.aerialWarm, b.aerialWarm, t),
                heightFogCol = Color.Lerp(a.heightFogCol, b.heightFogCol, t),
                aerialMax = Mathf.Lerp(a.aerialMax, b.aerialMax, t),
                sunScatter = Mathf.Lerp(a.sunScatter, b.sunScatter, t),
                heightFogMax = Mathf.Lerp(a.heightFogMax, b.heightFogMax, t),
                godRay = Mathf.Lerp(a.godRay, b.godRay, t),
                cloudShadow = Mathf.Lerp(a.cloudShadow, b.cloudShadow, t),
                starStrength = Mathf.Lerp(a.starStrength, b.starStrength, t),
                nightAmount = Mathf.Lerp(a.nightAmount, b.nightAmount, t),
                lanternBoost = Mathf.Lerp(a.lanternBoost, b.lanternBoost, t),
                reflIntensity = Mathf.Lerp(a.reflIntensity, b.reflIntensity, t),
                postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t),
                skyReflTint = Color.Lerp(a.skyReflTint, b.skyReflTint, t)
            };
        }

        static SphericalHarmonicsL2 BuildTrilightSH(Color sky, Color eq, Color ground)
        {
            var sh = new SphericalHarmonicsL2();
            sh.Clear();
            sh.AddAmbientLight(eq * 0.52f);
            sh.AddDirectionalLight(Vector3.up, sky, 0.95f);
            sh.AddDirectionalLight(Vector3.down, ground, 0.62f);
            sh.AddDirectionalLight(Vector3.forward, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.back, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.left, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.right, eq, 0.30f);
            return sh;
        }

        static float Wrap24(float h)
        {
            h %= 24f;
            if (h < 0f) h += 24f;
            return h;
        }

        static string FormatHHMM(float h)
        {
            h = Wrap24(h);
            int hh = Mathf.FloorToInt(h);
            int mm = Mathf.FloorToInt((h - hh) * 60f);
            return $"{hh:00}:{mm:00}";
        }

        static string GetShichenAndPeriod(float h)
        {
            h = Wrap24(h);
            string shichen;
            if (h >= 23f || h < 1f) shichen = "子时";
            else if (h < 3f)  shichen = "丑时";
            else if (h < 5f)  shichen = "寅时";
            else if (h < 7f)  shichen = "卯时";
            else if (h < 9f)  shichen = "辰时";
            else if (h < 11f) shichen = "巳时";
            else if (h < 13f) shichen = "午时";
            else if (h < 15f) shichen = "未时";
            else if (h < 17f) shichen = "申时";
            else if (h < 19f) shichen = "酉时";
            else if (h < 21f) shichen = "戌时";
            else              shichen = "亥时";

            string period;
            if (h >= 5.2f && h < 7.5f)        period = "晨曦";
            else if (h >= 7.5f && h < 10.5f)  period = "朝日";
            else if (h >= 10.5f && h < 15.0f) period = "清昼";
            else if (h >= 15.0f && h < 17.0f) period = "暖阳";
            else if (h >= 17.0f && h < 18.8f) period = "暮金";
            else if (h >= 18.8f && h < 20.5f) period = "幽暮";
            else if (h >= 20.5f || h < 3.8f)  period = "月夜";
            else                              period = "拂晓";

            return $"{shichen} · {period}";
        }

        void EnsureUIStyles()
        {
            if (_uiInit) return;
            _uiInit = true;
            _texBg       = MakeSolidTex(new Color(0.06f, 0.07f, 0.10f, 0.84f));
            _texBorder   = MakeSolidTex(new Color(0.78f, 0.65f, 0.38f, 0.55f));
            _texBtn      = MakeSolidTex(new Color(0.14f, 0.16f, 0.21f, 0.90f));
            _texBtnActive= MakeSolidTex(new Color(0.24f, 0.46f, 0.44f, 0.95f));
            _texSliderBg = MakeSolidTex(new Color(0.22f, 0.24f, 0.30f, 0.95f));
            _texThumb    = MakeSolidTex(new Color(0.92f, 0.78f, 0.44f, 1.00f));

            _stBadge = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Normal
            };
            _stBadge.normal.background = _texBg;
            _stBadge.normal.textColor = new Color(0.93f, 0.86f, 0.68f, 0.96f);

            _stPanel = new GUIStyle(GUI.skin.box);
            _stPanel.normal.background = _texBg;

            _stTitle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            _stTitle.normal.textColor = new Color(0.95f, 0.82f, 0.50f, 1f);

            _stTimeBig = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            _stTimeBig.normal.textColor = new Color(0.86f, 0.94f, 0.96f, 1f);

            _stLabel = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 12
            };
            _stLabel.normal.textColor = new Color(0.76f, 0.80f, 0.86f, 0.95f);

            _stBtn = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12
            };
            _stBtn.normal.background = _texBtn;
            _stBtn.hover.background  = _texBtnActive;
            _stBtn.active.background = _texBtnActive;
            _stBtn.normal.textColor  = new Color(0.90f, 0.88f, 0.82f, 1f);
            _stBtn.hover.textColor   = Color.white;

            _stBtnActive = new GUIStyle(_stBtn);
            _stBtnActive.normal.background = _texBtnActive;
            _stBtnActive.normal.textColor = new Color(1.0f, 0.95f, 0.78f, 1f);

            _stToast = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            _stToast.normal.background = _texBg;
            _stToast.normal.textColor = new Color(0.98f, 0.86f, 0.56f, 1f);
        }

        static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { c, c, c, c });
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || IsHudOrInputBlocked()) return;
            EnsureUIStyles();

            float sw = Screen.width;

            // 1. Minimal non-intrusive Top-Center Shichen Pill (completely clear of quest text, minimap, HP & skills!)
            if (showTopShichenBadge)
            {
                string modeStr = useCuratedDefault ? "重天默认" : (enableDayNightFlow ? $"{GetShichenAndPeriod(timeOfDayHours)} {FormatHHMM(timeOfDayHours)}" : $"{GetShichenAndPeriod(timeOfDayHours)} {FormatHHMM(timeOfDayHours)} (定格)");
                string pillText = $"{modeStr}   [F10 调时 · F5 切换]";
                float pw = 304f, ph = 26f;
                Rect pr = new Rect((sw - pw) * 0.5f, 12f, pw, ph);
                GUI.DrawTexture(new Rect(pr.x - 1, pr.y - 1, pr.width + 2, pr.height + 2), _texBorder);
                if (GUI.Button(pr, pillText, _stBadge))
                    SetPanelOpen(!_panelOpen);
            }

            // 2. Poetic 2.5s Toast on F8 / - / = instant shift
            if (!_panelOpen && Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toastText))
            {
                float tw = 280f, th = 34f;
                Rect tr = new Rect((sw - tw) * 0.5f, 46f, tw, th);
                GUI.DrawTexture(new Rect(tr.x - 1, tr.y - 1, tr.width + 2, tr.height + 2), _texBorder);
                GUI.Box(tr, _toastText, _stToast);
            }

            // 3. Interactive Eastern Ink-Wash Time-of-Day Control Panel ([O] / [F6])
            if (_panelOpen)
            {
                float pw = 412f, ph = 186f;
                Rect r = new Rect((sw - pw) * 0.5f, 48f, pw, ph);
                GUI.DrawTexture(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), _texBorder);
                GUI.Box(r, GUIContent.none, _stPanel);

                float x = r.x + 16f, y = r.y + 12f, iw = r.width - 32f;
                GUI.Label(new Rect(x, y, iw * 0.52f, 24f), "九重天时 · 昼夜调校", _stTitle);
                string curInfo = useCuratedDefault ? "本重天默认天时" : $"{GetShichenAndPeriod(timeOfDayHours)}  {FormatHHMM(timeOfDayHours)}";
                GUI.Label(new Rect(x + iw * 0.44f, y, iw * 0.46f, 24f), curInfo, _stTimeBig);
                if (GUI.Button(new Rect(r.xMax - 34f, y + 1f, 22f, 22f), "×", _stBtn))
                    SetPanelOpen(false);

                y += 32f;
                // Continuous 00:00 - 24:00 Slider
                GUI.Label(new Rect(x, y, 52f, 20f), "00:00", _stLabel);
                GUI.Label(new Rect(x + iw * 0.46f, y, 48f, 20f), "12:00", _stLabel);
                GUI.Label(new Rect(x + iw - 38f, y, 42f, 20f), "24:00", _stLabel);
                y += 18f;
                float newH = GUI.HorizontalSlider(new Rect(x, y, iw, 18f), timeOfDayHours, 0f, 23.98f);
                if (Mathf.Abs(newH - timeOfDayHours) > 0.005f)
                {
                    useCuratedDefault = false;
                    _userPinnedTime = true;
                    timeOfDayHours = newH;
                    ApplyTimeImmediate(timeOfDayHours);
                }

                y += 28f;
                // 5 Scenic Presets Row
                float gap = 6f;
                float bw5 = (iw - gap * 4f) / 5f;
                if (GUI.Button(new Rect(x + (bw5 + gap) * 0, y, bw5, 28f), "晨曦 06:15", (!useCuratedDefault && Mathf.Abs(timeOfDayHours - 6.25f) < 0.4f) ? _stBtnActive : _stBtn))
                    SetPresetHour(6.25f);
                if (GUI.Button(new Rect(x + (bw5 + gap) * 1, y, bw5, 28f), "清昼 11:30", (!useCuratedDefault && Mathf.Abs(timeOfDayHours - 11.5f) < 0.6f) ? _stBtnActive : _stBtn))
                    SetPresetHour(11.5f);
                if (GUI.Button(new Rect(x + (bw5 + gap) * 2, y, bw5, 28f), "暮金 17:45", (!useCuratedDefault && Mathf.Abs(timeOfDayHours - 17.75f) < 0.4f) ? _stBtnActive : _stBtn))
                    SetPresetHour(17.75f);
                if (GUI.Button(new Rect(x + (bw5 + gap) * 3, y, bw5, 28f), "月夜 22:30", (!useCuratedDefault && (timeOfDayHours >= 21.0f || timeOfDayHours <= 3.5f)) ? _stBtnActive : _stBtn))
                    SetPresetHour(22.5f);
                if (GUI.Button(new Rect(x + (bw5 + gap) * 4, y, bw5, 28f), "重天默认", useCuratedDefault ? _stBtnActive : _stBtn))
                    RestoreCuratedDefault();

                y += 38f;
                // Time Flow Speed Controls Row
                GUI.Label(new Rect(x, y + 3f, 68f, 22f), "流逝速度:", _stLabel);
                float sx = x + 68f;
                float bw4 = (iw - 68f - gap * 3f) / 4f;
                if (GUI.Button(new Rect(sx + (bw4 + gap) * 0, y, bw4, 26f), "暂停定格", (!enableDayNightFlow || timeSpeedMultiplier <= 0.01f) ? _stBtnActive : _stBtn))
                {
                    enableDayNightFlow = false;
                }
                if (GUI.Button(new Rect(sx + (bw4 + gap) * 1, y, bw4, 26f), "1× 实景", (enableDayNightFlow && Mathf.Abs(timeSpeedMultiplier - 1f) < 0.2f) ? _stBtnActive : _stBtn))
                {
                    useCuratedDefault = false; enableDayNightFlow = true; timeSpeedMultiplier = 1f; ApplyTimeImmediate(timeOfDayHours);
                }
                if (GUI.Button(new Rect(sx + (bw4 + gap) * 2, y, bw4, 26f), "10× 漫流", (enableDayNightFlow && Mathf.Abs(timeSpeedMultiplier - 10f) < 1f) ? _stBtnActive : _stBtn))
                {
                    useCuratedDefault = false; enableDayNightFlow = true; timeSpeedMultiplier = 10f; ApplyTimeImmediate(timeOfDayHours);
                }
                if (GUI.Button(new Rect(sx + (bw4 + gap) * 3, y, bw4, 26f), "40× 延时", (enableDayNightFlow && timeSpeedMultiplier >= 30f) ? _stBtnActive : _stBtn))
                {
                    useCuratedDefault = false; enableDayNightFlow = true; timeSpeedMultiplier = 40f; ApplyTimeImmediate(timeOfDayHours);
                }

                y += 31f;
                GUI.Label(new Rect(x, y, iw, 18f), "快捷键: [F10] 开关面板   [F5] 一键切换四时   [-/=] 随时微调时间", _stLabel);
            }
        }
    }
}
