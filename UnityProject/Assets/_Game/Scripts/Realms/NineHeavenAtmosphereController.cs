using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.Realms
{
    [ExecuteAlways]
    public sealed class NineHeavenAtmosphereController : MonoBehaviour
    {
        [Serializable]
        public sealed class TierPreset
        {
            public string label;
            public float zStart;
            public float zEnd;
            public float baseY;
            public Color zenithColor;
            public Color horizonColor;
            public Color lowerMistColor;
            public Color sunColor;
            public Vector3 sunEuler;
            public float sunIntensity;
            public float sunSize;
            public float sunGlow;
            // Trilight hemisphere ambient (crucial for cool shadows vs warm sunlit stone!)
            public Color ambientSkyColor;
            public Color ambientEquatorColor;
            public Color ambientGroundColor;
            public Color fogColor;
            public float fogDensity;
            public Color cloudLitColor;
            public Color cloudShadowColor;
            public float cloudCoverage;
            public float skyExposure;
            public Color cloudSeaCrest;
            public Color cloudSeaShadow;
            // Post-FX parameters
            public Color aerialColor;
            public Color aerialWarmColor;
            public float aerialStart;
            public float aerialRange;
            public float aerialMax;
            public float postExposure;
            public float bloomIntensity;
            public float contrast;
            public float saturation;
            public bool lightningEnabled;
        }

        public Light mainSun;
        public Material skyboxMaterial;
        public Material cloudSeaMaterial;
        public NineHeavenCinematicPostFX postFX;
        public Transform followTarget;
        public float transitionHalfWidth = 28f;

        [Header("Optional Weather Particle Roots")]
        public GameObject vfxVolcanicEmbers;
        public GameObject vfxAlpineSnow;
        public GameObject vfxThunderRain;
        public GameObject vfxForestLeaves;
        public GameObject vfxPeachPetals;
        public GameObject vfxMapleLeaves;

        public TierPreset[] presets;

        int activeTierIndex = 1;
        float lightningTimer = 3.2f;
        float lightningFlash = 0f;

        public static TierPreset[] CreateDefaultPresets()
        {
            return new[]
            {
                // T1: 云海浮岛 (Crisp sunlit morning, cool blue shadows, misty cloud valley)
                new TierPreset {
                    label = "T1 云海浮岛", zStart = -20f, zEnd = 420f, baseY = 0f,
                    zenithColor = new Color(0.22f, 0.44f, 0.68f),
                    horizonColor = new Color(0.80f, 0.87f, 0.91f),
                    lowerMistColor = new Color(0.74f, 0.81f, 0.86f),
                    sunColor = new Color(1.00f, 0.95f, 0.84f),
                    sunEuler = new Vector3(36f, -32f, 0f), sunIntensity = 1.48f, sunSize = 0.026f, sunGlow = 0.85f,
                    ambientSkyColor = new Color(0.42f, 0.54f, 0.68f),
                    ambientEquatorColor = new Color(0.46f, 0.50f, 0.54f),
                    ambientGroundColor = new Color(0.18f, 0.17f, 0.16f),
                    fogColor = new Color(0.76f, 0.82f, 0.87f), fogDensity = 0.0014f,
                    cloudLitColor = new Color(0.98f, 0.97f, 0.94f), cloudShadowColor = new Color(0.50f, 0.59f, 0.69f),
                    cloudCoverage = 0.10f, skyExposure = 1.15f,
                    cloudSeaCrest = new Color(0.98f, 0.98f, 0.96f), cloudSeaShadow = new Color(0.54f, 0.64f, 0.74f),
                    aerialColor = new Color(0.72f, 0.80f, 0.88f), aerialWarmColor = new Color(0.90f, 0.90f, 0.86f),
                    aerialStart = 45f, aerialRange = 360f, aerialMax = 0.58f,
                    postExposure = 1.06f, bloomIntensity = 0.28f, contrast = 1.06f, saturation = 1.08f,
                    lightningEnabled = false
                },
                // T2: 石林崖桥 (T2.png: Silver-cool cloud mist, dramatic karst pillars, crisp gray stone)
                new TierPreset {
                    label = "T2 石林崖桥", zStart = 420f, zEnd = 720f, baseY = 38f,
                    zenithColor = new Color(0.30f, 0.42f, 0.55f),
                    horizonColor = new Color(0.80f, 0.84f, 0.88f),
                    lowerMistColor = new Color(0.76f, 0.80f, 0.85f),
                    sunColor = new Color(1.00f, 0.96f, 0.88f),
                    sunEuler = new Vector3(38f, -28f, 0f), sunIntensity = 1.42f, sunSize = 0.024f, sunGlow = 0.65f,
                    ambientSkyColor = new Color(0.44f, 0.52f, 0.62f),
                    ambientEquatorColor = new Color(0.45f, 0.48f, 0.52f),
                    ambientGroundColor = new Color(0.18f, 0.18f, 0.19f),
                    fogColor = new Color(0.76f, 0.80f, 0.85f), fogDensity = 0.0016f,
                    cloudLitColor = new Color(0.96f, 0.97f, 0.98f), cloudShadowColor = new Color(0.48f, 0.54f, 0.62f),
                    cloudCoverage = 0.18f, skyExposure = 1.12f,
                    cloudSeaCrest = new Color(0.96f, 0.97f, 0.98f), cloudSeaShadow = new Color(0.55f, 0.62f, 0.70f),
                    aerialColor = new Color(0.74f, 0.80f, 0.86f), aerialWarmColor = new Color(0.88f, 0.90f, 0.92f),
                    aerialStart = 38f, aerialRange = 320f, aerialMax = 0.65f,
                    postExposure = 1.05f, bloomIntensity = 0.25f, contrast = 1.07f, saturation = 1.04f,
                    lightningEnabled = false
                },
                // T3: 云台玉庭 (T3.png: Bright clear sunlit jade courtyard, lush distant misty peaks)
                new TierPreset {
                    label = "T3 云台玉庭", zStart = 720f, zEnd = 1005f, baseY = 54f,
                    zenithColor = new Color(0.20f, 0.45f, 0.72f),
                    horizonColor = new Color(0.82f, 0.89f, 0.92f),
                    lowerMistColor = new Color(0.76f, 0.84f, 0.87f),
                    sunColor = new Color(1.00f, 0.96f, 0.84f),
                    sunEuler = new Vector3(36f, -44f, 0f), sunIntensity = 1.50f, sunSize = 0.026f, sunGlow = 0.85f,
                    ambientSkyColor = new Color(0.42f, 0.56f, 0.68f),
                    ambientEquatorColor = new Color(0.48f, 0.54f, 0.52f),
                    ambientGroundColor = new Color(0.20f, 0.21f, 0.18f),
                    fogColor = new Color(0.78f, 0.85f, 0.88f), fogDensity = 0.0012f,
                    cloudLitColor = new Color(1.00f, 0.99f, 0.95f), cloudShadowColor = new Color(0.52f, 0.62f, 0.72f),
                    cloudCoverage = 0.08f, skyExposure = 1.18f,
                    cloudSeaCrest = new Color(0.99f, 0.98f, 0.95f), cloudSeaShadow = new Color(0.56f, 0.67f, 0.76f),
                    aerialColor = new Color(0.74f, 0.83f, 0.88f), aerialWarmColor = new Color(0.94f, 0.93f, 0.86f),
                    aerialStart = 50f, aerialRange = 380f, aerialMax = 0.56f,
                    postExposure = 1.04f, bloomIntensity = 0.28f, contrast = 1.07f, saturation = 1.10f,
                    lightningEnabled = false
                },
                // T4: 熔岩烽台 (T4.png: Charcoal-gray dark basalt road + cool ash shadow + glowing crimson sky & fire!)
                new TierPreset {
                    // T4: 熔岩烽台 (T4.png: Readable charcoal basalt + cool ash shadows + smoky crimson sky & golden-orange fire!)
                    label = "T4 熔岩烽台", zStart = 1005f, zEnd = 1319f, baseY = 67f,
                    zenithColor = new Color(0.26f, 0.22f, 0.26f),
                    horizonColor = new Color(0.84f, 0.48f, 0.36f),
                    lowerMistColor = new Color(0.56f, 0.42f, 0.39f),
                    sunColor = new Color(1.00f, 0.85f, 0.72f),
                    sunEuler = new Vector3(26f, 28f, 0f), sunIntensity = 1.32f, sunSize = 0.040f, sunGlow = 1.45f,
                    ambientSkyColor = new Color(0.42f, 0.42f, 0.46f),
                    ambientEquatorColor = new Color(0.46f, 0.38f, 0.35f),
                    ambientGroundColor = new Color(0.24f, 0.20f, 0.19f),
                    fogColor = new Color(0.56f, 0.46f, 0.43f), fogDensity = 0.0014f,
                    cloudLitColor = new Color(0.86f, 0.54f, 0.42f), cloudShadowColor = new Color(0.26f, 0.23f, 0.27f),
                    cloudCoverage = 0.26f, skyExposure = 1.06f,
                    cloudSeaCrest = new Color(0.74f, 0.62f, 0.58f), cloudSeaShadow = new Color(0.32f, 0.28f, 0.32f),
                    aerialColor = new Color(0.52f, 0.47f, 0.49f), aerialWarmColor = new Color(0.82f, 0.52f, 0.40f),
                    aerialStart = 45f, aerialRange = 320f, aerialMax = 0.64f,
                    postExposure = 1.08f, bloomIntensity = 0.36f, contrast = 1.04f, saturation = 0.98f,
                    lightningEnabled = false
                },
                // T5: 雪峰山亭 (T5.png: Crisp glacial blue shadows, sunlit snow peaks, glowing amber pavilion shelter!)
                new TierPreset {
                    label = "T5 雪峰山亭", zStart = 1319f, zEnd = 1627f, baseY = 88f,
                    zenithColor = new Color(0.30f, 0.48f, 0.70f),
                    horizonColor = new Color(0.84f, 0.89f, 0.95f),
                    lowerMistColor = new Color(0.78f, 0.84f, 0.92f),
                    sunColor = new Color(0.98f, 0.98f, 1.00f),
                    sunEuler = new Vector3(32f, -38f, 0f), sunIntensity = 1.44f, sunSize = 0.024f, sunGlow = 0.68f,
                    ambientSkyColor = new Color(0.46f, 0.58f, 0.74f),
                    ambientEquatorColor = new Color(0.52f, 0.58f, 0.66f),
                    ambientGroundColor = new Color(0.28f, 0.32f, 0.38f),
                    fogColor = new Color(0.80f, 0.86f, 0.93f), fogDensity = 0.0015f,
                    cloudLitColor = new Color(0.98f, 0.99f, 1.00f), cloudShadowColor = new Color(0.52f, 0.62f, 0.74f),
                    cloudCoverage = 0.16f, skyExposure = 1.14f,
                    cloudSeaCrest = new Color(0.96f, 0.98f, 1.00f), cloudSeaShadow = new Color(0.58f, 0.68f, 0.82f),
                    aerialColor = new Color(0.76f, 0.84f, 0.93f), aerialWarmColor = new Color(0.90f, 0.94f, 0.98f),
                    aerialStart = 42f, aerialRange = 330f, aerialMax = 0.62f,
                    postExposure = 1.05f, bloomIntensity = 0.34f, contrast = 1.08f, saturation = 1.06f,
                    lightningEnabled = false
                },
                // T6: 双柱引雷台 (T6.png: Stormy dark indigo-slate thunderhead, crisp wet sheen, warm lantern bloom!)
                new TierPreset {
                    label = "T6 双柱引雷台", zStart = 1627f, zEnd = 1920f, baseY = 110f,
                    zenithColor = new Color(0.18f, 0.22f, 0.31f),
                    horizonColor = new Color(0.52f, 0.58f, 0.66f),
                    lowerMistColor = new Color(0.44f, 0.50f, 0.58f),
                    sunColor = new Color(0.86f, 0.92f, 1.00f),
                    sunEuler = new Vector3(44f, -22f, 0f), sunIntensity = 1.18f, sunSize = 0.018f, sunGlow = 0.35f,
                    ambientSkyColor = new Color(0.42f, 0.49f, 0.58f),
                    ambientEquatorColor = new Color(0.40f, 0.44f, 0.50f),
                    ambientGroundColor = new Color(0.22f, 0.23f, 0.26f),
                    fogColor = new Color(0.48f, 0.54f, 0.62f), fogDensity = 0.0016f,
                    cloudLitColor = new Color(0.64f, 0.69f, 0.77f), cloudShadowColor = new Color(0.20f, 0.24f, 0.32f),
                    cloudCoverage = 0.38f, skyExposure = 1.00f,
                    cloudSeaCrest = new Color(0.66f, 0.72f, 0.80f), cloudSeaShadow = new Color(0.28f, 0.33f, 0.42f),
                    aerialColor = new Color(0.46f, 0.53f, 0.62f), aerialWarmColor = new Color(0.60f, 0.66f, 0.75f),
                    aerialStart = 38f, aerialRange = 300f, aerialMax = 0.62f,
                    postExposure = 1.08f, bloomIntensity = 0.36f, contrast = 1.03f, saturation = 1.00f,
                    lightningEnabled = true
                },
                // T7: 古木根桥 (T7.png: Natural mossy bark + sunlit emerald leaves + warm misty gorge!)
                new TierPreset {
                    label = "T7 古木根桥", zStart = 1920f, zEnd = 2215f, baseY = 125f,
                    zenithColor = new Color(0.26f, 0.49f, 0.66f),
                    horizonColor = new Color(0.84f, 0.88f, 0.82f),
                    lowerMistColor = new Color(0.75f, 0.82f, 0.79f),
                    sunColor = new Color(1.00f, 0.94f, 0.80f),
                    sunEuler = new Vector3(32f, -44f, 0f), sunIntensity = 1.42f, sunSize = 0.030f, sunGlow = 0.95f,
                    ambientSkyColor = new Color(0.46f, 0.56f, 0.58f),
                    ambientEquatorColor = new Color(0.50f, 0.53f, 0.48f),
                    ambientGroundColor = new Color(0.25f, 0.26f, 0.22f),
                    fogColor = new Color(0.76f, 0.83f, 0.79f), fogDensity = 0.0013f,
                    cloudLitColor = new Color(0.98f, 0.97f, 0.91f), cloudShadowColor = new Color(0.52f, 0.60f, 0.58f),
                    cloudCoverage = 0.08f, skyExposure = 1.12f,
                    cloudSeaCrest = new Color(0.97f, 0.96f, 0.91f), cloudSeaShadow = new Color(0.56f, 0.66f, 0.65f),
                    aerialColor = new Color(0.74f, 0.82f, 0.80f), aerialWarmColor = new Color(0.94f, 0.92f, 0.82f),
                    aerialStart = 45f, aerialRange = 350f, aerialMax = 0.56f,
                    postExposure = 1.06f, bloomIntensity = 0.28f, contrast = 1.03f, saturation = 0.96f,
                    lightningEnabled = false
                },
                // T8: 朱廊宫阙 (T8.png: Radiant daylight, readable warm mahogany wood under eaves, cool azure sky fill!)
                new TierPreset {
                    label = "T8 朱廊宫阙", zStart = 2215f, zEnd = 2506f, baseY = 141f,
                    zenithColor = new Color(0.20f, 0.45f, 0.76f),
                    horizonColor = new Color(0.86f, 0.90f, 0.96f),
                    lowerMistColor = new Color(0.82f, 0.88f, 0.95f),
                    sunColor = new Color(1.00f, 0.96f, 0.88f),
                    sunEuler = new Vector3(32f, -36f, 0f), sunIntensity = 1.48f, sunSize = 0.026f, sunGlow = 0.85f,
                    ambientSkyColor = new Color(0.52f, 0.62f, 0.78f),
                    ambientEquatorColor = new Color(0.56f, 0.54f, 0.56f),
                    ambientGroundColor = new Color(0.32f, 0.27f, 0.25f), // Lifts corridor ceiling wood so zero pitch-black!
                    fogColor = new Color(0.82f, 0.87f, 0.94f), fogDensity = 0.0010f,
                    cloudLitColor = new Color(1.00f, 0.98f, 0.97f), cloudShadowColor = new Color(0.56f, 0.65f, 0.78f),
                    cloudCoverage = 0.08f, skyExposure = 1.15f,
                    cloudSeaCrest = new Color(1.00f, 0.99f, 0.98f), cloudSeaShadow = new Color(0.60f, 0.70f, 0.84f),
                    aerialColor = new Color(0.78f, 0.85f, 0.94f), aerialWarmColor = new Color(0.96f, 0.94f, 0.92f),
                    aerialStart = 55f, aerialRange = 390f, aerialMax = 0.52f,
                    postExposure = 1.07f, bloomIntensity = 0.26f, contrast = 1.03f, saturation = 1.02f,
                    lightningEnabled = false
                },
                // T9: 云顶双阙 (T9.png: Weathered stone gray-warm + golden sunset rim + crisp blue shadows!)
                new TierPreset {
                    label = "T9 云顶双阙", zStart = 2506f, zEnd = 2900f, baseY = 153f,
                    zenithColor = new Color(0.22f, 0.36f, 0.62f),
                    horizonColor = new Color(0.96f, 0.74f, 0.52f),
                    lowerMistColor = new Color(0.86f, 0.74f, 0.64f),
                    sunColor = new Color(1.00f, 0.89f, 0.72f), // Refined golden-warm (no orange spray-tan on stone!)
                    sunEuler = new Vector3(19f, -50f, 0f), sunIntensity = 1.50f, sunSize = 0.036f, sunGlow = 1.50f,
                    ambientSkyColor = new Color(0.48f, 0.56f, 0.72f),
                    ambientEquatorColor = new Color(0.56f, 0.52f, 0.50f),
                    ambientGroundColor = new Color(0.28f, 0.25f, 0.23f),
                    fogColor = new Color(0.85f, 0.76f, 0.68f), fogDensity = 0.0009f,
                    cloudLitColor = new Color(1.00f, 0.86f, 0.66f), cloudShadowColor = new Color(0.44f, 0.47f, 0.60f),
                    cloudCoverage = 0.14f, skyExposure = 1.12f,
                    cloudSeaCrest = new Color(1.00f, 0.91f, 0.80f), cloudSeaShadow = new Color(0.54f, 0.57f, 0.70f),
                    aerialColor = new Color(0.70f, 0.70f, 0.78f), aerialWarmColor = new Color(0.96f, 0.78f, 0.58f),
                    aerialStart = 55f, aerialRange = 400f, aerialMax = 0.54f,
                    postExposure = 1.06f, bloomIntensity = 0.34f, contrast = 1.03f, saturation = 1.00f,
                    lightningEnabled = false
                }
            };
        }

        void OnEnable()
        {
            if (presets == null || presets.Length != 9)
                presets = CreateDefaultPresets();
            ApplyTierImmediate(activeTierIndex);
        }

        void Update()
        {
            if (presets == null || presets.Length != 9) return;
            if (!Application.isPlaying) return;

            Transform tracker = followTarget;
            if (!tracker && Camera.main) tracker = Camera.main.transform;
            if (!tracker) return;

            float z = tracker.position.z;
            int idx = FindTierIndex(z);
            activeTierIndex = idx + 1;

            TierPreset cur = presets[idx];
            TierPreset blendTarget = cur;
            float t = 0f;
            if (idx > 0 && z - cur.zStart < transitionHalfWidth)
            {
                blendTarget = presets[idx - 1];
                t = 0.5f * (1f - Mathf.Clamp01((z - cur.zStart) / transitionHalfWidth));
            }
            else if (idx < presets.Length - 1 && cur.zEnd - z < transitionHalfWidth)
            {
                blendTarget = presets[idx + 1];
                t = 0.5f * (1f - Mathf.Clamp01((cur.zEnd - z) / transitionHalfWidth));
            }

            if (cur.lightningEnabled)
            {
                lightningTimer -= Time.deltaTime;
                if (lightningTimer <= 0f)
                {
                    lightningFlash = UnityEngine.Random.Range(0.75f, 1.25f);
                    lightningTimer = UnityEngine.Random.Range(3.5f, 7.5f);
                }
                lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, Time.deltaTime * 3.8f);
            }
            else
            {
                lightningFlash = 0f;
            }

            ApplyBlended(cur, blendTarget, t, tracker.position);
        }

        int FindTierIndex(float z)
        {
            for (int i = 0; i < presets.Length; i++)
                if (z < presets[i].zEnd) return i;
            return presets.Length - 1;
        }

        public void ApplyTierImmediate(int tierOneBased, Vector3? anchorWorld = null)
        {
            if (presets == null || presets.Length != 9)
                presets = CreateDefaultPresets();
            int idx = Mathf.Clamp(tierOneBased - 1, 0, presets.Length - 1);
            activeTierIndex = idx + 1;
            lightningFlash = presets[idx].lightningEnabled ? 0.30f : 0f;
            Vector3 anchor = anchorWorld ?? new Vector3(100f, presets[idx].baseY + 12f, (presets[idx].zStart + presets[idx].zEnd) * 0.5f);
            ApplyBlended(presets[idx], presets[idx], 0f, anchor);
        }

        void ApplyBlended(TierPreset a, TierPreset b, float t, Vector3 anchor)
        {
            Color zenith = Color.Lerp(a.zenithColor, b.zenithColor, t);
            Color horizon = Color.Lerp(a.horizonColor, b.horizonColor, t);
            Color lower = Color.Lerp(a.lowerMistColor, b.lowerMistColor, t);
            Color sunCol = Color.Lerp(a.sunColor, b.sunColor, t);
            Quaternion sunRot = Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t);
            float sunInt = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t) + lightningFlash * 0.55f;
            float sunSize = Mathf.Lerp(a.sunSize, b.sunSize, t);
            float sunGlow = Mathf.Lerp(a.sunGlow, b.sunGlow, t);

            Color ambSky = Color.Lerp(a.ambientSkyColor, b.ambientSkyColor, t) + new Color(0.16f, 0.20f, 0.28f) * lightningFlash;
            Color ambEq = Color.Lerp(a.ambientEquatorColor, b.ambientEquatorColor, t);
            Color ambGnd = Color.Lerp(a.ambientGroundColor, b.ambientGroundColor, t);

            Color fogCol = Color.Lerp(a.fogColor, b.fogColor, t);
            float fogDen = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            Color cLit = Color.Lerp(a.cloudLitColor, b.cloudLitColor, t);
            Color cShad = Color.Lerp(a.cloudShadowColor, b.cloudShadowColor, t);
            float cCov = Mathf.Lerp(a.cloudCoverage, b.cloudCoverage, t);
            float exp = Mathf.Lerp(a.skyExposure, b.skyExposure, t);
            Color seaCrest = Color.Lerp(a.cloudSeaCrest, b.cloudSeaCrest, t);
            Color seaShad = Color.Lerp(a.cloudSeaShadow, b.cloudSeaShadow, t);

            Vector3 sunDirToSky = -(sunRot * Vector3.forward);

            if (mainSun)
            {
                mainSun.transform.rotation = sunRot;
                mainSun.color = Color.Lerp(sunCol, new Color(0.80f, 0.88f, 1.0f), Mathf.Clamp01(lightningFlash));
                mainSun.intensity = sunInt;
                RenderSettings.sun = mainSun;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGnd;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = fogDen;

            if (skyboxMaterial)
            {
                skyboxMaterial.SetColor("_ZenithColor", zenith);
                skyboxMaterial.SetColor("_HorizonColor", horizon);
                skyboxMaterial.SetColor("_LowerMistColor", lower);
                skyboxMaterial.SetColor("_SunColor", sunCol);
                skyboxMaterial.SetVector("_SunDir", new Vector4(sunDirToSky.x, sunDirToSky.y, sunDirToSky.z, 0f));
                skyboxMaterial.SetFloat("_SunSize", sunSize);
                skyboxMaterial.SetFloat("_SunGlow", sunGlow);
                skyboxMaterial.SetColor("_CloudColor", cLit);
                skyboxMaterial.SetColor("_CloudShadowColor", cShad);
                skyboxMaterial.SetFloat("_CloudCoverage", cCov);
                skyboxMaterial.SetFloat("_Exposure", exp);
                skyboxMaterial.SetFloat("_LightningFlash", lightningFlash);
                RenderSettings.skybox = skyboxMaterial;
            }

            if (cloudSeaMaterial)
            {
                cloudSeaMaterial.SetColor("_CrestColor", seaCrest);
                cloudSeaMaterial.SetColor("_ShadowColor", seaShad);
            }

            if (postFX)
            {
                postFX.aerialColor = Color.Lerp(a.aerialColor, b.aerialColor, t);
                postFX.aerialWarmColor = Color.Lerp(a.aerialWarmColor, b.aerialWarmColor, t);
                postFX.aerialStart = Mathf.Lerp(a.aerialStart, b.aerialStart, t);
                postFX.aerialRange = Mathf.Lerp(a.aerialRange, b.aerialRange, t);
                postFX.aerialMax = Mathf.Lerp(a.aerialMax, b.aerialMax, t);
                postFX.postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t);
                postFX.bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t) + lightningFlash * 0.25f;
                postFX.contrast = Mathf.Lerp(a.contrast, b.contrast, t);
                postFX.saturation = Mathf.Lerp(a.saturation, b.saturation, t);
            }

            UpdateVfxRoot(vfxVolcanicEmbers, activeTierIndex == 4, anchor);
            UpdateVfxRoot(vfxAlpineSnow, activeTierIndex == 5, anchor);
            UpdateVfxRoot(vfxThunderRain, activeTierIndex == 6, anchor);
            UpdateVfxRoot(vfxForestLeaves, activeTierIndex == 7, anchor);
            UpdateVfxRoot(vfxPeachPetals, activeTierIndex == 8, anchor);
            UpdateVfxRoot(vfxMapleLeaves, activeTierIndex == 9, anchor);
        }

        static void UpdateVfxRoot(GameObject root, bool shouldBeActive, Vector3 anchor)
        {
            if (!root) return;
            if (root.activeSelf != shouldBeActive)
                root.SetActive(shouldBeActive);
            if (shouldBeActive)
                root.transform.position = anchor;
        }
    }
}
