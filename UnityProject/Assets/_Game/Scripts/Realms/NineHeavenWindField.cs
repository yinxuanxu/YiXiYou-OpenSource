using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// Global alpine mountain wind & periodic gust controller for Nine Heavens URP foliage,
    /// banners, and drifting pine needles. Drives shader globals (_NH_WindDir, _NH_WindStrength, _NH_GustStrength).
    /// </summary>
    [ExecuteAlways]
    public class NineHeavenWindField : MonoBehaviour
    {
        public static NineHeavenWindField Instance { get; private set; }

        [Header("Alpine Wind Direction & Speed")]
        public Vector3 windDirection = new Vector3(0.82f, -0.08f, 0.56f);
        [Range(0.05f, 3.0f)] public float baseWindStrength = 0.85f;
        [Range(0.0f, 3.0f)] public float gustBonusStrength = 1.35f;
        [Range(0.05f, 1.5f)] public float gustFrequency = 0.16f;
        [Range(0.5f, 6.0f)] public float turbulenceSpeed = 1.45f;

        [Header("Player Grass-Parting Interaction")]
        public Transform playerTransform;
        [Range(0.4f, 2.5f)] public float playerBendRadius = 1.25f;

        /// <summary>Normalized 0..1 current alpine gust intensity for trees & ambient leaf drift.</summary>
        public float CurrentGust01 { get; private set; }

        /// <summary>Current effective wind scalar sent to URP foliage shaders.</summary>
        public float CurrentWindStrength { get; private set; }

        static readonly int PropWindStrength = Shader.PropertyToID("_NH_WindStrength");
        static readonly int PropWindDir = Shader.PropertyToID("_NH_WindDir");
        static readonly int PropGustStrength = Shader.PropertyToID("_NH_GustStrength");
        static readonly int PropPlayerPos = Shader.PropertyToID("_NH_PlayerPos");
        static readonly int PropWindTimeOverride = Shader.PropertyToID("_NH_WindTimeOverride");

        void OnEnable()
        {
            Instance = this;
            if (Application.isPlaying)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
            }
            PushShaderGlobals(Application.isPlaying ? Time.time : 0f);
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying)
            {
                Shader.SetGlobalFloat(PropWindTimeOverride, -1f);
                if (!playerTransform)
                {
                    var playerGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                    if (playerGo) playerTransform = playerGo.transform;
                }
                if (playerTransform)
                {
                    Vector3 p = playerTransform.position;
                    Shader.SetGlobalVector(PropPlayerPos, new Vector4(p.x, p.y, p.z, playerBendRadius));
                }
                else
                {
                    Shader.SetGlobalVector(PropPlayerPos, Vector4.zero);
                }
            }
            PushShaderGlobals(Application.isPlaying ? Time.time : 0f);
        }

        public void PushShaderGlobals(float t)
        {
            Vector3 dir = windDirection.sqrMagnitude > 1e-4f ? windDirection.normalized : Vector3.right;
            // Multi-octave Perlin gust envelope so wind swells organically instead of robotically oscillating
            float p1 = Mathf.PerlinNoise(t * gustFrequency, 1.37f);
            float p2 = Mathf.PerlinNoise(t * gustFrequency * 2.4f + 7.1f, 3.91f);
            float rawGust = Mathf.Clamp01(p1 * 0.68f + p2 * 0.32f);
            // Smooth thresholded alpine gust swells
            CurrentGust01 = Mathf.SmoothStep(0.32f, 0.88f, rawGust);
            CurrentWindStrength = baseWindStrength + CurrentGust01 * gustBonusStrength;

            Shader.SetGlobalVector(PropWindDir, new Vector4(dir.x, dir.y, dir.z, turbulenceSpeed));
            Shader.SetGlobalFloat(PropWindStrength, CurrentWindStrength);
            Shader.SetGlobalFloat(PropGustStrength, CurrentGust01);
        }

        public Vector3 GetCurrentWindVector(Vector3 worldPos)
        {
            Vector3 dir = windDirection.sqrMagnitude > 1e-4f ? windDirection.normalized : Vector3.right;
            float spatialWave = 0.72f + 0.28f * Mathf.Sin(worldPos.x * 0.14f + worldPos.z * 0.11f - Time.time * 1.6f);
            return dir * (CurrentWindStrength * spatialWave * 2.2f);
        }
    }
}
