using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V25 3A Physically-Grounded Living Subterranean Environment for Act 1 Underworld_URP_Candidate:
    /// - Z0 WheelHall & Naihe Bridge: low gliding Naihe River cold mist + breathing porch lantern warmth
    /// - Z1 S1 Lantern Stairs: drifting dim cavern dust motes + gentle lantern flame breathing
    /// - Z2 S2 Molten Cliff: rising molten embers + volcanic ash + breathing magma light
    /// - Z3 S3 Glacial Ice & Karma Mirror: sub-zero falling frost crystals + mirror spectral motes
    /// - Z4 S4 Ghost Gate Skylight: sparkling heavenly sun-dust motes inside the skylight shaft guiding to Act 2!
    /// </summary>
    public class UnderworldLivingEnvironment : MonoBehaviour
    {
        public Vector3 wheelHallOrigin = Vector3.zero;
        public bool autoInitializeOnStart = true;

        static Texture2D sDiscTex, sSparkTex;
        static Material sEmberMat, sAshMat, sFrostMat, sMistMat, sHeavenMoteMat;

        readonly List<ParticleSystem> systems = new List<ParticleSystem>();
        readonly List<LightEntry> breatheLights = new List<LightEntry>();
        bool initialized;

        struct LightEntry
        {
            public Light light;
            public float baseIntensity;
            public Vector3 baseLocalPos;
            public float seed;
            public float amp;
        }

        static Vector3 Foot(int i)
        {
            int dir = i % 2 == 0 ? 1 : -1;
            return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
        }

        void Start()
        {
            if (autoInitializeOnStart && !initialized)
                InitializeEnvironment();
        }

        public void InitializeEnvironment()
        {
            if (initialized) return;
            initialized = true;

            EnsureMaterials();

            var old = transform.Find("UW_LivingEnv_Runtime");
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var host = new GameObject("UW_LivingEnv_Runtime").transform;
            host.SetParent(transform, false);

            systems.Clear();
            breatheLights.Clear();

            // Z0: WheelHall & Naihe Bridge low cold mist drifting gently over Naihe River
            var hall = GameObject.Find("WheelHallLit");
            Vector3 hp = hall ? hall.transform.position : wheelHallOrigin;
            systems.Add(MakeEmitter(host, "UW_Z0_NaiRiverMist", hp + new Vector3(14f, 1.4f, 0f), new Vector3(18f, 1.4f, 22f),
                sMistMat, rate: 11f, maxP: 65, lifeMin: 5.5f, lifeMax: 8.5f, speedMin: 0.25f, speedMax: 0.65f,
                sizeMin: 1.6f, sizeMax: 3.4f, grav: -0.02f, force: new Vector3(0.18f, 0.04f, 0.35f),
                c1: new Color(0.46f, 0.64f, 0.80f, 0.16f), c2: new Color(0.32f, 0.48f, 0.65f, 0.10f)));

            // Z1: S1 Lantern Stairs floating cavern dust motes
            systems.Add(MakeEmitter(host, "UW_Z1_LanternDustMotes", Foot(2) + new Vector3(0f, 2.4f, -1.5f), new Vector3(14f, 5.5f, 14f),
                sHeavenMoteMat, rate: 16f, maxP: 90, lifeMin: 4.5f, lifeMax: 7.5f, speedMin: 0.06f, speedMax: 0.22f,
                sizeMin: 0.03f, sizeMax: 0.075f, grav: -0.01f, force: new Vector3(0.08f, 0.06f, 0.04f),
                c1: new Color(1.0f, 0.78f, 0.42f, 0.72f), c2: new Color(0.55f, 0.75f, 0.95f, 0.55f)));

            // Z2: S2 Molten Cliff rising volcanic embers & drifting ash (strong physical fire atmosphere!)
            Vector3 z2Center = Foot(6) + new Vector3(0f, 0.8f, -1.5f);
            systems.Add(MakeEmitter(host, "UW_Z2_MoltenEmbers", z2Center, new Vector3(14f, 2.5f, 14f),
                sEmberMat, rate: 42f, maxP: 210, lifeMin: 2.2f, lifeMax: 4.4f, speedMin: 0.85f, speedMax: 2.20f,
                sizeMin: 0.035f, sizeMax: 0.095f, grav: -0.26f, force: new Vector3(0.28f, 0.95f, -0.18f),
                c1: new Color(2.8f, 0.95f, 0.18f, 1.0f), c2: new Color(1.8f, 0.35f, 0.05f, 0.9f)));
            systems.Add(MakeEmitter(host, "UW_Z2_VolcanicAsh", z2Center + Vector3.up * 2.2f, new Vector3(16f, 5f, 16f),
                sAshMat, rate: 16f, maxP: 95, lifeMin: 4.0f, lifeMax: 7.0f, speedMin: 0.15f, speedMax: 0.45f,
                sizeMin: 0.04f, sizeMax: 0.10f, grav: -0.04f, force: new Vector3(0.22f, 0.28f, -0.12f),
                c1: new Color(0.25f, 0.22f, 0.22f, 0.55f), c2: new Color(0.45f, 0.26f, 0.18f, 0.42f)));

            // Z3: S3 Glacial Ice & Karma Mirror fine cold frost crystals + mirror spectral shimmer
            Vector3 z3Center = Foot(11) + new Vector3(0f, 3.6f, -1.5f);
            systems.Add(MakeEmitter(host, "UW_Z3_GlacialFrostCrystals", z3Center, new Vector3(14f, 6.0f, 12f),
                sFrostMat, rate: 34f, maxP: 180, lifeMin: 3.8f, lifeMax: 6.8f, speedMin: 0.12f, speedMax: 0.38f,
                sizeMin: 0.025f, sizeMax: 0.068f, grav: 0.06f, force: new Vector3(-0.18f, -0.15f, 0.10f),
                c1: new Color(0.76f, 0.94f, 1.0f, 0.85f), c2: new Color(0.48f, 0.78f, 0.98f, 0.65f)));

            // Z4: S4 Ghost Gate Skylight sparkling heavenly dust motes pouring down through Ghost Gate!
            Vector3 z4Center = Foot(16) + new Vector3(0f, 3.8f, 0f);
            systems.Add(MakeEmitter(host, "UW_Z4_HeavenSkylightMotes", z4Center, new Vector3(10f, 7.5f, 10f),
                sHeavenMoteMat, rate: 36f, maxP: 180, lifeMin: 4.2f, lifeMax: 7.5f, speedMin: 0.10f, speedMax: 0.35f,
                sizeMin: 0.032f, sizeMax: 0.088f, grav: -0.03f, force: new Vector3(0.05f, 0.22f, -0.04f),
                c1: new Color(1.35f, 1.38f, 1.48f, 0.88f), c2: new Color(1.45f, 1.24f, 0.88f, 0.76f)));

            // Z4b (V35): Living Spectral Cyan Soul-Flame Braziers & Abyss Rim Mist on S4 Ghost Gate Boss Terrace!
            var terrace = GameObject.Find("V34_UW_GhostGate_BossTerrace");
            if (terrace != null)
            {
                systems.Add(MakeEmitter(host, "UW_Z4_BossAbyssMist", new Vector3(-17.8f, -11.4f, -96.5f), new Vector3(11.5f, 1.2f, 10.5f),
                    sMistMat, rate: 10f, maxP: 55, lifeMin: 4.5f, lifeMax: 7.5f, speedMin: 0.12f, speedMax: 0.38f,
                    sizeMin: 1.5f, sizeMax: 3.0f, grav: -0.015f, force: new Vector3(0.18f, 0.06f, 0.12f),
                    c1: new Color(0.24f, 0.72f, 0.84f, 0.14f), c2: new Color(0.16f, 0.42f, 0.56f, 0.08f)));

                int bIdx = 0;
                foreach (Transform ch in terrace.transform)
                {
                    if (ch.name.IndexOf("DragonBrazier", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Vector3 flamePos = ch.position + Vector3.up * 2.42f;
                        systems.Add(MakeEmitter(host, $"UW_Z4_BrazierSoulFlame_{bIdx}", flamePos, new Vector3(0.32f, 0.12f, 0.32f),
                            sEmberMat, rate: 26f, maxP: 80, lifeMin: 0.65f, lifeMax: 1.35f, speedMin: 0.45f, speedMax: 1.15f,
                            sizeMin: 0.09f, sizeMax: 0.28f, grav: -0.22f, force: new Vector3(0.06f, 0.85f, 0.04f),
                            c1: new Color(0.30f, 1.85f, 2.20f, 0.95f), c2: new Color(0.14f, 0.85f, 1.45f, 0.65f)));
                        bIdx++;
                    }
                }
            }

            // Register warm lantern, volcanic, and S4 Boss arena brazier lights for organic Perlin breathing
            foreach (var l in FindObjectsOfType<Light>(true))
            {
                if (!l || l.type != LightType.Point) continue;
                string ln = l.gameObject.name.ToLowerInvariant();
                if (ln.Contains("amber") || ln.Contains("warm") || ln.Contains("volcanic") || ln.Contains("lava") || ln.Contains("lantern") || ln.Contains("molten") || ln.Contains("bossarenalight"))
                {
                    breatheLights.Add(new LightEntry
                    {
                        light = l,
                        baseIntensity = l.intensity,
                        baseLocalPos = l.transform.localPosition,
                        seed = Mathf.Abs(l.GetInstanceID() * 0.137f) % 100f,
                        amp = (ln.Contains("volcanic") || ln.Contains("lava") || ln.Contains("molten") || ln.Contains("bossarenalight")) ? 0.14f : 0.08f
                    });
                }
            }
        }

        void Update()
        {
            if (!Application.isPlaying || !initialized) return;
            float now = Time.time;
            for (int i = 0; i < breatheLights.Count; i++)
            {
                var e = breatheLights[i];
                if (!e.light) continue;
                float n1 = Mathf.PerlinNoise(now * 3.4f + e.seed, 1.7f);
                float n2 = Mathf.PerlinNoise(now * 8.2f + e.seed * 1.9f, 4.3f);
                float wave = (n1 * 0.7f + n2 * 0.3f - 0.5f) * 2f;
                e.light.intensity = e.baseIntensity * (1f + wave * e.amp);
            }
        }

        public void SimulateForVisualAudit(float simSeconds = 3.6f)
        {
            if (!initialized) InitializeEnvironment();
            for (int i = 0; i < systems.Count; i++)
            {
                if (!systems[i]) continue;
                systems[i].Simulate(simSeconds, true, true, false);
                systems[i].Pause();
            }
        }

        ParticleSystem MakeEmitter(Transform parent, string nm, Vector3 pos, Vector3 box, Material mat,
            float rate, int maxP, float lifeMin, float lifeMax, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float grav, Vector3 force, Color c1, Color c2)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            main.gravityModifier = grav;
            main.maxParticles = maxP;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var fol = ps.forceOverLifetime; fol.enabled = true; fol.space = ParticleSystemSimulationSpace.World;
            fol.x = force.x; fol.y = force.y; fol.z = force.z;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.28f; noise.frequency = 0.45f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.85f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static void EnsureMaterials()
        {
            if (sEmberMat != null) return;
            sDiscTex = MakeDisc(64, 2.0f);
            sSparkTex = MakeDisc(64, 3.4f);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            sEmberMat = MakeMat("M_UW_Ember", sh, sSparkTex, new Color(2.4f, 0.82f, 0.20f, 1f), true);
            sAshMat = MakeMat("M_UW_Ash", sh, sDiscTex, new Color(0.28f, 0.24f, 0.24f, 0.65f), false);
            sFrostMat = MakeMat("M_UW_Frost", sh, sSparkTex, new Color(0.85f, 0.96f, 1.0f, 0.85f), true);
            sMistMat = MakeMat("M_UW_Mist", sh, sDiscTex, new Color(0.50f, 0.68f, 0.86f, 0.20f), false);
            sHeavenMoteMat = MakeMat("M_UW_HeavenMote", sh, sSparkTex, new Color(1.3f, 1.25f, 1.15f, 0.85f), true);
        }

        static Material MakeMat(string nm, Shader sh, Texture2D tex, Color col, bool add)
        {
            var m = new Material(sh) { name = nm };
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", add ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (add) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = add ? 3110 : 3070;
            return m;
        }

        static Texture2D MakeDisc(int sz, float pwr)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), pwr);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
