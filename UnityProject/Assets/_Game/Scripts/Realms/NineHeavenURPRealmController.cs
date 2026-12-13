using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Systems;
using Zaomeng.Systems.Map;

namespace Zaomeng.Realms
{
    /// <summary>
    /// Native URP 14 Per-Tier Atmosphere, Lighting, Volume Post-Grading & RTX 4050 Distance Culling Controller
    /// for NineHeaven_V6_T3_to_T9_URP.unity (Zero Built-in PostFX dependency!).
    /// </summary>
    [ExecuteAlways]
    public sealed class NineHeavenURPRealmController : MonoBehaviour
    {
        [Serializable]
        public sealed class TierURPProfile
        {
            public string tierId;
            public float minAltitudeY;
            public float maxAltitudeY;
            public GameObject tierRoot;
            public Material skyboxMat;
            public Color keySunColor = new Color(1.00f, 0.96f, 0.90f);
            public float keySunIntensity = 3.25f;
            public float keyShadowStrength = 0.66f;
            public Vector3 keySunEuler = new Vector3(36f, -52f, 0f);
            public Color ambientSky = new Color(0.48f, 0.55f, 0.64f);
            public Color ambientEquator = new Color(0.38f, 0.39f, 0.36f);
            public Color ambientGround = new Color(0.21f, 0.20f, 0.18f);
            public Color subtractiveShadow = new Color(0.38f, 0.43f, 0.50f);
            public Color fogColor = new Color(0.78f, 0.84f, 0.89f);
            public float fogDensity = 0.00048f;
            public float postExposure = 0.20f;
            public float contrast = 16f;
            public float saturation = 8f;
            public Color colorFilter = Color.white;
            public float bloomIntensity = 0.36f;
            public float bloomThreshold = 1.15f;
            public float vignetteIntensity = 0.16f;
            public float whiteBalanceTemp = 0f;
            public float whiteBalanceTint = 0f;
            public Color aerialColor = new Color(0.74f, 0.81f, 0.90f);
            public Color aerialWarmColor = new Color(0.95f, 0.95f, 0.94f);
            public float aerialStart = 55f;
            public float aerialRange = 235f;
            public float aerialMax = 0.48f;
            public float sunScatterStrength = 0.65f;
            public Color heightFogColor = new Color(0.84f, 0.89f, 0.94f);
            public float heightFogMax = 0.56f;
            public float heightFogDensity = 0.0064f;
        }

        public Transform playerOrCamera;
        public Light keySun;
        public Volume globalVolume;
        public TierURPProfile[] profiles = Array.Empty<TierURPProfile>();
        public bool enableTierCulling = true;
        public int keepAdjacentTierRange = 0; // Each tier is 380m apart -> cull inactive tiers completely for 90-120fps+ high-refresh!

        int activeIdx = -1;
        public int ActiveProfileIndex => activeIdx;
        public event Action<int> OnTierProfileApplied;

        // V79: Per-tier verified arrival Z offsets (matching V25 portals on T3..T9)
        static readonly float[] TierWarpOffsetZ = { -5.5f, -5.5f, -4.5f, -4.5f, -10.5f, -4.5f, -10.0f };

        ITeleportHandler _prevTeleportHandler;
        Act3TierAwareTeleportHandler _teleportWrapper;

        sealed class Act3TierAwareTeleportHandler : ITeleportHandler
        {
            readonly NineHeavenURPRealmController _ctrl;
            readonly ITeleportHandler _inner;

            public Act3TierAwareTeleportHandler(NineHeavenURPRealmController ctrl, ITeleportHandler inner)
            {
                _ctrl = ctrl;
                _inner = inner;
            }

            public bool CanTeleport(TeleportRequest request, out string reason)
            {
                return _inner.CanTeleport(request, out reason);
            }

            public bool ExecuteTeleport(TeleportRequest request)
            {
                // Pre-activate destination tier root BEFORE DefaultPlayerTeleportHandler runs SnapPlayerToGroundSafe!
                if (_ctrl != null && !string.Equals(request.realmId, "Underworld", StringComparison.OrdinalIgnoreCase) && request.activeOrder >= 3)
                {
                    int targetIdx = _ctrl.ResolveProfileIndexForTeleport(request);
                    if (targetIdx >= 0)
                    {
                        _ctrl.ApplyProfileImmediate(targetIdx);
                        Physics.SyncTransforms();
                    }
                }
                return _inner.ExecuteTeleport(request);
            }
        }

