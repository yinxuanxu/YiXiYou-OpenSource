using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems;
using Zaomeng.Systems.Save;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V25/V79 Seamless 3-Act URP Campaign Portal & Intra-Realm Ascension Bridge:
    /// - Connects Act 1 (Underworld_URP_Candidate) -> Act 2 (NineHeaven_V6_T1_J1_T2) -> Act 3 (NineHeaven_V6_T3_to_T9_URP)
    /// - Connects T3 -> T4 -> T5 -> T6 -> T7 -> T8 -> T9 transition decks cleanly within NineHeaven_V6_T3_to_T9_URP
    /// - Connects T9 Changhe Twin Que Summit Finale -> Upper Act Ending Cinema (YiXiYou_Ending02_CloudSouthGate_1080p.mp4)
    /// - V79 Fixes:
    ///   * Smooth post-LoadScene black-screen fade-in via SceneManager.sceneLoaded (eliminates permanent black screen!)
    ///   * Syncs PlayerRespawn.SetCheckpoint + ThirdPersonCamera.Snap + TravelController.SnapPlayerToGroundSafe on tier warp
    ///   * Cooperates with RealmActFlowBridge so cross-act entry never re-opens MainMenu
    /// </summary>
    public class NineHeavenRealmPortal : MonoBehaviour
    {
        public enum PortalMode { LoadScene, TeleportInScene, TriggerEndingCinema }

        [Header("Portal Identity & Destination")]
        public string portalLabel = "登临下一重天";
        public PortalMode mode = PortalMode.TeleportInScene;
        public string targetSceneName = "";
        public Vector3 targetWorldPosition = Vector3.zero;
        public float targetYawDeg = 0f;
        public int targetRealmProfileIndex = -1;

        [Header("Trigger Feel")]
        public float triggerRadius = 2.8f;
        public bool requireInteractKey = false;
        public KeyCode interactKey = KeyCode.F;
        public float fadeDuration = 0.42f;

        [Header("Boss Seal Gate (Optional)")]
        public bool isSealed = false;
        public string sealReason = "鬼门幽冥封印未解 · 需先击败鬼门锁魂判官";
        [Tooltip("If non-empty, portal automatically unseals once UnifiedSaveManager.HasWorldFlag(unlockWorldFlag) becomes true.")]
        public string unlockWorldFlag = "";

        static bool sTransitionBusy;
        static float sFadeAlpha;
        static string sFadeBanner = "";
        static bool sPendingFadeInAfterLoad;
        static float sFadeInTimer;
        static float sFadeInDuration = 0.55f;
        static Texture2D sBlackTex;
        static GUIStyle sBannerStyle;
        static GUIStyle sHintStyle;
        static PortalFadeOverlayRunner sOverlayRunner;

        Transform _player;
        bool _playerInside;
        float _cooldownUntil;
        float _flagPollTimer;

        // V35 3A Diegetic Portal Spirit Beacon (auto-built at runtime, 0-GC, cleanly destroyed in OnDestroy)
        GameObject _beaconRoot;
        LineRenderer _groundRing;
        Material _ringMat;
        Material _moteMat;
        Texture2D _moteTex;
        Light _beaconLight;
        bool _lastSealedVisual;
        float _beaconSeed;

        sealed class PortalFadeOverlayRunner : MonoBehaviour
        {
            void Update()
            {
                if (!sPendingFadeInAfterLoad) return;
                sFadeInTimer += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(sFadeInTimer / Mathf.Max(0.1f, sFadeInDuration));
                sFadeAlpha = Mathf.SmoothStep(1f, 0f, u);
                if (u >= 1f)
                {
                    sFadeAlpha = 0f;
                    sFadeBanner = "";
                    sPendingFadeInAfterLoad = false;
                    sTransitionBusy = false;
                }
            }

            void OnGUI()
            {
                DrawPortalFadeOverlay();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetPortalStatics()
        {
            sTransitionBusy = false;
            sFadeAlpha = 0f;
            sFadeBanner = "";
            sPendingFadeInAfterLoad = false;
            sFadeInTimer = 0f;
            sOverlayRunner = null;
            SceneManager.sceneLoaded -= OnAnySceneLoaded;
            SceneManager.sceneLoaded += OnAnySceneLoaded;
        }

        static void EnsureOverlayRunner()
        {
            if (sOverlayRunner != null) return;
            var go = new GameObject("V79_PortalFadeOverlayRunner");
            DontDestroyOnLoad(go);
            sOverlayRunner = go.AddComponent<PortalFadeOverlayRunner>();
        }

        static void OnAnySceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            if (sPendingFadeInAfterLoad || sFadeAlpha > 0.01f)
            {
                EnsureOverlayRunner();
                sPendingFadeInAfterLoad = true;
                sFadeInTimer = 0f;
                sFadeInDuration = 0.55f;
                sTransitionBusy = false;
                Time.timeScale = 1f;
            }
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            EnsureOverlayRunner();
            _beaconSeed = Mathf.Abs(GetInstanceID() * 0.173f) % 100f;
            CheckUnlockFlag();
            BuildDiegeticPortalBeacon();
        }

        void OnDestroy()
        {
            if (_beaconRoot) Destroy(_beaconRoot);
            if (_ringMat) Destroy(_ringMat);
            if (_moteMat) Destroy(_moteMat);
            if (_moteTex) Destroy(_moteTex);
        }

        void CheckUnlockFlag()
        {
            if (!isSealed || string.IsNullOrEmpty(unlockWorldFlag)) return;
            if (UnifiedSaveManager.HasWorldFlag(unlockWorldFlag))
            {
                isSealed = false;
                Toast.Show($"古禁已解 · 可前往【{portalLabel}】", 2.8f);
            }
        }

        void BuildDiegeticPortalBeacon()
        {
            _beaconRoot = new GameObject("V35_PortalSpiritBeacon");
            _beaconRoot.transform.SetParent(transform, false);
            _beaconRoot.transform.localPosition = Vector3.zero;

            var shUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _ringMat = new Material(shUnlit);

            var ringGo = new GameObject("PortalGroundRing");
            ringGo.transform.SetParent(_beaconRoot.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            _groundRing = ringGo.AddComponent<LineRenderer>();
            _groundRing.useWorldSpace = false;
            _groundRing.loop = true;
            const int segs = 40;
            _groundRing.positionCount = segs;
            _groundRing.startWidth = 0.12f;
            _groundRing.endWidth = 0.12f;
            float rad = Mathf.Clamp(triggerRadius * 0.72f, 1.35f, 2.35f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                _groundRing.SetPosition(i, new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
            }
            _groundRing.sharedMaterial = _ringMat;
            _groundRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Soft ascending spirit-mote vortex column
            _moteTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var px = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float u = (x / 31f) * 2f - 1f, v = (y / 31f) * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 2.2f);
                    px[y * 32 + x] = new Color(1f, 1f, 1f, a);
                }
            _moteTex.SetPixels(px); _moteTex.Apply();

            var shPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? shUnlit;
            _moteMat = new Material(shPart);
            _moteMat.SetTexture("_BaseMap", _moteTex);
            _moteMat.SetColor("_BaseColor", Color.white);
            _moteMat.SetFloat("_Surface", 1f);
            _moteMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _moteMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            _moteMat.SetInt("_ZWrite", 0);
            _moteMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _moteMat.renderQueue = 3090;

            var psGo = new GameObject("PortalSpiritVortex");
            psGo.transform.SetParent(_beaconRoot.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.84f, 0.42f, 0.85f),
                new Color(0.40f, 0.94f, 0.90f, 0.72f));
            main.maxParticles = 72;
            var em = ps.emission; em.rateOverTime = 22f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = rad * 0.85f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.35f);
            vel.y = new ParticleSystem.MinMaxCurve(1.25f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _moteMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();

            var ltGo = new GameObject("PortalBeaconGlow");
            ltGo.transform.SetParent(_beaconRoot.transform, false);
            ltGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            _beaconLight = ltGo.AddComponent<Light>();
            _beaconLight.type = LightType.Point;
            _beaconLight.range = 8.5f;
            _beaconLight.shadows = LightShadows.None;

            ApplyBeaconTint(isSealed);
        }

        void ApplyBeaconTint(bool sealedNow)
        {
            _lastSealedVisual = sealedNow;
            Color ringCol = sealedNow
                ? new Color(0.24f, 0.88f, 0.98f, 0.85f)
                : new Color(0.98f, 0.80f, 0.36f, 0.88f);
            if (_ringMat)
            {
                _ringMat.SetColor("_BaseColor", ringCol);
                _ringMat.SetColor("_Color", ringCol);
            }
            if (_beaconLight)
            {
                _beaconLight.color = sealedNow ? new Color(0.24f, 0.86f, 0.98f) : new Color(1.0f, 0.82f, 0.44f);
                _beaconLight.intensity = sealedNow ? 7.5f : 10.5f;
            }
        }

        void Update()
        {
            if (isSealed && !string.IsNullOrEmpty(unlockWorldFlag))
            {
                _flagPollTimer += Time.unscaledDeltaTime;
                if (_flagPollTimer >= 0.5f)
                {
                    _flagPollTimer = 0f;
                    CheckUnlockFlag();
                }
            }

            if (_beaconRoot != null)
            {
                if (_lastSealedVisual != isSealed) ApplyBeaconTint(isSealed);
                _beaconRoot.transform.Rotate(0f, (isSealed ? -22f : 32f) * Time.deltaTime, 0f, Space.Self);
                if (_beaconLight != null)
                {
                    float baseI = isSealed ? 7.5f : 10.5f;
                    float todMul = NineHeavenTimeOfDayController.ActivePracticalLightMultiplier;
                    _beaconLight.intensity = baseI * todMul * (0.88f + 0.14f * Mathf.Sin(Time.time * 2.6f + _beaconSeed));
                }
            }

            if (sTransitionBusy || sPendingFadeInAfterLoad || Time.unscaledTime < _cooldownUntil) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen)
            {
                _playerInside = false;
                return;
            }

            if (_player == null)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) _player = pGo.transform;
            }
            if (_player == null) return;

            float dist = Vector3.Distance(_player.position, transform.position);
            _playerInside = dist <= triggerRadius;
            if (_playerInside && !isSealed)
            {
                bool keyPressed = Input.GetKeyDown(interactKey) || Input.GetKeyDown(KeyCode.E);
                if (!requireInteractKey || keyPressed)
                {
                    StartCoroutine(ExecuteTransitionRoutine());
                }
            }
        }

        IEnumerator ExecuteTransitionRoutine()
        {
            sTransitionBusy = true;
            EnsureOverlayRunner();

            if (mode == PortalMode.TriggerEndingCinema)
            {
                _cooldownUntil = Time.unscaledTime + 4.0f;
                sTransitionBusy = false;
                NineHeavenSceneRouter.EnsureExists().TriggerUpperActEndingCinema();
                yield break;
            }

            sFadeBanner = portalLabel;

            // 1. Gentle fade to black
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                sFadeAlpha = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.05f, fadeDuration));
                yield return null;
            }
            sFadeAlpha = 1f;

            if (mode == PortalMode.LoadScene && !string.IsNullOrEmpty(targetSceneName))
            {
                UnifiedSaveManager.AutoSave();
                RealmActFlowBridge.MarkCrossActTransition(targetSceneName);
                sPendingFadeInAfterLoad = true;
                sFadeInTimer = 0f;
                sTransitionBusy = false;
                Time.timeScale = 1f;
                SceneManager.LoadScene(targetSceneName, LoadSceneMode.Single);
                yield break;
            }

            // 2. Same-scene smooth tier ascension
            var ctrl = FindObjectOfType<NineHeavenURPRealmController>();
            if (ctrl != null && targetRealmProfileIndex >= 0)
            {
                // Pre-activate destination tier root BEFORE placing Player so floor colliders are 100% active!
                ctrl.ApplyProfileImmediate(targetRealmProfileIndex);
                Physics.SyncTransforms();
            }

            if (_player != null)
            {
                Vector3 destPos = targetWorldPosition + Vector3.up * 0.25f;
                if (Physics.Raycast(targetWorldPosition + Vector3.up * 3.5f, Vector3.down, out RaycastHit gh, 12f, ~0, QueryTriggerInteraction.Ignore))
                    destPos = gh.point + Vector3.up * 0.14f;

                var motor = _player.GetComponent<Motor3D>();
                if (motor != null)
                {
                    motor.Teleport(destPos);
                    _player.rotation = Quaternion.Euler(0f, targetYawDeg, 0f);
                }
                else
                {
                    var cc = _player.GetComponent<CharacterController>();
                    if (cc) cc.enabled = false;
                    _player.position = destPos;
                    _player.rotation = Quaternion.Euler(0f, targetYawDeg, 0f);
                    Physics.SyncTransforms();
                    if (cc) cc.enabled = true;
                }

                var tc = _player.GetComponent<TravelController>();
                if (tc != null)
                {
                    tc.SnapPlayerToGroundSafe(0.80f);
                    destPos = _player.position;
                }

                // Sync checkpoint so falling or dying on the new tier NEVER sends Wukong back to T3!
                var respawn = _player.GetComponent<PlayerRespawn>();
                if (respawn != null)
                    respawn.SetCheckpoint(destPos);

                int tierZero = targetRealmProfileIndex >= 0 ? Mathf.Clamp(targetRealmProfileIndex + 2, 0, 8) : 2;
                UnifiedSaveManager.SetCheckpointPosition(destPos, tierZero);
                UnifiedSaveManager.SetLocation("NineHeaven", tierZero);
                UnifiedSaveManager.AutoSave(_player);

                // Snap ThirdPersonCamera cleanly behind Wukong on arrival
                var tpc = FindObjectOfType<ThirdPersonCamera>();
                if (tpc != null)
                {
                    tpc.yaw = targetYawDeg;
                    tpc.Snap();
                }
                else if (Camera.main != null && Camera.main.transform.parent == null)
                {
                    Quaternion rot = Quaternion.Euler(0f, targetYawDeg, 0f);
                    Camera.main.transform.position = destPos + rot * new Vector3(0f, 2.6f, -5.2f);
                    Camera.main.transform.LookAt(destPos + Vector3.up * 1.4f);
                }
            }

            yield return new WaitForSecondsRealtime(0.18f);

            // 3. Gentle fade back into the new realm
            t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                sFadeAlpha = Mathf.SmoothStep(1f, 0f, t / Mathf.Max(0.05f, fadeDuration));
                yield return null;
            }
            sFadeAlpha = 0f;
            sFadeBanner = "";
            _cooldownUntil = Time.unscaledTime + 2.5f;
            sTransitionBusy = false;
        }

        void OnGUI()
        {
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            if (_playerInside && isSealed && !sTransitionBusy)
            {
                if (sHintStyle == null)
                {
                    sHintStyle = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 18,
                        fontStyle = FontStyle.Bold
                    };
                    sHintStyle.normal.textColor = new Color(0.56f, 0.94f, 0.98f, 1f);
                }
                GUI.Label(new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.78f, 600f, 36f), $"【封印】{sealReason}", sHintStyle);
            }
            else if (_playerInside && requireInteractKey && !sTransitionBusy)
            {
                if (sHintStyle == null)
                {
                    sHintStyle = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 18,
                        fontStyle = FontStyle.Bold
                    };
                    sHintStyle.normal.textColor = new Color(1f, 0.94f, 0.78f, 1f);
                }
                GUI.Label(new Rect(Screen.width * 0.5f - 260f, Screen.height * 0.78f, 520f, 36f), $"[{interactKey} / E] {portalLabel}", sHintStyle);
            }

            if (sOverlayRunner == null)
                DrawPortalFadeOverlay();
        }

        static void DrawPortalFadeOverlay()
        {
            if (sFadeAlpha <= 0.005f) return;
            if (sBlackTex == null)
            {
                sBlackTex = new Texture2D(1, 1);
                sBlackTex.SetPixel(0, 0, Color.black);
                sBlackTex.Apply();
            }
            GUI.depth = -100;
            Color prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, sFadeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), sBlackTex);
            if (!string.IsNullOrEmpty(sFadeBanner))
            {
                if (sBannerStyle == null)
                {
                    sBannerStyle = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 28,
                        fontStyle = FontStyle.Bold
                    };
                }
                GUI.color = new Color(0.96f, 0.90f, 0.72f, sFadeAlpha);
                GUI.Label(new Rect(0, Screen.height * 0.44f, Screen.width, 60f), sFadeBanner, sBannerStyle);
            }
            GUI.color = prev;
        }
    }
}
