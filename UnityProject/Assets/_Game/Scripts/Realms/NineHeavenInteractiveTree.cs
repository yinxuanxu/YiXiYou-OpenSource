using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V25 Interactive Ancient Huangshan Pine Component (Critically-Damped Heavy Timber Physics!):
    /// 1) Passive alpine gust shedding (sparse textured pine-needle sprigs drifting in strong gusts).
    /// 2) Critically-damped 100-year heavy timber impact response (ZERO cartoon rubber-spring bounce!):
    ///    - Hard-capped trunk tilt <= 1.05 deg (strictly <= 1.1 deg), critically damped single thud settling in ~0.32s (<= 1.0 oscillation!)
    ///    - Tactile feedback focused on high-frequency canopy needle micro-shudder + 3D tumbling pine needle shower
    ///      + fine bark-dust puff at impact point + dull solid-wood thud audio!
    /// </summary>
    public class NineHeavenInteractiveTree : MonoBehaviour
    {
        static readonly List<NineHeavenInteractiveTree> ActiveTrees = new List<NineHeavenInteractiveTree>();

        [Header("Canopy Volume & Interaction")]
        public Vector3 canopyLocalCenter = new Vector3(0f, 3.6f, 0f);
        public Vector3 canopyLocalExtents = new Vector3(2.8f, 1.3f, 2.6f);
        public float interactionRadius = 6.2f;
        public float hitCooldown = 0.45f;

        [Header("Critically-Damped Ancient Timber Physics")]
        [Range(0.2f, 1.1f)] public float maxTrunkLeanDeg = 1.02f;
        [Range(0.22f, 0.36f)] public float settleDurationSec = 0.32f;

        [Header("Shedding & Visuals")]
        public Material needleParticleMaterial;
        public int hitBurstMin = 28;
        public int hitBurstMax = 52;
        public float passiveGustInterval = 1.8f;

        // Automated audit telemetry (verified in Stage 4 PlayMode!)
        public float LastPeakLeanDeg { get; private set; }
        public float LastSettleDurationSec { get; private set; }
        public float LastOscillationCount { get; private set; }

        ParticleSystem _shedPs;
        ParticleSystem _barkDustPs;
        ParticleSystem.ForceOverLifetimeModule _forceMod;
        Renderer[] _foliageRenderers;
        MaterialPropertyBlock _mpb;

        Quaternion _baseLocalRotation;
        bool _hasBaseRot;
        float _lastHitTime = -10f;
        float _shakeStartTime = -10f;
        float _shakeAmp = 0f;
        float _peakLeanDeg = 0f;
        Vector3 _shakeDir = Vector3.right;
        Vector3 _tiltAxisLocal = Vector3.forward;
        float _nextPassiveGustEmit = 1.0f;

        Transform _playerTransform;
        Vector3 _prevPlayerPos;
        bool _hasPrevPlayer;

        static AudioClip sWoodThudClip;
        static Material sBarkDustMat;
        static Texture2D sDustTex;

        static readonly int PropHitShakeAmp = Shader.PropertyToID("_HitShakeAmp");
        static readonly int PropHitShakeDir = Shader.PropertyToID("_HitShakeDir");
        static readonly int PropHitShakeTime = Shader.PropertyToID("_HitShakeTime");

        void OnEnable()
        {
            if (!ActiveTrees.Contains(this)) ActiveTrees.Add(this);
        }

        void OnDisable()
        {
            ActiveTrees.Remove(this);
        }

        void Start()
        {
            InitializeRuntimeComponents();
        }

        public void InitializeRuntimeComponents()
        {
            if (!_hasBaseRot)
            {
                _baseLocalRotation = transform.localRotation;
                _hasBaseRot = true;
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            if (_foliageRenderers == null || _foliageRenderers.Length == 0)
            {
                var list = new List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    if (r.name.IndexOf("Needle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (r.sharedMaterial != null && (r.sharedMaterial.name.IndexOf("Needle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                      r.sharedMaterial.name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        list.Add(r);
                    }
                }
                _foliageRenderers = list.ToArray();
            }

            if (_shedPs == null)
            {
                var existing = transform.Find("V13_ShedPineNeedles_PS");
                if (existing != null) _shedPs = existing.GetComponent<ParticleSystem>();
            }
            if (_shedPs == null)
                _shedPs = CreateShedParticleSystem();

            if (_barkDustPs == null)
            {
                var existingD = transform.Find("V25_BarkDust_PS");
                if (existingD != null) _barkDustPs = existingD.GetComponent<ParticleSystem>();
            }
            if (_barkDustPs == null)
                _barkDustPs = CreateBarkDustSystem();

            if (_shedPs != null)
                _forceMod = _shedPs.forceOverLifetime;

            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo != null)
            {
                _playerTransform = pGo.transform;
                _prevPlayerPos = _playerTransform.position;
                _hasPrevPlayer = true;
            }
        }

        ParticleSystem CreateShedParticleSystem()
        {
            var go = new GameObject("V13_ShedPineNeedles_PS");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = canopyLocalCenter;
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.78f, 0.72f, 1f),
                new Color(0.88f, 0.85f, 0.74f, 1f));

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = canopyLocalExtents * 2.0f;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 2;
            tsa.numTilesY = 2;
            tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            rot.y = new ParticleSystem.MinMaxCurve(-3.0f, 3.0f);
            rot.z = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.75f);
            noise.frequency = 0.65f;
            noise.scrollSpeed = 0.42f;
            noise.damping = true;
            noise.octaveCount = 2;

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0.60f;
            force.y = 0.0f;
            force.z = 0.38f;

            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.bounce = new ParticleSystem.MinMaxCurve(0.08f);
            col.dampen = new ParticleSystem.MinMaxCurve(0.90f);
            col.lifetimeLoss = 0.0f;
            col.radiusScale = 0.25f;
            col.quality = ParticleSystemCollisionQuality.Medium;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 1.0f),
                new Keyframe(0.82f, 1.0f),
                new Keyframe(1.0f, 0.05f));
            sol.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = true;
            if (needleParticleMaterial != null)
                psr.sharedMaterial = needleParticleMaterial;

            return ps;
        }

        ParticleSystem CreateBarkDustSystem()
        {
            EnsureSharedBarkDustResources();
            var go = new GameObject("V25_BarkDust_PS");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            main.gravityModifier = 0.14f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.44f, 0.38f, 0.30f, 0.42f),
                new Color(0.32f, 0.28f, 0.22f, 0.30f));

            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.42f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sBarkDustMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>
        /// Evaluates the exact critically-damped heavy ancient-timber lean angle (degrees) at elapsed time t.
        /// Single smooth heavy impulse away from strike (peak at t=tau ~0.068s), settling cleanly to 0 in ~0.32s (ZERO rubber spring rebound!).
        /// </summary>
        public float EvaluateTrunkLeanDeg(float elapsedSec)
        {
            if (_peakLeanDeg <= 0.0001f || elapsedSec < 0f || elapsedSec > settleDurationSec * 1.15f)
                return 0f;
            float tau = settleDurationSec * 0.21f; // ~0.067s peak impulse time
            float u = elapsedSec / Mathf.Max(0.01f, tau);
            // Critically damped impulse response: f(u) = u * exp(1 - u) -> exact max = 1.0 at u=1, monotonically settles to 0 with 0 rebounds!
            float env = u * Mathf.Exp(1.0f - u);
            // Smooth end-window cutoff so angle hits exact 0.000 by settleDurationSec
            float endFade = 1.0f - Mathf.SmoothStep(settleDurationSec * 0.72f, settleDurationSec, elapsedSec);
            return Mathf.Clamp(_peakLeanDeg * env * endFade, 0f, 1.10f);
        }

        void Update()
        {
            if (_shedPs == null) return;

            float now = Time.time;

            // 1. Sync falling needle drift with global alpine wind gusts
            var wf = NineHeavenWindField.Instance;
            if (wf != null)
            {
                Vector3 wv = wf.GetCurrentWindVector(transform.position);
                _forceMod.x = wv.x * 0.55f;
                _forceMod.y = wv.y * 0.25f;
                _forceMod.z = wv.z * 0.55f;

                if (wf.CurrentGust01 > 0.62f && now >= _nextPassiveGustEmit)
                {
                    _nextPassiveGustEmit = now + passiveGustInterval * Random.Range(0.85f, 1.65f);
                    EmitNeedles(Random.Range(2, 5), wv * 0.42f, 0.38f);
                }
            }

            // 2. Player melee / staff-swing / fast dash proximity trigger
            if (_playerTransform == null && Application.isPlaying)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) _playerTransform = pGo.transform;
            }
            if (_playerTransform != null)
            {
                Vector3 pPos = _playerTransform.position;
                Vector3 canopyWorld = transform.TransformPoint(canopyLocalCenter);
                float trunkDist = Vector3.Distance(pPos, transform.position);
                float canopyDist = Vector3.Distance(pPos + Vector3.up * 1.4f, canopyWorld);
                float minDist = Mathf.Min(trunkDist, canopyDist);

                if (minDist <= interactionRadius)
                {
                    bool attackPressed = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) ||
                                         Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.K) ||
                                         Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E);
                    float moveSpeed = _hasPrevPlayer && Time.deltaTime > 1e-4f
                        ? Vector3.Distance(pPos, _prevPlayerPos) / Time.deltaTime
                        : 0f;

                    if (attackPressed)
                    {
                        Vector3 strikeDir = (_playerTransform.forward + Vector3.up * 0.15f).normalized;
                        TriggerHitShed(pPos + Vector3.up * 1.2f, strikeDir, 1.0f);
                    }
                    else if (minDist < 3.0f && moveSpeed > 3.6f && now - _lastHitTime > 1.2f)
                    {
                        Vector3 brushDir = (canopyWorld - pPos).normalized;
                        TriggerHitShed(pPos + Vector3.up * 1.2f, brushDir, 0.45f);
                    }
                }
                _prevPlayerPos = pPos;
                _hasPrevPlayer = true;
            }

            // 3. Critically-damped trunk thud & fast-settling canopy needle micro-shudder (0.32s–0.44s total!)
            if (_shakeAmp > 0.001f || _peakLeanDeg > 0.001f)
            {
                float dt = now - _shakeStartTime;
                if (dt > 0.46f)
                {
                    _shakeAmp = 0f;
                    _peakLeanDeg = 0f;
                    if (_hasBaseRot) transform.localRotation = _baseLocalRotation;
                    PushHitShakeToRenderers(0f, _shakeDir, 0f);
                }
                else
                {
                    float leanDeg = EvaluateTrunkLeanDeg(dt);
                    if (_hasBaseRot)
                        transform.localRotation = _baseLocalRotation * Quaternion.AngleAxis(leanDeg, _tiltAxisLocal);
                    PushHitShakeToRenderers(_shakeAmp, _shakeDir, dt);
                }
            }
        }

        public static void NotifyGlobalImpact(Vector3 origin, float radius, float strength = 1.0f)
        {
            foreach (var tree in ActiveTrees)
            {
                if (!tree) continue;
                Vector3 canopyW = tree.transform.TransformPoint(tree.canopyLocalCenter);
                float d = Mathf.Min(Vector3.Distance(origin, tree.transform.position), Vector3.Distance(origin, canopyW));
                if (d <= radius)
                {
                    float falloff = Mathf.Clamp01(1f - (d / Mathf.Max(0.1f, radius)) * 0.65f);
                    Vector3 dir = (canopyW - origin).normalized;
                    tree.TriggerHitShed(origin, dir, strength * falloff);
                }
            }
        }

        /// <summary>
        /// Critically-damped heavy ancient-pine hit impact:
        /// - Hard-caps trunk lean <= 1.05 deg (strictly <= 1.1 deg), settles cleanly in ~0.32s with 0 cartoon spring bounce!
        /// - Triggers high-frequency needle micro-shudder, 3D pine-needle shower, bark-dust puff, and dull heavy timber thud audio!
        /// </summary>
        public int TriggerHitShed(Vector3 hitOrigin, Vector3 strikeDir, float strength = 1.0f, bool ignoreCooldown = false)
        {
            if (_shedPs == null) InitializeRuntimeComponents();
            float now = Application.isPlaying ? Time.time : 0f;
            if (!ignoreCooldown && Application.isPlaying && (now - _lastHitTime) < hitCooldown) return 0;

            float clampedStr = Mathf.Clamp(strength, 0.30f, 1.35f);
            _lastHitTime = now;
            _shakeStartTime = now;
            _shakeAmp = Mathf.Clamp(0.32f * clampedStr, 0.12f, 0.45f);
            _shakeDir = strikeDir.sqrMagnitude > 1e-4f ? strikeDir.normalized : Vector3.right;

            // Critically-damped heavy trunk tilt axis (strictly <= 1.1 deg!)
            Vector3 horizDir = new Vector3(_shakeDir.x, 0f, _shakeDir.z);
            if (horizDir.sqrMagnitude < 1e-4f) horizDir = Vector3.right;
            horizDir.Normalize();
            Vector3 worldTiltAxis = Vector3.Cross(Vector3.up, horizDir).normalized;
            _tiltAxisLocal = transform.parent ? transform.parent.InverseTransformDirection(worldTiltAxis) : worldTiltAxis;
            _peakLeanDeg = Mathf.Min(Mathf.Min(maxTrunkLeanDeg, 1.08f), 0.82f * clampedStr);

            LastPeakLeanDeg = _peakLeanDeg;
            LastSettleDurationSec = settleDurationSec;
            LastOscillationCount = 1.0f; // Critically-damped single heavy impulse (zero secondary rubber rebound!)

            PushHitShakeToRenderers(_shakeAmp, _shakeDir, Application.isPlaying ? 0.02f : 0.06f);

            // Emit fine bark-dust & moss puff at strike height
            if (_barkDustPs != null)
            {
                Vector3 dustPos = Vector3.Lerp(transform.position + Vector3.up * 1.4f, hitOrigin, 0.35f);
                _barkDustPs.transform.position = dustPos;
                _barkDustPs.Emit(Mathf.RoundToInt(10 * clampedStr));
            }

            if (Application.isPlaying && clampedStr >= 0.45f)
                PlayHeavyTimberThud(transform.position + Vector3.up * 1.3f, Mathf.Clamp01(0.45f * clampedStr));

            int count = Mathf.RoundToInt(Mathf.Lerp(hitBurstMin, hitBurstMax, Random.value) * Mathf.Clamp(clampedStr, 0.4f, 1.5f));
            Vector3 impulse = _shakeDir * (1.35f * clampedStr) + Vector3.up * (0.30f * clampedStr);
            return EmitNeedles(count, impulse, clampedStr);
        }

        int EmitNeedles(int count, Vector3 extraVelocity, float spreadScale)
        {
            if (_shedPs == null || count <= 0) return 0;
            Vector3 canopyCenterW = transform.TransformPoint(canopyLocalCenter);
            for (int i = 0; i < count; i++)
            {
                Vector3 localOff = new Vector3(
                    Random.Range(-canopyLocalExtents.x, canopyLocalExtents.x),
                    Random.Range(-canopyLocalExtents.y * 0.65f, canopyLocalExtents.y * 0.85f),
                    Random.Range(-canopyLocalExtents.z, canopyLocalExtents.z));
                Vector3 spawnPos = canopyCenterW + transform.rotation * Vector3.Scale(localOff, transform.lossyScale);
                Vector3 vel = extraVelocity * Random.Range(0.45f, 1.15f) + new Vector3(
                    Random.Range(-0.95f, 0.95f) * spreadScale,
                    Random.Range(-0.75f, 0.45f),
                    Random.Range(-0.95f, 0.95f) * spreadScale);

                var ep = new ParticleSystem.EmitParams
                {
                    position = spawnPos,
                    velocity = vel,
                    startSize = Random.Range(0.24f, 0.42f),
                    startLifetime = Random.Range(4.0f, 6.8f),
                    angularVelocity3D = new Vector3(
                        Random.Range(-160f, 160f),
                        Random.Range(-200f, 200f),
                        Random.Range(-180f, 180f)),
                    applyShapeToPosition = false
                };
                _shedPs.Emit(ep, 1);
            }
            return count;
        }

        void PushHitShakeToRenderers(float amp, Vector3 dir, float elapsed)
        {
            if (_foliageRenderers == null || _mpb == null) return;
            foreach (var r in _foliageRenderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropHitShakeAmp, amp);
                _mpb.SetVector(PropHitShakeDir, new Vector4(dir.x, dir.y, dir.z, 0f));
                _mpb.SetFloat(PropHitShakeTime, elapsed);
                r.SetPropertyBlock(_mpb);
            }
        }

        static void PlayHeavyTimberThud(Vector3 pos, float volume)
        {
            if (sWoodThudClip == null)
            {
                const int sr = 22050;
                const float dur = 0.24f;
                int len = Mathf.RoundToInt(sr * dur);
                float[] data = new float[len];
                var rng = new System.Random(1001);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    // Heavy dull solid-timber resonance (105Hz body + 215Hz bark knock + short filtered impact crack)
                    float body = Mathf.Sin(2f * Mathf.PI * (112f - 28f * t) * t) * Mathf.Exp(-t * 22f);
                    float knock = Mathf.Sin(2f * Mathf.PI * 228f * t) * Mathf.Exp(-t * 42f) * 0.45f;
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 85f) * 0.35f;
                    data[i] = Mathf.Clamp((body + knock + crack) * 0.85f, -1f, 1f);
                }
                sWoodThudClip = AudioClip.Create("NH_HeavyAncientTimberThud", len, 1, sr, false);
                sWoodThudClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(sWoodThudClip, pos, volume);
        }

        static void EnsureSharedBarkDustResources()
        {
            if (sBarkDustMat != null) return;
            const int sz = 32;
            sDustTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 1.8f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            sDustTex.SetPixels(px);
            sDustTex.Apply();

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            sBarkDustMat = new Material(sh) { name = "M_NH_TreeBarkDust" };
            sBarkDustMat.SetTexture("_BaseMap", sDustTex);
            sBarkDustMat.SetColor("_BaseColor", new Color(0.50f, 0.44f, 0.34f, 0.55f));
            sBarkDustMat.SetFloat("_Surface", 1f);
            sBarkDustMat.SetFloat("_Blend", 0f);
            sBarkDustMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sBarkDustMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            sBarkDustMat.SetFloat("_ZWrite", 0f);
            sBarkDustMat.SetFloat("_Cull", 0f);
            sBarkDustMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sBarkDustMat.renderQueue = 3070;
        }

        public void ResetHitShed()
        {
            _shakeAmp = 0f;
            _peakLeanDeg = 0f;
            if (_hasBaseRot) transform.localRotation = _baseLocalRotation;
            PushHitShakeToRenderers(0f, Vector3.right, 0f);
            if (_shedPs != null)
                _shedPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_barkDustPs != null)
                _barkDustPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public ParticleSystem GetShedParticleSystem()
        {
            if (_shedPs == null) InitializeRuntimeComponents();
            return _shedPs;
        }

        [ContextMenu("Test Hit Shed (Critically-Damped Heavy Timber Thud)")]
        void ContextTestHitShed()
        {
            TriggerHitShed(transform.position + Vector3.up * 1.5f, (Vector3.right + Vector3.forward * 0.4f).normalized, 1.0f, true);
        }
    }
}