        public int ResolveProfileIndexForTeleport(TeleportRequest request)
        {
            if (profiles == null || profiles.Length == 0) return -1;
            if (request.activeOrder >= 3)
            {
                int idx = request.activeOrder - 3;
                if (idx >= 0 && idx < profiles.Length) return idx;
            }
            if (!string.IsNullOrEmpty(request.anchorId) && WorldAnchorRegistry.TryGetPosition(request.anchorId, out Vector3 pos))
                return GetProfileIndexForAltitude(pos.y);
            if (request.hasFallbackPosition)
                return GetProfileIndexForAltitude(request.fallbackPosition.y);
            return -1;
        }

        public int GetProfileIndexForAltitude(float y)
        {
            if (profiles == null || profiles.Length == 0) return -1;
            int best = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (y >= profiles[i].minAltitudeY) best = i;
            return best;
        }

        void Start()
        {
            if (Application.isPlaying)
            {
                // Unlock high-refresh 90-120fps+ feel (zero forced 60fps ceiling!)
                QualitySettings.vSyncCount = 0;
                if (Application.targetFrameRate > 0 && Application.targetFrameRate < 120)
                    Application.targetFrameRate = 120;
                else if (Application.targetFrameRate <= 0)
                    Application.targetFrameRate = 120;

                // Register tier-culling-aware teleport wrapper so WorldMap/F7 teleports pre-activate target floor colliders!
                _prevTeleportHandler = TeleportService.ActiveHandler;
                if (!(_prevTeleportHandler is Act3TierAwareTeleportHandler))
                {
                    _teleportWrapper = new Act3TierAwareTeleportHandler(this, _prevTeleportHandler);
                    TeleportService.RegisterHandler(_teleportWrapper);
                }

                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) playerOrCamera = pGo.transform;
                if (profiles != null && profiles.Length > 0)
                {
                    float y = playerOrCamera ? playerOrCamera.position.y : 185f;
                    ApplyProfileImmediate(GetProfileIndexForAltitude(y));
                }
            }
        }

        void OnDestroy()
        {
            if (_teleportWrapper != null && ReferenceEquals(TeleportService.ActiveHandler, _teleportWrapper))
                TeleportService.RegisterHandler(_prevTeleportHandler);
        }

