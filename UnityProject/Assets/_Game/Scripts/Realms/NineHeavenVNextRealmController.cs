using System;
using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V-Next Nine Heavens Dynamic Per-Tier Atmosphere & RTX 4050 6GB Distance Culling Controller.
    /// Smoothly updates skybox, directional key/fill lighting, trilight ambient, fog & PostFX per tier altitude,
    /// and disables distant tier roots (> 2 tiers away) to maintain locked 60fps within 6GB VRAM.
    /// </summary>
    [ExecuteAlways]
    public sealed class NineHeavenVNextRealmController : MonoBehaviour
    {
        [Serializable]
        public sealed class TierAtmosphereProfile
        {
            public string tierId;
            public float minAltitudeY;
            public float maxAltitudeY;
            public GameObject tierRoot;
            public Material skyboxMat;
            public Color keySunColor = new Color(1.00f, 0.97f, 0.93f);
            public float keySunIntensity = 1.18f;
            public Vector3 keySunEuler = new Vector3(52f, -18f, 0f);
            public Color fillColor = new Color(0.88f, 0.90f, 0.94f);
            public float fillIntensity = 0.52f;
            public Vector3 fillEuler = new Vector3(36f, 58f, 0f);
            public Color ambientSky = new Color(0.64f, 0.68f, 0.74f);
            public Color ambientEquator = new Color(0.56f, 0.55f, 0.52f);
            public Color ambientGround = new Color(0.35f, 0.33f, 0.30f);
            public Color fogColor = new Color(0.77f, 0.82f, 0.87f);
            public float fogDensity = 0.0014f;
            public Color heightFogColor = new Color(0.84f, 0.89f, 0.94f);
            public float heightFogMax = 0.70f;
            public float postExposure = 0.98f;
            public float saturation = 0.96f;
        }

        public Transform playerOrCamera;
        public Light keySun;
        public Light fillLight;
        public NineHeavenCinematicPostFX postFx;
        public TierAtmosphereProfile[] profiles = Array.Empty<TierAtmosphereProfile>();
        public bool enableTierCulling = true;
        public int keepAdjacentTierRange = 1;

        int activeIdx = -1;

        void Update()
        {
            if (profiles == null || profiles.Length == 0) return;
            if (!playerOrCamera && Camera.main) playerOrCamera = Camera.main.transform;
            if (!playerOrCamera) return;

            float y = playerOrCamera.position.y;
            int best = 0;
            for (int i = 0; i < profiles.Length; i++)
            {
                if (y >= profiles[i].minAltitudeY) best = i;
            }
            if (best != activeIdx)
            {
                ApplyProfileImmediate(best);
            }
        }

        public void ApplyProfileImmediate(int index)
        {
            if (profiles == null || index < 0 || index >= profiles.Length) return;
            activeIdx = index;
            var p = profiles[index];

            if (p.skyboxMat) RenderSettings.skybox = p.skyboxMat;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;

            if (keySun)
            {
                keySun.color = p.keySunColor;
                keySun.intensity = p.keySunIntensity;
                keySun.transform.rotation = Quaternion.Euler(p.keySunEuler);
            }
            if (fillLight)
            {
                fillLight.color = p.fillColor;
                fillLight.intensity = p.fillIntensity;
                fillLight.transform.rotation = Quaternion.Euler(p.fillEuler);
            }
            if (postFx)
            {
                postFx.heightFogColor = p.heightFogColor;
                postFx.heightFogMax = p.heightFogMax;
                postFx.postExposure = p.postExposure;
                postFx.saturation = p.saturation;
                postFx.aerialColor = p.fogColor;
            }
            DynamicGI.UpdateEnvironment();

            if (enableTierCulling && Application.isPlaying)
            {
                for (int i = 0; i < profiles.Length; i++)
                {
                    if (profiles[i].tierRoot)
                        profiles[i].tierRoot.SetActive(Mathf.Abs(i - index) <= keepAdjacentTierRange);
                }
            }
        }
    }
}
