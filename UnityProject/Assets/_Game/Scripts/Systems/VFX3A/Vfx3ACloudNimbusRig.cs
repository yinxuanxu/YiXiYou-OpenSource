using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3ACloudNimbusRig : MonoBehaviour
    {
        static readonly int PropFlowPhase = Shader.PropertyToID("_FlowPhase");
        static readonly int PropSpeedStretch = Shader.PropertyToID("_SpeedStretch");
        static readonly int PropGoldCoreStrength = Shader.PropertyToID("_GoldCoreStrength");
        static readonly int PropBillowAmp = Shader.PropertyToID("_BillowAmp");
        static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
        static readonly int PropFootCorePosWS = Shader.PropertyToID("_FootCorePosWS");
        static readonly int PropFootCoreIntensity = Shader.PropertyToID("_FootCoreIntensity");
        static readonly int PropMainTex = Shader.PropertyToID("_MainTex");

        public Transform sculptedCoreTf;
        public Material sculptedCoreMat;
        public Transform sculptedVeilTf;
        public Material sculptedVeilMat;
        public Transform goldTendrilsTf;
        public Material goldTendrilsMat;

        public Material[] puffMats;
        // Deck-space boot anchors shared with the ride IK.
        public static readonly Vector3 LeftBoot = new Vector3(-0.20f, 0.093f, 0.31f);
        public static readonly Vector3 RightBoot = new Vector3(0.24f, 0.093f, -0.30f);
        public Transform[] puffTransforms;
        public Vector3[] puffBasePositions;
        public Vector3[] puffBaseScales;
        public bool useFullCameraBillboardPuffs = true;

        public TrailRenderer coreRibbon;
        public Material coreRibbonMat;
        public TrailRenderer mistRibbon;
        public Material mistRibbonMat;
        public Material boostRefractionMat;
        public ParticleSystem trailPs;
        public Material trailMat;
        public ParticleSystem windStreakPs;
        public Material windStreakMat;
        public ParticleSystem spiritMotesPs;
        public Material spiritMotesMat;
        public Light underfootLight;

        float boostAlpha;
        float ribbonScrollU;
        public ParticleSystem rollingMist;
        float flowSpeed;
        float cloudFlowPhase;
        float tendrilScrollU;
        float summonBloom01 = 1f;
        Camera cachedCam;
        bool goldTendrilsTexChecked;
        bool goldTendrilsHasMainTex;

        bool rideMistConfigured;
        void ConfigureRideMist()
        {
            if (rideMistConfigured || trailPs == null) return;
            rideMistConfigured = true;
            // The supporting head stays dense; the wake passes through it and breaks up earlier.
            var main = trailPs.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.76f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.43f, 0.90f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.98f, 0.98f, 1f, 0.52f), new Color(0.88f, 0.93f, 1f, 0.34f));
            if (trailMat != null && trailMat.HasProperty(PropOpacity)) trailMat.SetFloat(PropOpacity, 0.52f);
            if (trailMat != null && trailMat.HasProperty("_GoldSSSStrength")) trailMat.SetFloat("_GoldSSSStrength", 0f);
        }

        public void ResetTrails()
        {
            ConfigureRideMist();
            if (rollingMist) rollingMist.Play();
            summonBloom01 = 0.16f;
            if (coreRibbon != null) { coreRibbon.Clear(); coreRibbon.emitting = true; }
            if (mistRibbon != null) { mistRibbon.Clear(); mistRibbon.emitting = true; }
            if (trailPs != null) trailPs.Play(true);
            if (windStreakPs != null) windStreakPs.Play(true);
            if (spiritMotesPs != null) spiritMotesPs.Play(true);
        }

        public void PauseTrails()
        {
            if (rollingMist) rollingMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (coreRibbon != null) coreRibbon.emitting = false;
            if (mistRibbon != null) mistRibbon.emitting = false;
            if (trailPs != null) trailPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (windStreakPs != null) windStreakPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (spiritMotesPs != null) spiritMotesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void SetFlightMetrics(bool boosting, float speed, Camera cam = null, bool summoning = false)
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            float speed01 = Mathf.Clamp01(speed / 28f);
            float activeTargetBloom = summoning ? 0.90f : 1.0f;
            summonBloom01 = Mathf.MoveTowards(summonBloom01, activeTargetBloom, dt * 4.2f);

            boostAlpha = Mathf.MoveTowards(boostAlpha, boosting ? 0.14f : (speed01 * 0.03f), dt * 4.5f);
            if (boostRefractionMat != null)
                boostRefractionMat.SetFloat(PropOpacity, boostAlpha);

            // 1. 驱动 V4 暗金暖玉双壳体积云实时 3D 卷云涡流翻涌与疾驰拉尾
            flowSpeed = Mathf.Lerp(flowSpeed, boosting ? 1f : speed01, 1f - Mathf.Exp(-5f * dt));
            cloudFlowPhase += dt * Mathf.Lerp(1.85f, 5.8f, flowSpeed);
            if (rollingMist)
            {
                var layer = rollingMist.main;
                layer.simulationSpeed = 1f + flowSpeed * 1.45f;
            }
            float stretch = boosting ? 1.18f : Mathf.Lerp(0.10f, 0.68f, speed01);
            const float goldPulse = 0f;
            float billowAmp = boosting ? 0.125f : Mathf.Lerp(0.072f, 0.102f, speed01);

            if (sculptedCoreMat != null)
            {
                sculptedCoreMat.SetFloat(PropFlowPhase, cloudFlowPhase);
                sculptedCoreMat.SetFloat(PropSpeedStretch, stretch);
                sculptedCoreMat.SetFloat(PropGoldCoreStrength, goldPulse);
                sculptedCoreMat.SetFloat(PropBillowAmp, billowAmp);
            }
            if (sculptedVeilMat != null)
            {
                sculptedVeilMat.SetFloat(PropFlowPhase, cloudFlowPhase * 1.34f);
                sculptedVeilMat.SetFloat(PropSpeedStretch, stretch * 1.22f);
                sculptedVeilMat.SetFloat(PropGoldCoreStrength, goldPulse * 0.62f);
                sculptedVeilMat.SetFloat(PropBillowAmp, billowAmp * 1.40f);
            }

            float breath = 1f + Mathf.Sin(t * 3.0f) * 0.036f;
            float scaleXY = summonBloom01 * breath * (boosting ? 1.08f : 1.02f);
            float scaleZ = summonBloom01 * breath * (boosting ? 1.22f : Mathf.Lerp(1.04f, 1.12f, speed01));
            if (sculptedCoreTf != null)
                sculptedCoreTf.localScale = new Vector3(scaleXY, summonBloom01 * breath * 0.96f, scaleZ);
            if (sculptedVeilTf != null)
                sculptedVeilTf.localScale = new Vector3(scaleXY * 1.26f, summonBloom01 * breath * 1.20f, scaleZ * 1.32f);

            // 2. 环绕足踝的 3D 熔金仙风灵丝随风高速流卷（V13 FIX: 仅在存在 _MainTex 的回退材质上滚 UV，VFX3A_CloudTendrilSilk 由 Shader 内置时间驱动，零每帧报错与 GC！）
            tendrilScrollU -= dt * Mathf.Lerp(0.85f, 2.85f, boosting ? 1f : speed01);
            if (goldTendrilsMat != null)
            {
                if (!goldTendrilsTexChecked)
                {
                    goldTendrilsTexChecked = true;
                    goldTendrilsHasMainTex = goldTendrilsMat.HasProperty(PropMainTex);
                }
                if (goldTendrilsHasMainTex)
                    goldTendrilsMat.mainTextureOffset = new Vector2(tendrilScrollU, 0f);
            }
            if (goldTendrilsTf != null)
            {
                float tendrilStretch = boosting ? 1.35f : Mathf.Lerp(0.95f, 1.16f, speed01);
                goldTendrilsTf.localScale = new Vector3(summonBloom01, summonBloom01, summonBloom01 * tendrilStretch);
                goldTendrilsTf.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 2.2f) * 6f, Mathf.Cos(t * 1.8f) * 4f);
            }

            if (underfootLight != null)
                underfootLight.intensity = summonBloom01 * ((boosting ? 2.65f : Mathf.Lerp(1.55f, 2.15f, speed01)) + Mathf.Sin(t * 3.8f) * 0.16f);

            // V10 Native URP 14 localized Rider Underfoot Golden Mie Core scatter (0-GC world pos update!)
            Vector3 footCenter = transform.position + Vector3.up * 0.14f;
            Vector4 footCorePos = new Vector4(footCenter.x, footCenter.y, footCenter.z, 1f);
            const float footMieGain = 0f;
            if (puffMats != null)
            {
                for (int i = 0; i < puffMats.Length; i++)
                {
                    if (puffMats[i] != null)
                    {
                        puffMats[i].SetVector(PropFootCorePosWS, footCorePos);
                        puffMats[i].SetFloat(PropFootCoreIntensity, footMieGain);
                    }
                }
            }
            if (trailMat != null)
            {
                trailMat.SetVector(PropFootCorePosWS, footCorePos);
                trailMat.SetFloat(PropFootCoreIntensity, 0f);
            }

            // 3. 暖玉金烟河双轨彗星云尾动态滚动
            ribbonScrollU -= dt * Mathf.Lerp(0.68f, 2.65f, boosting ? 1f : speed01);
            if (coreRibbonMat != null) coreRibbonMat.mainTextureOffset = new Vector2(ribbonScrollU, 0f);
            if (mistRibbonMat != null) mistRibbonMat.mainTextureOffset = new Vector2(ribbonScrollU * 0.72f, 0f);

            bool moving = speed > 1.4f && !summoning;
            if (coreRibbon != null)
            {
                coreRibbon.emitting = moving;
                coreRibbon.time = Mathf.Lerp(coreRibbon.time, boosting ? 0.36f : 0.23f, dt * 4f);
                coreRibbon.widthMultiplier = Mathf.Lerp(coreRibbon.widthMultiplier, boosting ? 0.91f : 0.74f, dt * 5f);
            }
            if (mistRibbon != null)
            {
                mistRibbon.emitting = moving;
                mistRibbon.time = Mathf.Lerp(mistRibbon.time, boosting ? 0.48f : 0.31f, dt * 4f);
                mistRibbon.widthMultiplier = Mathf.Lerp(mistRibbon.widthMultiplier, boosting ? 0.98f : 0.82f, dt * 5f);
            }

            if (trailPs != null)
            {
                var em = trailPs.emission;
                em.rateOverTime = moving ? 2.5f : 0f;
                em.rateOverDistance = moving ? (boosting ? 2.5f : 2.1f) : 0f;
            }

            if (windStreakPs != null)
            {
                var em = windStreakPs.emission;
                em.rateOverDistance = speed > 5.0f ? (boosting ? 1.2f : 0.36f) : 0f;
            }

            if (spiritMotesPs != null)
            {
                var em = spiritMotesPs.emission;
                em.rateOverTime = boosting ? 18f : 10f;
                em.rateOverDistance = moving ? (boosting ? 0.55f : 0.22f) : 0f;
            }

            // 4. 16 簇差异化卷云涡流积云立体包覆与向后流体滚卷（彻底消除硬壳雕塑感！）
            if (cam != null) cachedCam = cam;
            else if (cachedCam == null) cachedCam = Camera.main;

            if (puffTransforms != null && puffBasePositions != null && puffBaseScales != null)
            {
                Quaternion camRot = cachedCam != null ? cachedCam.transform.rotation : Quaternion.identity;
                bool hasCamRot = cachedCam != null && useFullCameraBillboardPuffs;
                // One coherent motion field. Three overlapping masses carry both feet.
                float phase = cloudFlowPhase * 0.85f;
                float heave = 0.016f * Mathf.Sin(phase);
                float breathScale = summonBloom01 * (1f + 0.018f * Mathf.Sin(phase + 0.6f));
                for (int i = 0; i < puffTransforms.Length; i++)
                {
                    Transform tf = puffTransforms[i];
                    if (tf == null) continue;
                    Vector3 bp = puffBasePositions[i];
                    if (i >= 16)
                    {
                        // Place a shallow curl on the near side of each sole, even in a bank.
                        Vector3 towardEye = transform.InverseTransformDirection(camRot * Vector3.back);
                        float elevation = Mathf.Clamp(towardEye.y, -0.3f, 0.70f);
                        towardEye.y = 0f;
                        towardEye = Vector3.ClampMagnitude(towardEye * 1.25f, 1f);
                        tf.localPosition = new Vector3(bp.x, -0.012f + elevation * 0.115f, bp.z + 0.048f) + towardEye * 0.146f;
                        tf.localScale = new Vector3(0.76f, 0.395f, 1f) * breathScale;
                        if (hasCamRot) tf.rotation = camRot;
                        continue;
                    }
                    bool core = i == 5 || i == 10 || i == 11;
                    float wake = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.65f, -1.72f, bp.z));
                    float wave = phase + bp.z * 2.1f + bp.x * 0.65f;
                    float roll = Mathf.Sin(wave + 0.7f * Mathf.Sin(phase * 0.63f + i * 1.7f));
                    float drift = core ? 0.032f : 0.083f + wake * 0.053f;
                    float curl = Mathf.Sin(phase * 1.46f + bp.x * 2.2f + bp.z * 2.6f);
                    float width = core ? 1.74f : 1.02f + 0.30f * wake;
                    float height = core ? 1.24f : 0.97f - 0.24f * wake;
                    float fold = 1f + drift * (0.68f * roll + 0.32f * curl);
                    tf.localScale = Vector3.Scale(puffBaseScales[i], new Vector3(width, height, 1f)) * (breathScale * fold);
                    tf.localPosition = new Vector3(
                        bp.x * (0.78f - 0.38f * wake) + drift * Mathf.Cos(wave),
                        bp.y * 0.74f - (core ? 0.105f : 0.085f) + (core ? 0.25f : 1f) * heave + drift * (0.72f * roll + 0.24f * curl),
                        bp.z * 0.86f + 1.38f * drift * Mathf.Cos(wave) - wake * flowSpeed * 0.28f);
                    if (hasCamRot)
                        tf.rotation = camRot * Quaternion.Euler(0f, 0f, (core ? 4f : 11f + 6f * wake) * roll + 3f * curl);
                }
            }
        }

        void OnDestroy()
        {
            if (sculptedCoreMat != null) Destroy(sculptedCoreMat);
            if (sculptedVeilMat != null) Destroy(sculptedVeilMat);
            if (goldTendrilsMat != null) Destroy(goldTendrilsMat);
            if (puffMats != null)
                for (int i = 0; i < puffMats.Length; i++)
                    if (puffMats[i] != null) Destroy(puffMats[i]);
            if (coreRibbonMat != null) Destroy(coreRibbonMat);
            if (mistRibbonMat != null) Destroy(mistRibbonMat);
            if (boostRefractionMat != null) Destroy(boostRefractionMat);
            if (trailMat != null) Destroy(trailMat);
            if (windStreakMat != null) Destroy(windStreakMat);
            if (spiritMotesMat != null) Destroy(spiritMotesMat);
        }
    }
}