        void Update()
        {
            if (profiles == null || profiles.Length == 0) return;
            if (Application.isPlaying && (!playerOrCamera || !playerOrCamera.CompareTag("Player")))
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) playerOrCamera = pGo.transform;
            }
            if (!playerOrCamera && Camera.main) playerOrCamera = Camera.main.transform;
            if (!playerOrCamera) return;

            // Optional Alt+3..Alt+9 instant realm jump for fast full-campaign inspection (zero conflict with combat keys!)
            if (Application.isPlaying && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)))
            {
                for (int k = 0; k < 7 && k < profiles.Length; k++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha3 + k))
                    {
                        WarpPlayerToProfile(k);
                        return;
                    }
                }
            }

            float y = playerOrCamera.position.y;
            int best = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (y >= profiles[i].minAltitudeY) best = i;
            if (best != activeIdx) ApplyProfileImmediate(best);
        }

        public void WarpPlayerToProfile(int index)
        {
            if (profiles == null || index < 0 || index >= profiles.Length) return;
            ApplyProfileImmediate(index);
            Physics.SyncTransforms();
            if (!playerOrCamera || !profiles[index].tierRoot) return;
            Vector3 origin = profiles[index].tierRoot.transform.position;
            float zOff = (index >= 0 && index < TierWarpOffsetZ.Length) ? TierWarpOffsetZ[index] : -5.5f;
            Vector3 spawn = origin + new Vector3(0f, 0.35f, zOff);
            if (Physics.Raycast(spawn + Vector3.up * 3.5f, Vector3.down, out RaycastHit gh, 12f, ~0, QueryTriggerInteraction.Ignore))
                spawn = gh.point + Vector3.up * 0.14f;

            var motor = playerOrCamera.GetComponent<Motor3D>();
            if (motor != null)
            {
                motor.Teleport(spawn);
                playerOrCamera.rotation = Quaternion.identity;
            }
            else
            {
                var cc = playerOrCamera.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                playerOrCamera.position = spawn;
                playerOrCamera.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                if (cc) cc.enabled = true;
            }

            var tc = playerOrCamera.GetComponent<TravelController>();
            if (tc != null) { tc.SnapPlayerToGroundSafe(0.80f); spawn = playerOrCamera.position; }

            var respawn = playerOrCamera.GetComponent<PlayerRespawn>();
            if (respawn != null) respawn.SetCheckpoint(spawn);

            var tpc = FindObjectOfType<ThirdPersonCamera>();
            if (tpc != null) { tpc.yaw = 0f; tpc.Snap(); }
        }

        public void ApplyProfileImmediate(int index)
        {
            if (profiles == null || index < 0 || index >= profiles.Length) return;
            activeIdx = index;
            var p = profiles[index];

            if (p.skyboxMat) RenderSettings.skybox = p.skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.subtractiveShadowColor = p.subtractiveShadow;
            RenderSettings.ambientProbe = BuildTrilightSH(p.ambientSky, p.ambientEquator, p.ambientGround);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;

            if (keySun)
            {
                keySun.color = p.keySunColor;
                keySun.intensity = p.keySunIntensity;
                keySun.shadowStrength = p.keyShadowStrength;
                keySun.transform.rotation = Quaternion.Euler(p.keySunEuler);
            }

            if (globalVolume != null)
            {
                var prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
                if (prof != null)
                {
                    if (prof.TryGet<ColorAdjustments>(out var ca))
                    {
                        ca.postExposure.Override(p.postExposure);
                        ca.contrast.Override(p.contrast);
                        ca.saturation.Override(p.saturation);
                        ca.colorFilter.Override(p.colorFilter);
                    }
                    if (prof.TryGet<WhiteBalance>(out var wb))
                    {
                        wb.temperature.Override(p.whiteBalanceTemp);
                        wb.tint.Override(p.whiteBalanceTint);
                    }
                    if (prof.TryGet<Bloom>(out var bl))
                    {
                        bl.intensity.Override(p.bloomIntensity);
                        bl.threshold.Override(p.bloomThreshold);
                    }
                    if (prof.TryGet<Vignette>(out var vig))
                    {
                        vig.intensity.Override(p.vignetteIntensity);
                    }
                }
            }

            DynamicGI.UpdateEnvironment();

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialColor = p.aerialColor;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialWarmColor = p.aerialWarmColor;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialStart = p.aerialStart;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialRange = p.aerialRange;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = p.aerialMax;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = p.sunScatterStrength;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogColor = p.heightFogColor;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = p.heightFogMax;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogDensity = p.heightFogDensity;

            // V36 Per-Tier Physical Contact Shadows, Drifting Cloud Shadows & Volumetric God Rays
            NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.68f;
            string tid = (p.tierId ?? "").ToUpperInvariant();
            if (tid.Contains("T4")) // Volcanic ember haze
            {
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0.45f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0.55f;
            }
            else if (tid.Contains("T6")) // Stormy thunder marsh
            {
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0.58f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0.34f;
            }
            else if (tid.Contains("T9") || tid.Contains("T8") || tid.Contains("T7")) // Radiant dawn/sunset/imperial dusk
            {
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0.36f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0.78f;
            }
            else // T3 Jianmu woodland / T5 Frost peak
            {
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0.42f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0.64f;
            }

            if (enableTierCulling && Application.isPlaying)
            {
                for (int i = 0; i < profiles.Length; i++)
                    if (profiles[i].tierRoot)
                        profiles[i].tierRoot.SetActive(Mathf.Abs(i - index) <= keepAdjacentTierRange);
            }
            OnTierProfileApplied?.Invoke(index);
        }

        void OnDisable()
        {
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
        }

        static SphericalHarmonicsL2 BuildTrilightSH(Color sky, Color eq, Color ground)
        {
            var sh = new SphericalHarmonicsL2();
            sh.Clear();
            // Analytical hemisphere skylight probe (AmbientMode.Custom forces Unity GPU upload of unity_SH* immediately!)
            sh.AddAmbientLight(eq * 0.52f);
            sh.AddDirectionalLight(Vector3.up, sky, 0.95f);
            sh.AddDirectionalLight(Vector3.down, ground, 0.62f);
            sh.AddDirectionalLight(Vector3.forward, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.back, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.left, eq, 0.30f);
            sh.AddDirectionalLight(Vector3.right, eq, 0.30f);
            return sh;
        }
    }
}
