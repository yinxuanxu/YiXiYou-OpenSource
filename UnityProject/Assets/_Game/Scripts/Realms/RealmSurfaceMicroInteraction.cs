using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V31 3A Player Surface Micro-Interaction & Material-Aware Footstep Engine:
    /// - Pushes _NH_PlayerPos shader global in ALL 3 Acts (parts grass, ferns & Underworld spider lilies physically!)
    /// - Tracks player footsteps by stride distance & ground raycast surface classification:
    ///   * Snow (T5 FrostPeak): pooled URP DecalProjector boot impressions + cold snow-kick puffs + snow crunch SFX
    ///   * Water / Wet Puddles (Underworld, T6, T7): expanding concentric water-ripple rings + splash droplets + water SFX
    ///   * Volcanic Ash (T4): warm ember-ash dust puffs + volcanic cinder crunch SFX
    ///   * Wood Bridge (T3/Galleries): hollow ancient-timber bridge thud SFX + subtle dust
    ///   * Wet Basalt / Dry Granite: crisp material-matched stone boot SFX + micro dust puff
    /// - Zero external audio assets needed; 100% pooled & cleanly disposed on OnDestroy (zero scene leak warnings).
    /// </summary>
    public class RealmSurfaceMicroInteraction : MonoBehaviour
    {
        public enum SurfaceKind
        {
            DryStone,
            WetStone,
            WoodBridge,
            Snow,
            Water,
            VolcanicAsh
        }

        [Header("Act Defaults")]
        public SurfaceKind defaultSurface = SurfaceKind.DryStone;
        public bool isUnderworldAct = false;
        public bool isAct3MultiTier = false;

        [Header("Stride & Interaction Tuning")]
        [Range(0.45f, 1.5f)] public float strideDistance = 0.86f;
        [Range(0.5f, 2.2f)] public float foliageBendRadius = 1.25f;
        [Range(0f, 0.8f)] public float footstepVolume = 0.34f;
        public Material snowFootprintDecalMat;

        static readonly int PropPlayerPos = Shader.PropertyToID("_NH_PlayerPos");
        static readonly Dictionary<SurfaceKind, AudioClip[]> s_StepClips = new Dictionary<SurfaceKind, AudioClip[]>();

        Transform playerTr;
        Vector3 lastPos;
        bool hasLastPos;
        float strideAccum;
        bool leftFootNext = true;
        AudioSource stepAudio;
        bool yieldAudioToSystemFootsteps;
        float sysCheckTimer;

        // Pooled water ripple rings
        struct RippleSlot
        {
            public GameObject go;
            public Material mat;
            public float age;
            public float maxAge;
            public float maxScale;
            public bool active;
        }
        readonly List<RippleSlot> ripplePool = new List<RippleSlot>();
        int rippleCursor;

        // Pooled snow footprints (URP DecalProjector or flush quad fallback)
        struct PrintSlot
        {
            public GameObject go;
            public DecalProjector decal;
            public float age;
            public float maxAge;
            public bool active;
        }
        readonly List<PrintSlot> printPool = new List<PrintSlot>();
        int printCursor;

        // Pooled footstep micro-puff ParticleSystems (snow / splash / ash / dust)
        ParticleSystem snowPuffPS;
        ParticleSystem splashPuffPS;
        ParticleSystem dustPuffPS;
        ParticleSystem emberPuffPS;

        Transform poolRoot;
        readonly List<UnityEngine.Object> ownedRuntimeObjects = new List<UnityEngine.Object>();

        void Start()
        {
            if (!Application.isPlaying) return;

            CheckSystemFootstepDirector();

            stepAudio = gameObject.AddComponent<AudioSource>();
            stepAudio.playOnAwake = false;
            stepAudio.loop = false;
            stepAudio.spatialBlend = 0.25f;
            stepAudio.volume = footstepVolume;

            if (!yieldAudioToSystemFootsteps)
                EnsureStepAudioClips();
            BuildRuntimePools();
        }

        void CheckSystemFootstepDirector()
        {
            // V32 Audio Deduplication: If Session B's SurfaceFootstepDirector (48kHz Session D Foley!) is active,
            // keep 100% of our visual snow footprints / water ripples / ash sparks / grass parting, and mute our duplicate procedural step audio!
            var sys = Zaomeng.Systems.Audio.SurfaceFootstepDirector.Instance
                   ?? FindObjectOfType<Zaomeng.Systems.Audio.SurfaceFootstepDirector>(false);
            yieldAudioToSystemFootsteps = (sys != null && sys.isActiveAndEnabled);
        }

        void OnDestroy()
        {
            if (poolRoot) Destroy(poolRoot.gameObject);
            foreach (var obj in ownedRuntimeObjects)
                if (obj) Destroy(obj);
            ownedRuntimeObjects.Clear();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (MainMenu.IsOpen) return;

            sysCheckTimer += Time.deltaTime;
            if (sysCheckTimer >= 2.0f)
            {
                sysCheckTimer = 0f;
                CheckSystemFootstepDirector();
            }

            if (!playerTr)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo)
                {
                    playerTr = pGo.transform;
                    lastPos = playerTr.position;
                    hasLastPos = true;
                }
                else return;
            }

            Vector3 p = playerTr.position;

            // Always push _NH_PlayerPos so grass, ferns AND Underworld spider lilies part smoothly around Wukong!
            if (NineHeavenWindField.Instance == null)
                Shader.SetGlobalVector(PropPlayerPos, new Vector4(p.x, p.y, p.z, foliageBendRadius));

            // Advance active ripples & footprints
            float dt = Time.deltaTime;
            UpdateRipples(dt);
            UpdateFootprints(dt);

            if (!hasLastPos)
            {
                lastPos = p;
                hasLastPos = true;
                return;
            }

            Vector3 delta = p - lastPos;
            lastPos = p;
            float horizMove = new Vector2(delta.x, delta.z).magnitude;
            // Ignore teleports / portal warps (> 4.5m in one frame)
            if (horizMove > 4.5f)
            {
                strideAccum = 0f;
                return;
            }

            if (horizMove > 0.002f)
            {
                strideAccum += horizMove;
                if (strideAccum >= strideDistance)
                {
                    strideAccum -= strideDistance;
                    TriggerFootstep(p, playerTr.forward, horizMove / Mathf.Max(dt, 0.005f));
                }
            }
        }

        void TriggerFootstep(Vector3 playerPos, Vector3 forward, float speed)
        {
            // Raycast straight beneath player to verify grounded & classify exact material/zone
            Vector3 probeOrigin = playerPos + Vector3.up * 0.75f;
            if (!Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit hit, 1.85f, ~0, QueryTriggerInteraction.Ignore))
                return;

            SurfaceKind surf = ClassifySurface(hit, playerPos);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float sideSign = leftFootNext ? -1f : 1f;
            leftFootNext = !leftFootNext;

            Vector3 footPos = hit.point + right * (sideSign * 0.14f);

            // 1. Play randomized material-aware procedural footstep SFX ONLY if Session B SurfaceFootstepDirector is NOT active (zero double-step!)
            if (!yieldAudioToSystemFootsteps)
            {
                EnsureStepAudioClips();
                if (stepAudio && s_StepClips.TryGetValue(surf, out var clips) && clips != null && clips.Length > 0)
                {
                    var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                    stepAudio.pitch = UnityEngine.Random.Range(0.92f, 1.08f) * Mathf.Clamp(0.92f + speed * 0.025f, 0.90f, 1.15f);
                    stepAudio.PlayOneShot(clip, footstepVolume * Mathf.Clamp(0.75f + speed * 0.05f, 0.65f, 1.15f));
                }
            }

            // 2. Spawn surface-matched visual micro-interaction!
            switch (surf)
            {
                case SurfaceKind.Snow:
                    SpawnSnowFootprint(footPos, hit.normal, forward);
                    EmitPuff(snowPuffPS, footPos + Vector3.up * 0.05f, 8);
                    break;
                case SurfaceKind.Water:
                    SpawnWaterRipple(footPos + Vector3.up * 0.025f, 0.75f);
                    EmitPuff(splashPuffPS, footPos + Vector3.up * 0.04f, 9);
                    break;
                case SurfaceKind.WetStone:
                    if (UnityEngine.Random.value < 0.45f)
                        SpawnWaterRipple(footPos + Vector3.up * 0.02f, 0.45f);
                    EmitPuff(splashPuffPS, footPos + Vector3.up * 0.03f, 3);
                    break;
                case SurfaceKind.VolcanicAsh:
                    EmitPuff(emberPuffPS, footPos + Vector3.up * 0.05f, 7);
                    break;
                default:
                    EmitPuff(dustPuffPS, footPos + Vector3.up * 0.04f, 4);
                    break;
            }
        }

        SurfaceKind ClassifySurface(RaycastHit hit, Vector3 pos)
        {
            string goName = hit.collider ? hit.collider.gameObject.name.ToLowerInvariant() : "";
            string matName = "";
            var r = hit.collider ? hit.collider.GetComponent<Renderer>() : null;
            if (r && r.sharedMaterial) matName = r.sharedMaterial.name.ToLowerInvariant();

            if (goName.Contains("water") || goName.Contains("river") || goName.Contains("puddle") || matName.Contains("water") || matName.Contains("river"))
                return SurfaceKind.Water;
            if (goName.Contains("snow") || goName.Contains("frost") || matName.Contains("snow") || matName.Contains("frost"))
                return SurfaceKind.Snow;
            if (goName.Contains("wood") || goName.Contains("bridge") || goName.Contains("plank") || goName.Contains("timber") || matName.Contains("wood") || matName.Contains("bark"))
                return SurfaceKind.WoodBridge;
            if (goName.Contains("lava") || goName.Contains("volc") || goName.Contains("magma") || matName.Contains("volc") || matName.Contains("char"))
                return SurfaceKind.VolcanicAsh;

            // Altitude-based biome fallback for Act 3 (T3..T9, aligned strictly to NineHeavenURPRealmController altitudes)
            if (isAct3MultiTier)
            {
                float y = pos.y;
                if (y >= 380f && y < 520f) return SurfaceKind.Snow;        // T5 FrostPeak (415m)
                if (y >= 260f && y < 380f) return SurfaceKind.VolcanicAsh; // T4 FlameBeacon (305m)
                if (y >= 520f && y < 670f) return SurfaceKind.Water;       // T6 ThunderMarsh rain-slick mirror deck (565m)
                if (y >= 670f && y < 810f) return SurfaceKind.WetStone;    // T7 JadeCourt (735m)
                if (y >= 140f && y < 260f) return SurfaceKind.DryStone;    // T3 JianmuForest (185m)
                return SurfaceKind.DryStone;
            }

            if (isUnderworldAct)
            {
                // Underworld S2 is volcanic cliff; rest is damp dark basalt / shallow waterline
                if (pos.y > -64f && pos.y < -42f) return SurfaceKind.VolcanicAsh;
                return SurfaceKind.WetStone;
            }

            return defaultSurface;
        }

        void BuildRuntimePools()
        {
            poolRoot = new GameObject("V31_MicroInteractionPool").transform;
            poolRoot.SetParent(transform, false);

            // 1. Procedural soft ring texture for water ripples
            var ringTex = CreateRippleTexture(128);
            ownedRuntimeObjects.Add(ringTex);
            var shPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");

            for (int i = 0; i < 16; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"WaterRipple_{i}";
                var col = q.GetComponent<Collider>();
                if (col) Destroy(col);
                q.transform.SetParent(poolRoot, false);
                q.SetActive(false);

                var mt = new Material(shPart);
                mt.SetTexture("_BaseMap", ringTex);
                mt.SetColor("_BaseColor", new Color(0.75f, 0.88f, 0.96f, 0.55f));
                mt.SetFloat("_Surface", 1f);
                mt.SetFloat("_Blend", 0f);
                mt.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mt.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mt.SetInt("_ZWrite", 0);
                mt.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mt.renderQueue = 3020;
                q.GetComponent<Renderer>().sharedMaterial = mt;
                q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ownedRuntimeObjects.Add(mt);

                ripplePool.Add(new RippleSlot { go = q, mat = mt, active = false });
            }

            // 2. Pooled Snow Footprints (URP DecalProjector when snowFootprintDecalMat is wired, else flush quad)
            for (int i = 0; i < 28; i++)
            {
                var fp = new GameObject($"SnowFootprint_{i}");
                fp.transform.SetParent(poolRoot, false);
                fp.SetActive(false);
                DecalProjector dp = null;
                if (snowFootprintDecalMat != null)
                {
                    dp = fp.AddComponent<DecalProjector>();
                    dp.material = snowFootprintDecalMat;
                    dp.size = new Vector3(0.24f, 0.36f, 0.45f);
                    dp.fadeFactor = 0.85f;
                    dp.drawDistance = 42f;
                }
                printPool.Add(new PrintSlot { go = fp, decal = dp, active = false });
            }

            // 3. Micro-puff ParticleSystems (snow powder, water splash, volcanic ember-ash, subtle stone dust)
            var dotTex = CreateSoftDotTexture(64);
            ownedRuntimeObjects.Add(dotTex);
            snowPuffPS   = CreateMicroPuff("StepSnowPuff",   shPart, dotTex, new Color(0.92f, 0.96f, 1.00f, 0.65f), 0.14f, 1.15f, 0.65f, 0.45f);
            splashPuffPS = CreateMicroPuff("StepSplashPuff", shPart, dotTex, new Color(0.76f, 0.90f, 0.98f, 0.58f), 0.08f, 1.45f, 0.42f, 1.20f);
            dustPuffPS   = CreateMicroPuff("StepDustPuff",   shPart, dotTex, new Color(0.68f, 0.65f, 0.58f, 0.32f), 0.16f, 0.72f, 0.55f, 0.18f);
            emberPuffPS  = CreateMicroPuff("StepEmberPuff",  shPart, dotTex, new Color(1.00f, 0.54f, 0.18f, 0.72f), 0.09f, 1.25f, 0.70f, -0.15f);
        }

        ParticleSystem CreateMicroPuff(string nm, Shader sh, Texture2D tex, Color col, float size, float speed, float life, float grav)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(poolRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.25f);
            main.startColor = col;
            main.gravityModifier = grav;
            main.maxParticles = 96;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.10f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(col.a, 0.18f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            var mt = new Material(sh);
            mt.SetTexture("_BaseMap", tex);
            mt.SetColor("_BaseColor", Color.white);
            mt.SetFloat("_Surface", 1f);
            mt.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mt.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mt.SetInt("_ZWrite", 0);
            mt.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mt.renderQueue = 3040;
            pr.sharedMaterial = mt;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ownedRuntimeObjects.Add(mt);
            return ps;
        }

        void EmitPuff(ParticleSystem ps, Vector3 pos, int count)
        {
            if (!ps) return;
            ps.transform.position = pos;
            ps.Emit(count);
        }

        void SpawnWaterRipple(Vector3 pos, float maxScale)
        {
            if (ripplePool.Count == 0) return;
            int idx = rippleCursor % ripplePool.Count;
            rippleCursor++;
            var s = ripplePool[idx];
            s.go.transform.position = pos;
            s.go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            s.go.transform.localScale = Vector3.one * 0.14f;
            s.go.SetActive(true);
            s.age = 0f;
            s.maxAge = 1.05f;
            s.maxScale = maxScale;
            s.active = true;
            ripplePool[idx] = s;
        }

        void UpdateRipples(float dt)
        {
            for (int i = 0; i < ripplePool.Count; i++)
            {
                var s = ripplePool[i];
                if (!s.active) continue;
                s.age += dt;
                if (s.age >= s.maxAge)
                {
                    s.active = false;
                    s.go.SetActive(false);
                    ripplePool[i] = s;
                    continue;
                }
                float t = s.age / s.maxAge;
                float sc = Mathf.Lerp(0.14f, s.maxScale, 1f - Mathf.Pow(1f - t, 2.2f));
                s.go.transform.localScale = new Vector3(sc, sc, 1f);
                float a = Mathf.Sin(Mathf.Min(1f, t * 4f) * Mathf.PI * 0.5f) * (1f - t) * 0.58f;
                s.mat.SetColor("_BaseColor", new Color(0.76f, 0.90f, 0.98f, a));
                ripplePool[i] = s;
            }
        }

        void SpawnSnowFootprint(Vector3 pos, Vector3 normal, Vector3 forward)
        {
            if (printPool.Count == 0 || snowFootprintDecalMat == null) return;
            int idx = printCursor % printPool.Count;
            printCursor++;
            var s = printPool[idx];
            if (!s.decal) return;
            s.go.transform.position = pos + normal * 0.08f;
            Vector3 fwdProj = Vector3.ProjectOnPlane(forward, normal);
            if (fwdProj.sqrMagnitude < 1e-4f) fwdProj = Vector3.forward;
            // URP DecalProjector projects along local +Z, with +Y as top of texture
            s.go.transform.rotation = Quaternion.LookRotation(-normal, fwdProj.normalized);
            s.decal.fadeFactor = 0.85f;
            s.go.SetActive(true);
            s.age = 0f;
            s.maxAge = 16.0f;
            s.active = true;
            printPool[idx] = s;
        }

        void UpdateFootprints(float dt)
        {
            for (int i = 0; i < printPool.Count; i++)
            {
                var s = printPool[i];
                if (!s.active) continue;
                s.age += dt;
                if (s.age >= s.maxAge)
                {
                    s.active = false;
                    s.go.SetActive(false);
                    printPool[i] = s;
                    continue;
                }
                if (s.decal && s.age > s.maxAge * 0.7f)
                {
                    float ft = (s.age - s.maxAge * 0.7f) / (s.maxAge * 0.3f);
                    s.decal.fadeFactor = Mathf.Lerp(0.85f, 0f, ft);
                }
                printPool[i] = s;
            }
        }

        static Texture2D CreateRippleTexture(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var cols = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float v = (y / (float)(n - 1)) * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float u = (x / (float)(n - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ring1 = Mathf.Exp(-Mathf.Pow((r - 0.78f) * 11f, 2f));
                    float ring2 = Mathf.Exp(-Mathf.Pow((r - 0.48f) * 12f, 2f)) * 0.55f;
                    float a = Mathf.Clamp01(ring1 + ring2) * (1f - Mathf.SmoothStep(0.90f, 1.0f, r));
                    cols[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        static Texture2D CreateSoftDotTexture(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var cols = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float v = (y / (float)(n - 1)) * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float u = (x / (float)(n - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.0f);
                    cols[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        static void EnsureStepAudioClips()
        {
            if (s_StepClips.Count > 0) return;
            foreach (SurfaceKind kind in Enum.GetValues(typeof(SurfaceKind)))
            {
                var arr = new AudioClip[3];
                for (int v = 0; v < 3; v++)
                    arr[v] = SynthesizeFootstep(kind, v);
                s_StepClips[kind] = arr;
            }
        }

        static AudioClip SynthesizeFootstep(SurfaceKind kind, int variant)
        {
            const int sr = 24000;
            float dur = kind == SurfaceKind.Water ? 0.28f : (kind == SurfaceKind.Snow ? 0.22f : 0.16f);
            int n = Mathf.CeilToInt(sr * dur);
            var data = new float[n];
            var rng = new System.Random((int)kind * 997 + variant * 131 + 31);

            float lp = 0f, lp2 = 0f;
            float hpPrev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sample = 0f;

                switch (kind)
                {
                    case SurfaceKind.Snow:
                        // Crisp squeaky granular snow crunch (bandpass ~1.8kHz + soft low thump)
                        lp += (white - lp) * 0.36f;
                        float crunch = lp - lp2;
                        lp2 += (lp - lp2) * 0.18f;
                        float grain = 0.55f + 0.45f * Mathf.Sin(t * 240f + variant * 2.1f);
                        float envS = Mathf.Pow(Mathf.Sin(Mathf.Min(1f, t / dur) * Mathf.PI), 0.7f) * Mathf.Exp(-t * 11f);
                        sample = (crunch * 1.45f * grain + Mathf.Sin(t * 2f * Mathf.PI * 88f) * 0.18f * Mathf.Exp(-t * 28f)) * envS;
                        break;

                    case SurfaceKind.Water:
                        // Wet splash burst + high liquid droplets
                        lp += (white - lp) * 0.48f;
                        float splash = lp - hpPrev * 0.55f;
                        hpPrev = lp;
                        float drop = Mathf.Sin(t * 2f * Mathf.PI * (780f + t * 2200f)) * Mathf.Exp(-t * 24f) * 0.16f;
                        float envW = (1f - Mathf.Exp(-t * 95f)) * Mathf.Exp(-t * 9.5f);
                        sample = (splash * 0.95f + drop) * envW;
                        break;

                    case SurfaceKind.WoodBridge:
                        // Hollow resonant wooden bridge thump (115Hz + 230Hz body + dry scuff)
                        lp += (white - lp) * 0.16f;
                        float thud = Mathf.Sin(t * 2f * Mathf.PI * (112f + variant * 9f)) * 0.52f * Mathf.Exp(-t * 26f)
                                   + Mathf.Sin(t * 2f * Mathf.PI * (228f + variant * 14f)) * 0.24f * Mathf.Exp(-t * 36f);
                        sample = thud + lp * 0.38f * Mathf.Exp(-t * 22f);
                        break;

                    case SurfaceKind.VolcanicAsh:
                        // Gritty cinder crunch + dry gravel scrape
                        lp += (white - lp) * 0.44f;
                        float grit = (lp - lp2) * (0.6f + 0.4f * Mathf.Sin(t * 310f));
                        lp2 += (lp - lp2) * 0.14f;
                        sample = (grit * 1.25f + Mathf.Sin(t * 2f * Mathf.PI * 95f) * 0.25f * Mathf.Exp(-t * 34f)) * Mathf.Exp(-t * 15f);
                        break;

                    case SurfaceKind.WetStone:
                        // Crisp wet basalt boot slap + subtle damp splash tail
                        lp += (white - lp) * 0.32f;
                        float tapW = Mathf.Sin(t * 2f * Mathf.PI * (145f + variant * 12f)) * 0.38f * Mathf.Exp(-t * 42f);
                        float slap = (white - lp) * 0.48f * Mathf.Exp(-t * 24f);
                        sample = tapW + slap + lp * 0.28f * Mathf.Exp(-t * 16f);
                        break;

                    default: // DryStone
                        // Crisp ancient granite flagstone boot tap
                        lp += (white - lp) * 0.24f;
                        float tap = Mathf.Sin(t * 2f * Mathf.PI * (158f + variant * 14f)) * 0.42f * Mathf.Exp(-t * 46f);
                        float scuff = (white - lp) * 0.32f * Mathf.Exp(-t * 32f);
                        sample = tap + scuff;
                        break;
                }
                data[i] = Mathf.Clamp(sample * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create($"Step_{kind}_{variant}", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
