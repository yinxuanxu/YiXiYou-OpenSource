using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Zaomeng.Realms
{
    /// <summary>
    /// Ensures the Nine Heavens outdoor alpine volumetric sky-mist Renderer Feature never washes out
    /// the subterranean dark Underworld_URP_Candidate scene, protects URP 14 cavern lighting/fog/ambient SH
    /// from legacy Built-in UnderworldPreview overrides, and runs fast distance culling on local cavern lights.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(250)] // Runs cleanly AFTER UnderworldPreview (order 100) to lock 3A URP cavern visuals!
    public sealed class UnderworldURPAtmosphereController : MonoBehaviour
    {
        public Color ambientSky = new Color(0.11f, 0.17f, 0.22f);
        public Color ambientEquator = new Color(0.07f, 0.10f, 0.13f);
        public Color ambientGround = new Color(0.03f, 0.04f, 0.05f);
        public Color cavernBgColor = new Color(0.022f, 0.034f, 0.048f);
        public float pointLightCullDistance = 36f;
        public int maxActiveLocalLights = 8;

        Light[] _localLights;
        Light _cavernSkylight;
        SphericalHarmonicsL2 _cachedSH;
        bool _shBuilt;
        int _cullFrame;
        Transform _playerTr;
        Vector3 _safeGroundPos;
        bool _hasSafeGround;
        float _waterRescueCooldownUntil;

        void Start()
        {
            if (!Application.isPlaying) return;
            Lock3AUnderworldSpawnAndHideLegacyBridge();
        }

        void Lock3AUnderworldSpawnAndHideLegacyBridge()
        {
            // 1. Disable legacy UnderworldPreview so its stage=1 branch never teleports Wukong onto the old white-box Nine Heavens bridge or overwrites URP fog!
            foreach (var mb in FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!mb) continue;
                string tn = mb.GetType().Name;
                if (tn == "UnderworldPreview" || tn == "RealmAtmosphere" || tn == "RealmSky")
                    mb.enabled = false;
            }

            // 2. Keep 3A WheelHallLit & 十八狱 · 深层回廊 active; hide any legacy white-box upper bridge roots!
            GameObject hall = null;
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var rgo in activeScene.GetRootGameObjects())
            {
                string rn = rgo.name;
                if (rn == "WheelHallLit") { hall = rgo; if (!rgo.activeSelf) rgo.SetActive(true); continue; }
                if (rn.Contains("十八狱")) { if (!rgo.activeSelf) rgo.SetActive(true); continue; }
                bool isLegacyWhiteBridge =
                    rn.StartsWith("Terrace_T") || rn.StartsWith("Stairs_Tier") || rn.StartsWith("BossArena") ||
                    rn.StartsWith("TierGate_") || rn.Contains("StoneForest") || rn.StartsWith("AIGate_") ||
                    rn == "RailLeft" || rn == "RailRight" || rn == "GroundCollider" || rn == "SpawnPadCollider" ||
                    rn == "RealmSky" || rn == "Realm Midground" || rn == "Kit_Demo" || rn.Contains("九重天");
                if (isLegacyWhiteBridge && rgo.activeSelf)
                    rgo.SetActive(false);
            }

            // 3. Snap Player cleanly onto the 3A WheelHall Forecourt / Naihe Bridge stone deck if spawned up on the old bridge!
            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo && hall)
            {
                _playerTr = pGo.transform;
                Vector3 targetSpawn = hall.transform.TransformPoint(new Vector3(23.0f, 1.40f, 0.0f));
                Vector3 probeTop = hall.transform.TransformPoint(new Vector3(23.0f, 6.5f, 0.0f));
                Physics.SyncTransforms();
                if (Physics.Raycast(probeTop, Vector3.down, out RaycastHit hit, 14.0f, ~0, QueryTriggerInteraction.Ignore))
                    targetSpawn = hit.point + Vector3.up * 0.12f;

                if (_playerTr.position.y > -25f || Vector3.Distance(_playerTr.position, targetSpawn) > 12f)
                {
                    TeleportPlayerSafely(pGo, targetSpawn, hall.transform.TransformPoint(new Vector3(0f, 1.4f, 0f)));
                }
                _safeGroundPos = _playerTr.position;
                _hasSafeGround = true;

                // Sync PlayerRespawn checkpoint cleanly to WheelHall spawn so deaths/falls never warp to legacy coordinates!
                var respawn = pGo.GetComponent<PlayerRespawn>();
                if (respawn != null) respawn.SetCheckpoint(_safeGroundPos);

                // V79: Arm Act 1 interactive mechanics (S2 Winch Drawbridge, S3 Ice Barrier, Breakable Ice, Ledger Pages,
                // Karma Mirror, Illusion Walls) without enabling UnderworldPreview.Update() so URP fog/spawn stay 100% locked!
                ArmUnderworldInteractiveMechanisms(pGo);

                var cam = Camera.main;
                if (cam)
                {
                    var tpc = cam.GetComponent("ThirdPersonCamera");
                    if (tpc != null)
                    {
                        var yawF = tpc.GetType().GetField("yaw");
                        if (yawF != null) yawF.SetValue(tpc, 270f);
                        var snapM = tpc.GetType().GetMethod("Snap");
                        if (snapM != null) snapM.Invoke(tpc, null);
                    }
                    ForceRefreshZone(cam.transform.position, cam);
                }
            }
        }

        static void ArmUnderworldInteractiveMechanisms(GameObject pGo)
        {
            var uw = FindObjectOfType<UnderworldPreview>(true);
            if (uw == null || pGo == null) return;
            uw.player = pGo.GetComponent<Motor3D>();
            uw.combat = pGo.GetComponent<TravelCombat>();
            uw.playerCamera = FindObjectOfType<ThirdPersonCamera>();
            var t = typeof(UnderworldPreview);
            var fStarted = t.GetField("started", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var fOutside = t.GetField("outside", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (fStarted != null) fStarted.SetValue(uw, true);
            if (fOutside != null) fOutside.SetValue(uw, false);
            uw.enabled = false;
            Debug.Log("[V79_Underworld] Armed S2 WinchBridge, S3 IceBarrier, BreakableIce, Ledger & KarmaMirror cleanly (UnderworldPreview.Update stays disabled).");
        }

        static void TeleportPlayerSafely(GameObject pGo, Vector3 dest, Vector3 lookTarget)
        {
            var motor = pGo.GetComponent("Motor3D");
            if (motor != null)
            {
                var tpM = motor.GetType().GetMethod("Teleport", new[] { typeof(Vector3) });
                if (tpM != null) tpM.Invoke(motor, new object[] { dest });
            }
            var cc = pGo.GetComponent<CharacterController>();
            bool ccWas = cc && cc.enabled;
            if (ccWas) cc.enabled = false;
            pGo.transform.position = dest;
            Vector3 lookFlat = new Vector3(lookTarget.x, dest.y, lookTarget.z);
            if ((lookFlat - dest).sqrMagnitude > 0.01f)
                pGo.transform.LookAt(lookFlat);
            if (ccWas) cc.enabled = true;
        }

        void OnEnable()
        {
            _shBuilt = false;
            if (Application.isPlaying)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
                CacheLocalLights();
            }
            ApplyCavernAtmosphere();
        }

        void Update()
        {
            SuppressAlpineMist();
            if (Application.isPlaying)
            {
                if (++_cullFrame % 6 == 0)
                    CullDistantCavernLights();

                // Gentle 3A Underworld fall & Naihe River deep-water recovery (tracks all the way through S4 Ghost Gate at Y=-11m!)
                if (_playerTr && _hasSafeGround)
                {
                    Vector3 p = _playerTr.position;
                    bool inDeepNaiheRiver = p.z < -176f && p.y < -76.55f;
                    if (inDeepNaiheRiver && Time.time >= _waterRescueCooldownUntil)
                    {
                        _waterRescueCooldownUntil = Time.time + 1.8f;
                        TeleportPlayerSafely(_playerTr.gameObject, _safeGroundPos, _safeGroundPos + _playerTr.forward * 4f);
                        var tpc = FindObjectOfType<ThirdPersonCamera>();
                        if (tpc != null) tpc.Snap();
                        Toast.Show("坠入奈何冥水 · 已拉回青石桥岸", 1.6f);
                    }
                    else if (p.y < 10f && !inDeepNaiheRiver && Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit gh, 1.35f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (gh.normal.y > 0.72f) _safeGroundPos = gh.point + Vector3.up * 0.12f;
                    }
                    else if (p.y < _safeGroundPos.y - 14f)
                    {
                        TeleportPlayerSafely(_playerTr.gameObject, _safeGroundPos, _safeGroundPos + _playerTr.forward * 4f);
                        var tpc = FindObjectOfType<ThirdPersonCamera>();
                        if (tpc != null) tpc.Snap();
                    }
                }
            }
        }

        void LateUpdate()
        {
            SuppressAlpineMist();
            if (RenderSettings.skybox != null) RenderSettings.skybox = null;

            // Continuously defend URP 14 cavern SH, fog readability, and skylight against legacy Built-in UnderworldPreview overrides!
            if (!_shBuilt)
            {
                _cachedSH = BuildCavernSH(ambientSky, ambientEquator, ambientGround);
                _shBuilt = true;
            }
            if (RenderSettings.ambientMode != AmbientMode.Custom)
                RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = _cachedSH;
            if (_cavernSkylight && !_cavernSkylight.enabled)
                _cavernSkylight.enabled = true;

            var cam = Camera.main;
            if (cam)
            {
                // Disable legacy Built-in UnderworldCinematicFX if UnderworldPreview re-enabled it on Start/SetOutside!
                var legacyFx = cam.GetComponent("UnderworldCinematicFX") as Behaviour;
                if (legacyFx && legacyFx.enabled) legacyFx.enabled = false;
                if (!cam.allowHDR) cam.allowHDR = true;
                if (cam.farClipPlane < 220f) cam.farClipPlane = 240f;

                if (Application.isPlaying)
                    ApplyZoneFogForPosition(cam.transform.position, cam, smooth: true);
            }
        }

        void OnDisable() => NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;

        void CacheLocalLights()
        {
            var list = new System.Collections.Generic.List<Light>();
            foreach (var l in FindObjectsOfType<Light>(true))
            {
                if (!l) continue;
                if (l.type == LightType.Directional && l.gameObject.name.Contains("CavernSkylight"))
                    _cavernSkylight = l;
                else if (l.type == LightType.Point || l.type == LightType.Spot)
                    list.Add(l);
            }
            _localLights = list.ToArray();
        }

        void CullDistantCavernLights()
        {
            var cam = Camera.main;
            if (cam) ForceRefreshLights(cam.transform.position);
        }

        public void ForceRefreshLights(Vector3 refPos)
        {
            if (_localLights == null || _localLights.Length == 0) CacheLocalLights();
            if (_localLights == null || _localLights.Length == 0) return;
            float maxSq = pointLightCullDistance * pointLightCullDistance;
            // V32 High-Refresh 4x MSAA Light Budget: keep up to maxActiveLocalLights closest lights within cull range
            // (eliminates overlapping multi-light fragment shader bloat in WheelHallLit without darkening any hero light!)
            int n = _localLights.Length;
            int kept = 0;
            // First pass: disable out-of-range lights and find in-range count
            for (int i = 0; i < n; i++)
            {
                var l = _localLights[i];
                if (!l) continue;
                float dSq = (l.transform.position - refPos).sqrMagnitude;
                if (dSq > maxSq)
                {
                    if (l.enabled) l.enabled = false;
                }
                else kept++;
            }
            if (kept <= maxActiveLocalLights)
            {
                for (int i = 0; i < n; i++)
                {
                    var l = _localLights[i];
                    if (!l) continue;
                    bool on = (l.transform.position - refPos).sqrMagnitude <= maxSq;
                    if (l.enabled != on) l.enabled = on;
                }
                return;
            }
            // Select the closest maxActiveLocalLights (prioritizing UW_URP_ hero accent lights!)
            for (int i = 0; i < n; i++)
            {
                var l = _localLights[i];
                if (!l) continue;
                float dSq = (l.transform.position - refPos).sqrMagnitude;
                if (dSq > maxSq) continue;
                float scoreI = dSq * ((l.name.StartsWith("UW_URP_") || l.name.StartsWith("V38_UW_")) ? 0.30f : 1.0f);
                int better = 0;
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var lj = _localLights[j];
                    if (!lj) continue;
                    float dSqJ = (lj.transform.position - refPos).sqrMagnitude;
                    if (dSqJ > maxSq) continue;
                    float scoreJ = dSqJ * ((lj.name.StartsWith("UW_URP_") || lj.name.StartsWith("V38_UW_")) ? 0.30f : 1.0f);
                    if (scoreJ < scoreI || (scoreJ == scoreI && j < i)) better++;
                }
                bool active = better < maxActiveLocalLights;
                if (l.enabled != active) l.enabled = active;
            }
        }

        public void ForceRefreshZone(Vector3 camPos, Camera cam)
        {
            ForceRefreshLights(camPos);
            ApplyCavernAtmosphere();
            if (cam)
            {
                var legacyFx = cam.GetComponent("UnderworldCinematicFX") as Behaviour;
                if (legacyFx && legacyFx.enabled) legacyFx.enabled = false;
                cam.allowHDR = true;
                cam.farClipPlane = 240f;
                ApplyZoneFogForPosition(camPos, cam, smooth: false);
            }
        }

        void ApplyZoneFogForPosition(Vector3 pos, Camera cam, bool smooth)
        {
            // Match exact 3A subterranean zone palette & readable depth (0.012-0.017, NEVER 0.037 black soup!)
            Color targetCol;
            float targetDens;
            if (pos.z < -180f) // Z0 WheelHall & Naihe Bridge
            {
                targetCol = new Color(0.034f, 0.044f, 0.058f);
                targetDens = 0.017f;
            }
            else if (pos.y < -58f) // Z1 S1 Dark Lantern Stairs
            {
                targetCol = new Color(0.036f, 0.050f, 0.068f);
                targetDens = 0.015f;
            }
            else if (pos.y < -38f) // Z2 S2 Molten Cliff & Taotie Winch
            {
                targetCol = new Color(0.068f, 0.032f, 0.024f);
                targetDens = 0.015f;
            }
            else if (pos.y < -18f) // Z3 S3 Glacial Ice & Obsidian Karma Mirror
            {
                targetCol = new Color(0.030f, 0.058f, 0.084f);
                targetDens = 0.014f;
            }
            else // Z4 S4 Ghost Gate Heaven Skylight
            {
                targetCol = new Color(0.062f, 0.070f, 0.084f);
                targetDens = 0.012f;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (smooth)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * 4.5f);
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetCol, k);
                RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetDens, k);
            }
            else
            {
                RenderSettings.fogColor = targetCol;
                RenderSettings.fogDensity = targetDens;
            }
            // Keep V36 subterranean humid volumetric air tinted organically to the current Underworld cavern zone
            NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(
                Mathf.Clamp01(RenderSettings.fogColor.r * 1.65f + 0.015f),
                Mathf.Clamp01(RenderSettings.fogColor.g * 1.75f + 0.022f),
                Mathf.Clamp01(RenderSettings.fogColor.b * 1.80f + 0.028f),
                1f);
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
                // V38.2: Keep CopyColor opaque pass active in WheelHall (Naihe River refraction!) and S3 Glacial Ice Valley
                bool needOpaqueRefract = (pos.z < -176f) || (pos.z >= -180f && pos.y >= -42f && pos.y < -14f);
                var uacd = cam.GetUniversalAdditionalCameraData();
                if (uacd != null)
                {
                    var desiredOpt = needOpaqueRefract ? CameraOverrideOption.On : CameraOverrideOption.Off;
                    if (uacd.requiresColorOption != desiredOpt)
                        uacd.requiresColorOption = desiredOpt;
                }
            }
        }

        public void ApplyCavernAtmosphere()
        {
            SuppressAlpineMist();
            if (!_cavernSkylight) CacheLocalLights();
            if (_cavernSkylight) _cavernSkylight.enabled = true;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            _cachedSH = BuildCavernSH(ambientSky, ambientEquator, ambientGround);
            _shBuilt = true;
            RenderSettings.ambientProbe = _cachedSH;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = cavernBgColor;
            RenderSettings.fogDensity = 0.015f;
        }

        static void SuppressAlpineMist()
        {
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
            // V36 Subterranean Physical Depth: keep tight Contact Shadows + subtle humid cavern air without outdoor clouds/rays!
            NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.56f;
            NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0.52f;
            NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(0.055f, 0.115f, 0.145f, 1f);
        }

        public static SphericalHarmonicsL2 BuildCavernSH(Color sky, Color eq, Color ground)
        {
            var sh = new SphericalHarmonicsL2();
            sh.Clear();
            sh.AddAmbientLight(eq * 0.55f);
            sh.AddDirectionalLight(Vector3.up, sky, 0.90f);
            sh.AddDirectionalLight(Vector3.down, ground, 0.55f);
            sh.AddDirectionalLight(Vector3.forward, eq, 0.28f);
            sh.AddDirectionalLight(Vector3.back, eq, 0.28f);
            sh.AddDirectionalLight(Vector3.left, eq, 0.28f);
            sh.AddDirectionalLight(Vector3.right, eq, 0.28f);
            return sh;
        }
    }
}
