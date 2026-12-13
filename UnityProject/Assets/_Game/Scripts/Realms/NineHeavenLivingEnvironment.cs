using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V25 Physically-Grounded Living Environment Director for Nine Heavens (T1-T9, 100% Native URP 14):
    /// Every environmental effect originates from its REAL physical source in the world and responds to NineHeavenWindField:
    /// - Canopy-sourced falling leaves / pine needles / peach petals (strictly beneath real trees, drifting downwind & settling on ground)
    /// - Physically-grounded T4 volcanic embers, ash motes & smooth Perlin breathing firelight on braziers & lava cracks
    /// - T5 wind-angled alpine snowfall crystals (fine crisp flakes, zero cartoon snowballs)
    /// - T6 targeted cloud-to-conductor forked 3D lightning striking strictly real conductive landmarks (Thunder Pillars / Stakes / Bagua)
    /// - Subtle curling silk incense wisps rising from real bronze ritual censers (J1, T2, T7, T9)
    /// </summary>
    public class NineHeavenLivingEnvironment : MonoBehaviour
    {
        public enum RealmEcologyKind
        {
            T1_T2_AlpinePineAndAutumn,
            T3_JianmuWoodland,
            T4_VolcanicBeacon,
            T5_FrostPeakSnow,
            T6_ThunderMarsh,
            T7_JadeCourtPeach,
            T8_VermilionAutumn,
            T9_ChangheSummit
        }

        [Header("Scope")]
        public RealmEcologyKind ecologyKind = RealmEcologyKind.T1_T2_AlpinePineAndAutumn;
        public Transform tierRoot;
        public bool autoInitializeOnStart = true;

        // Cached shared procedural URP textures & materials (zero missing assets, zero pink shaders!)
        static Texture2D sLeafTex, sSoftDiscTex, sSparkTex, sIncenseTex, sVolSmokeTex;
        static Material sLeafWarmMat, sLeafJadeMat, sLeafPeachMat, sPineNeedleMat;
        static Material sEmberMat, sAshMat, sVolSmokeMat, sSnowMat, sIncenseMat, sBoltMat, sBoltCoronaMat, sPollenMat;

        readonly List<ParticleSystem> windSyncedParticles = new List<ParticleSystem>();
        readonly List<FlickerLightEntry> flickerLights = new List<FlickerLightEntry>();
        readonly List<Transform> lightningTargets = new List<Transform>();

        struct FlickerLightEntry
        {
            public Light light;
            public float baseIntensity;
            public Vector3 baseLocalPos;
            public float seed;
        }

        // Targeted forked lightning state (T6 only)
        GameObject lightningRoot;
        LineRenderer mainBolt;
        LineRenderer mainCoronaBolt;
        readonly List<LineRenderer> branchBolts = new List<LineRenderer>();
        Light lightningFlashLight;
        Light lightningCloudLight;
        ParticleSystem lightningStrikeSparks;
        ParticleSystem lightningAfterSmoke;
        // Non-invasive player footstep surface micro-VFX (water splash / snow kick / ash scuffle)
        Transform cachedPlayer;
        Vector3 lastPlayerPos;
        float footstepDistAccum;
        ParticleSystem footstepBurstPS;
        float nextStrikeTime = 2.8f;
        float strikeActiveUntil = -1f;
        float strikeDuration = 0.22f;
        float strikeStartTime = -10f;
        Vector3 activeStrikePoint;
        int lastTargetIdx = -1;
        bool initialized;

        void Start()
        {
            if (autoInitializeOnStart && !initialized)
                InitializeEnvironment();
        }

        public void InitializeEnvironment()
        {
            if (initialized) return;
            initialized = true;

            EnsureSharedMaterials();

            // Clear any previous child runtime container if re-initialized in Editor
            var old = transform.Find("LivingEnv_Runtime");
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var host = new GameObject("LivingEnv_Runtime").transform;
            host.SetParent(transform, false);

            // 1. Scan real scene landmarks inside this tier root (or entire scene if tierRoot is null!)
            var scanRoots = new List<Transform>();
            if (tierRoot != null)
            {
                scanRoots.Add(tierRoot);
            }
            else
            {
                foreach (var rgo in gameObject.scene.GetRootGameObjects())
                    if (rgo && rgo.activeInHierarchy) scanRoots.Add(rgo.transform);
            }
            Vector3 originPos = tierRoot != null ? tierRoot.position : Vector3.zero;

            var treeCanopies = new List<(Bounds bounds, string name)>();
            var censers = new List<Bounds>();
            var braziers = new List<Bounds>();
            var lavaRocks = new List<Bounds>();
            lightningTargets.Clear();
            flickerLights.Clear();
            windSyncedParticles.Clear();

            foreach (var sr in scanRoots)
            {
                foreach (var r in sr.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r || !r.gameObject.activeInHierarchy) continue;
                    string n = r.gameObject.name;
                    string pn = r.transform.parent ? r.transform.parent.name : "";
                    string full = (pn + "_" + n).ToLowerInvariant();

                    // Real bronze censers (incense wisps)
                    if (full.Contains("censer") && !full.Contains("bastion") && !full.Contains("wall"))
                    {
                        censers.Add(r.bounds);
                    }

                    // T4 braziers & molten lava fissures
                    if (ecologyKind == RealmEcologyKind.T4_VolcanicBeacon)
                    {
                        if (full.Contains("brazier") && !full.Contains("pedestal") && !full.Contains("fire"))
                            braziers.Add(r.bounds);
                        else if (full.Contains("lavaslope_fgr") || full.Contains("moltenlavaslope_r1"))
                            lavaRocks.Add(r.bounds);
                    }

                    // T6 real conductive thunder targets (Thunder Pillars, Stakes, Bagua Array, Struck Snags)
                    if (ecologyKind == RealmEcologyKind.T6_ThunderMarsh)
                    {
                        if (full.Contains("thunderpillar") || full.Contains("thunderstake") || full.Contains("bagua") || full.Contains("strucksnag"))
                        {
                            Transform tObj = r.transform.parent != null && r.transform.parent != sr ? r.transform.parent : r.transform;
                            if (!lightningTargets.Contains(tObj))
                                lightningTargets.Add(tObj);
                        }
                    }
                }
            }

            // Collect hero trees by parent name (avoid spawning 20 emitters on sub-meshes of the same tree!)
            var seenTrees = new HashSet<Transform>();
            foreach (var sr in scanRoots)
            {
                CollectTreesRecursive(sr, seenTrees, treeCanopies);
            }

            // 2. Canopy-sourced falling leaves / pine needles / peach petals (STRICTLY beneath real trees!)
            int maxLeafEmitters = 7;
            int spawnedLeaves = 0;
            foreach (var (b, tname) in treeCanopies)
            {
                if (spawnedLeaves >= maxLeafEmitters) break;
                string lo = tname.ToLowerInvariant();
                Material leafMat = null;
                float rate = 1.6f;
                float szMin = 0.045f, szMax = 0.095f;

                if (lo.Contains("maple"))
                {
                    leafMat = sLeafWarmMat;
                    rate = (ecologyKind == RealmEcologyKind.T8_VermilionAutumn || ecologyKind == RealmEcologyKind.T9_ChangheSummit) ? 2.6f : 1.8f;
                }
                else if (lo.Contains("peach"))
                {
                    leafMat = sLeafPeachMat;
                    rate = 2.4f;
                    szMin = 0.032f; szMax = 0.068f;
                }
                else if (lo.Contains("jianmu") || lo.Contains("hillsidetree"))
                {
                    leafMat = sLeafJadeMat;
                    rate = 2.0f;
                }
                else if (lo.Contains("pine") && (ecologyKind == RealmEcologyKind.T1_T2_AlpinePineAndAutumn || ecologyKind == RealmEcologyKind.T7_JadeCourtPeach))
                {
                    // Gentle occasional pine needles from hero pines (sparse & realistic!)
                    leafMat = sPineNeedleMat;
                    rate = 1.1f;
                    szMin = 0.035f; szMax = 0.065f;
                }

                if (leafMat != null && b.size.y > 1.8f)
                {
                    Vector3 canopyCenter = new Vector3(b.center.x, b.min.y + b.size.y * 0.72f, b.center.z);
                    Vector3 canopyBox = new Vector3(Mathf.Clamp(b.size.x * 0.65f, 1.4f, 6.5f), Mathf.Clamp(b.size.y * 0.25f, 0.5f, 2.2f), Mathf.Clamp(b.size.z * 0.65f, 1.4f, 6.5f));
                    var ps = CreateFallingLeafEmitter(host, $"Leaves_{tname}", canopyCenter, canopyBox, leafMat, rate, szMin, szMax);
                    windSyncedParticles.Add(ps);
                    spawnedLeaves++;
                }
            }

            // 3. Subtle curling incense wisps from real bronze ritual censers (deduplicated by proximity!)
            var usedCenserPos = new List<Vector3>();
            foreach (var cb in censers)
            {
                Vector3 top = new Vector3(cb.center.x, cb.max.y - 0.12f, cb.center.z);
                bool dup = false;
                foreach (var up in usedCenserPos) if ((up - top).sqrMagnitude < 2.5f) { dup = true; break; }
                if (dup) continue;
                usedCenserPos.Add(top);
                var ps = CreateIncenseWispEmitter(host, $"Incense_{usedCenserPos.Count}", top);
                windSyncedParticles.Add(ps);
            }

            // 4. Realm-specific physically grounded phenomena!
            if (ecologyKind == RealmEcologyKind.T3_JianmuWoodland || ecologyKind == RealmEcologyKind.T7_JadeCourtPeach || ecologyKind == RealmEcologyKind.T9_ChangheSummit)
            {
                // Delicate sunlit forest dust / golden pollen motes drifting slowly through sunbeams
                Vector3 motePos = originPos + new Vector3(0f, 3.6f, 2.5f);
                var ps = CreateSunbeamMotes(host, "SunbeamDustMotes", motePos,
                    ecologyKind == RealmEcologyKind.T9_ChangheSummit ? new Color(1.0f, 0.88f, 0.62f, 0.42f) : new Color(0.96f, 0.98f, 0.86f, 0.36f));
                windSyncedParticles.Add(ps);
            }

            if (ecologyKind == RealmEcologyKind.T4_VolcanicBeacon)
            {
                // Rising glowing embers & drifting volcanic ash strictly from real dragon braziers & molten lava fissures!
                var usedBraz = new List<Vector3>();
                foreach (var bb in braziers)
                {
                    Vector3 rim = new Vector3(bb.center.x, bb.max.y - 0.35f, bb.center.z);
                    bool dup = false;
                    foreach (var up in usedBraz) if ((up - rim).sqrMagnitude < 4f) { dup = true; break; }
                    if (dup) continue;
                    usedBraz.Add(rim);
                    windSyncedParticles.Add(CreateVolcanicEmberEmitter(host, $"BrazierEmbers_{usedBraz.Count}", rim, 0.85f, 20f, 3.0f));
                    windSyncedParticles.Add(CreateVolcanicAshEmitter(host, $"BrazierAsh_{usedBraz.Count}", rim + Vector3.up * 0.8f, 2.2f, 7.5f));
                    windSyncedParticles.Add(CreateBrazierSmokeEmitter(host, $"BrazierVolSmoke_{usedBraz.Count}", rim + Vector3.up * 0.55f));
                }
                int lvIdx = 0;
                foreach (var lb in lavaRocks)
                {
                    if (lvIdx >= 3) break;
                    Vector3 lPos = new Vector3(lb.center.x, lb.max.y - 0.2f, lb.center.z);
                    windSyncedParticles.Add(CreateVolcanicEmberEmitter(host, $"LavaCrackEmbers_{lvIdx++}", lPos, 1.8f, 10f, 1.9f));
                }
                // Register firelights for smooth organic Perlin breathing flicker
                foreach (var sr in scanRoots)
                {
                    foreach (var lt in sr.GetComponentsInChildren<Light>(true))
                    {
                        if (lt.type != LightType.Point) continue;
                        string ln = lt.gameObject.name.ToLowerInvariant();
                        if (ln.Contains("fire") || ln.Contains("lava") || ln.Contains("ember"))
                        {
                            flickerLights.Add(new FlickerLightEntry
                            {
                                light = lt,
                                baseIntensity = lt.intensity,
                                baseLocalPos = lt.transform.localPosition,
                                seed = Mathf.Abs(lt.GetInstanceID() % 97) * 0.37f
                            });
                        }
                    }
                }
            }

            if (ecologyKind == RealmEcologyKind.T5_FrostPeakSnow)
            {
                // Crisp slanted high-altitude snowfall across the mountain trail & snow pavilion!
                Vector3 snowCenter = originPos + new Vector3(0.5f, 11.5f, 10.5f);
                windSyncedParticles.Add(CreateAlpineSnowfallEmitter(host, "T5_AlpineSnowfall_Near", snowCenter, new Vector3(24f, 5f, 28f), 62f));
                windSyncedParticles.Add(CreateAlpineSnowfallEmitter(host, "T5_AlpineSnowfall_Pavilion", originPos + new Vector3(1.0f, 13.5f, 24.0f), new Vector3(26f, 6f, 26f), 55f));
            }

            if (ecologyKind == RealmEcologyKind.T6_ThunderMarsh)
            {
                SetupTargetedLightningRig(host, originPos);
            }

            // 5. V26 Non-Invasive Wukong Footstep Surface Micro-VFX (wet splashes, snow puffs, ember scuffles) + 3D Realm Ambient Soundscape!
            SetupFootstepSurfaceVFX(host);
            if (Application.isPlaying)
            {
                var snd = host.gameObject.AddComponent<NineHeavenAmbientSoundscape>();
                snd.soundscapeMode = ecologyKind == RealmEcologyKind.T4_VolcanicBeacon ? NineHeavenAmbientSoundscape.SoundscapeKind.VolcanicMagma
                    : ecologyKind == RealmEcologyKind.T5_FrostPeakSnow ? NineHeavenAmbientSoundscape.SoundscapeKind.FrostPeakWind
                    : ecologyKind == RealmEcologyKind.T6_ThunderMarsh ? NineHeavenAmbientSoundscape.SoundscapeKind.StormThunderRain
                    : ecologyKind == RealmEcologyKind.T7_JadeCourtPeach ? NineHeavenAmbientSoundscape.SoundscapeKind.JadeSanctuary
                    : NineHeavenAmbientSoundscape.SoundscapeKind.AlpinePineWind;
                snd.EnsurePlaying();
            }
        }

        void CollectTreesRecursive(Transform t, HashSet<Transform> seen, List<(Bounds, string)> list)
        {
            string n = t.name;
            string lo = n.ToLowerInvariant();
            bool isHeroTree = (lo.Contains("maple") || lo.Contains("peach") || lo.Contains("jianmu") || lo.Contains("hillsidetree") || lo.Contains("heropine") || lo.Contains("caveexit_ancientpine") || lo.Contains("welcomepine"))
                              && !lo.Contains("bridge") && !lo.Contains("rootmound") && !lo.Contains("cliff") && !lo.Contains("collar") && !lo.Contains("ledge") && !lo.Contains("hall") && !lo.Contains("godray");
            if (isHeroTree && !seen.Contains(t))
            {
                seen.Add(t);
                var rs = t.GetComponentsInChildren<Renderer>(false);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    list.Add((b, n));
                }
                return;
            }
            // Only recurse into container folders (Foliage roots)
            if (lo.Contains("foliage") || lo.Contains("trees") || lo.Contains("tierroot"))
            {
                for (int i = 0; i < t.childCount; i++)
                    CollectTreesRecursive(t.GetChild(i), seen, list);
            }
        }

        void Update()
        {
            if (!initialized) return;
            float dt = Time.deltaTime;
            float now = Time.time;

            // 1. Sync wind-driven particles cleanly with NineHeavenWindField (single direction for grass, leaves, embers, snow!)
            Vector3 windDir = new Vector3(0.80f, -0.06f, 0.58f).normalized;
            float windStr = 0.82f;
            if (NineHeavenWindField.Instance != null)
            {
                windDir = NineHeavenWindField.Instance.windDirection.normalized;
                windStr = NineHeavenWindField.Instance.CurrentWindStrength;
            }

            for (int i = 0; i < windSyncedParticles.Count; i++)
            {
                var ps = windSyncedParticles[i];
                if (!ps) continue;
                var fol = ps.forceOverLifetime;
                if (fol.enabled)
                {
                    float scale = ps.name.Contains("Snow") ? 1.35f : (ps.name.Contains("Ember") ? 0.55f : (ps.name.Contains("Incense") ? 0.22f : 0.95f));
                    fol.x = windDir.x * windStr * scale;
                    fol.z = windDir.z * windStr * scale;
                }
            }

            // 2. Smooth Perlin breathing flicker on T4 fire & lava lights (NEVER robotic strobe!)
            for (int i = 0; i < flickerLights.Count; i++)
            {
                var e = flickerLights[i];
                if (!e.light) continue;
                float n1 = Mathf.PerlinNoise(now * 3.8f + e.seed, 1.13f);
                float n2 = Mathf.PerlinNoise(now * 9.5f + e.seed * 2.1f, 4.71f);
                float wave = (n1 * 0.72f + n2 * 0.28f - 0.5f) * 2f; // -1..+1
                float todMul = NineHeavenTimeOfDayController.ActivePracticalLightMultiplier;
                e.light.intensity = e.baseIntensity * todMul * (1.0f + wave * 0.14f);
                e.light.transform.localPosition = e.baseLocalPos + new Vector3(
                    (n1 - 0.5f) * 0.10f,
                    (n2 - 0.5f) * 0.12f,
                    (n1 - 0.5f) * 0.08f);
            }

            // 3. T6 Targeted Cloud-to-Conductor Forked Lightning lifecycle
            if (ecologyKind == RealmEcologyKind.T6_ThunderMarsh && mainBolt != null && lightningTargets.Count > 0)
            {
                if (now >= nextStrikeTime)
                {
                    TriggerLightningStrike(now);
                    nextStrikeTime = now + UnityEngine.Random.Range(3.6f, 7.2f);
                }

                bool active = now <= strikeActiveUntil;
                if (active)
                {
                    float u = Mathf.Clamp01((now - strikeStartTime) / Mathf.Max(0.01f, strikeDuration));
                    // Realistic double-pulse restrike envelope (flash -> brief dip -> secondary pulse -> smooth decay)
                    float pulse = u < 0.25f ? Mathf.Lerp(1.0f, 0.35f, u / 0.25f)
                                : (u < 0.45f ? Mathf.Lerp(0.35f, 0.95f, (u - 0.25f) / 0.20f)
                                : Mathf.Pow(1.0f - (u - 0.45f) / 0.55f, 1.8f));
                    SetBoltVisualAlpha(pulse);
                    if (lightningFlashLight)
                    {
                        lightningFlashLight.enabled = true;
                        lightningFlashLight.intensity = 28.0f * pulse;
                    }
                    if (lightningCloudLight)
                    {
                        lightningCloudLight.enabled = true;
                        lightningCloudLight.intensity = 42.0f * pulse;
                    }
                }
                else
                {
                    if (mainBolt.enabled) SetBoltVisualAlpha(0f);
                    if (lightningFlashLight && lightningFlashLight.enabled) lightningFlashLight.enabled = false;
                    if (lightningCloudLight && lightningCloudLight.enabled) lightningCloudLight.enabled = false;
                }
            }
            // 4. V26 Non-invasive Wukong Footstep Surface Micro-VFX (wet puddle splashes / snow puffs / ember kicks)
            UpdatePlayerFootstepVFX();
        }

        void SetupFootstepSurfaceVFX(Transform host)
        {
            var go = new GameObject("V26_PlayerFootstepSurfaceVFX");
            go.transform.SetParent(host, false);
            footstepBurstPS = go.AddComponent<ParticleSystem>();
            footstepBurstPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = footstepBurstPS.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            bool isSnow = ecologyKind == RealmEcologyKind.T5_FrostPeakSnow;
            bool isEmber = ecologyKind == RealmEcologyKind.T4_VolcanicBeacon;
            bool isWet = ecologyKind == RealmEcologyKind.T6_ThunderMarsh || ecologyKind == RealmEcologyKind.T1_T2_AlpinePineAndAutumn;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isWet ? 1.1f : 0.65f, isWet ? 2.4f : 1.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(isSnow ? 0.08f : 0.045f, isSnow ? 0.18f : 0.11f);
            main.gravityModifier = isEmber ? -0.05f : (isWet ? 0.95f : 0.22f);
            main.startColor = isSnow ? new Color(0.92f, 0.96f, 1.0f, 0.72f)
                            : isEmber ? new Color(1.0f, 0.52f, 0.14f, 0.92f)
                            : isWet ? new Color(0.84f, 0.90f, 0.96f, 0.68f)
                            : new Color(0.68f, 0.64f, 0.54f, 0.45f);
            var em = footstepBurstPS.emission; em.rateOverTime = 0f;
            var sh = footstepBurstPS.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 52f; sh.radius = 0.16f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var psr = footstepBurstPS.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = isEmber ? sEmberMat : (isSnow || isWet ? sSnowMat : sVolSmokeMat);
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        void UpdatePlayerFootstepVFX()
        {
            if (!footstepBurstPS || !Application.isPlaying) return;
            if (!cachedPlayer)
            {
                var pgo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (!pgo) return;
                cachedPlayer = pgo.transform;
                lastPlayerPos = cachedPlayer.position;
                return;
            }
            Vector3 cur = cachedPlayer.position;
            float dist = new Vector2(cur.x - lastPlayerPos.x, cur.z - lastPlayerPos.z).magnitude;
            if (dist > 8.0f) { lastPlayerPos = cur; footstepDistAccum = 0f; return; } // Ignore portal teleports
            lastPlayerPos = cur;
            // Only emit if player is actually inside this tier's altitude band!
            if (tierRoot != null && Mathf.Abs(cur.y - tierRoot.position.y) > 48f) return;
            footstepDistAccum += dist;
            if (footstepDistAccum >= 1.55f)
            {
                footstepDistAccum = 0f;
                footstepBurstPS.transform.position = cur + Vector3.up * 0.08f;
                footstepBurstPS.Emit(ecologyKind == RealmEcologyKind.T5_FrostPeakSnow ? 9 : 7);
            }
        }

        /// <summary>
        /// Editor/Audit deterministic simulator: advances particle systems cleanly and optionally fires a real
        /// targeted lightning strike on T6 so offline camera verification can visually audit EVERY dynamic effect!
        /// </summary>
        public void SimulateForVisualAudit(float simSeconds = 3.5f, bool triggerT6Strike = true)
        {
            if (!initialized) InitializeEnvironment();
            for (int i = 0; i < windSyncedParticles.Count; i++)
            {
                var ps = windSyncedParticles[i];
                if (!ps) continue;
                ps.Simulate(simSeconds, true, true, false);
                ps.Pause();
            }
            if (ecologyKind == RealmEcologyKind.T6_ThunderMarsh && triggerT6Strike && mainBolt != null && lightningTargets.Count > 0)
            {
                TriggerLightningStrike(0f, deterministicIdx: 0);
                SetBoltVisualAlpha(1.0f);
                if (lightningFlashLight)
                {
                    lightningFlashLight.enabled = true;
                    lightningFlashLight.intensity = 24.0f;
                }
                if (lightningCloudLight)
                {
                    lightningCloudLight.enabled = true;
                    lightningCloudLight.intensity = 38.0f;
                }
                if (lightningStrikeSparks)
                {
                    lightningStrikeSparks.Simulate(0.12f, true, true, false);
                    lightningStrikeSparks.Pause();
                }
                if (lightningAfterSmoke)
                {
                    lightningAfterSmoke.Simulate(0.35f, true, true, false);
                    lightningAfterSmoke.Pause();
                }
            }
        }

        public void ClearVisualAuditFreeze()
        {
            if (mainBolt != null) SetBoltVisualAlpha(0f);
            if (lightningFlashLight) lightningFlashLight.enabled = false;
            if (lightningCloudLight) lightningCloudLight.enabled = false;
        }

        void SetupTargetedLightningRig(Transform host, Vector3 tierOrigin)
        {
            lightningRoot = new GameObject("T6_TargetedLightningRig");
            lightningRoot.transform.SetParent(host, false);

            // Dual-layer photographic plasma lightning: razor-thin blinding white core + wide translucent violet-cyan atmospheric corona + 6 fine capillary forks!
            mainBolt = CreateBoltRenderer(lightningRoot.transform, "MainForkedBoltCore", 0.078f, 0.028f, sBoltMat);
            mainCoronaBolt = CreateBoltRenderer(lightningRoot.transform, "MainForkedBoltCorona", 0.44f, 0.14f, sBoltCoronaMat);
            branchBolts.Clear();
            for (int b = 0; b < 6; b++)
                branchBolts.Add(CreateBoltRenderer(lightningRoot.transform, $"ForkBranch_{b}", b < 4 ? 0.042f : 0.026f, 0.007f, sBoltMat));

            var flGo = new GameObject("T6_LightningFlashLight");
            flGo.transform.SetParent(lightningRoot.transform, false);
            lightningFlashLight = flGo.AddComponent<Light>();
            lightningFlashLight.type = LightType.Point;
            lightningFlashLight.color = new Color(0.66f, 0.80f, 1.0f);
            lightningFlashLight.intensity = 0f;
            lightningFlashLight.range = 48f;
            lightningFlashLight.shadows = LightShadows.None;
            lightningFlashLight.enabled = false;

            var clGo = new GameObject("T6_LightningCloudHaloLight");
            clGo.transform.SetParent(lightningRoot.transform, false);
            lightningCloudLight = clGo.AddComponent<Light>();
            lightningCloudLight.type = LightType.Point;
            lightningCloudLight.color = new Color(0.58f, 0.72f, 1.0f);
            lightningCloudLight.intensity = 0f;
            lightningCloudLight.range = 65f;
            lightningCloudLight.shadows = LightShadows.None;
            lightningCloudLight.enabled = false;

            // Impact electric spark burst at strike conductor tip
            var spGo = new GameObject("T6_LightningImpactSparks");
            spGo.transform.SetParent(lightningRoot.transform, false);
            lightningStrikeSparks = spGo.AddComponent<ParticleSystem>();
            lightningStrikeSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = lightningStrikeSparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.88f, 1.0f, 1f), new Color(1.0f, 0.96f, 0.85f, 1f));
            main.gravityModifier = 1.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = lightningStrikeSparks.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
            var sh = lightningStrikeSparks.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.35f;
            var psr = lightningStrikeSparks.GetComponent<ParticleSystemRenderer>();
            psr.material = sSparkTex ? sEmberMat : sBoltMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.06f;

            // V26 Post-strike scorched ozone smoke curling off the bronze thunder pillar after each lightning hit!
            var smGo = new GameObject("T6_LightningAfterSmoke");
            smGo.transform.SetParent(lightningRoot.transform, false);
            lightningAfterSmoke = smGo.AddComponent<ParticleSystem>();
            lightningAfterSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var smMain = lightningAfterSmoke.main;
            smMain.playOnAwake = false;
            smMain.loop = false;
            smMain.duration = 1.6f;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            smMain.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            smMain.startColor = new Color(0.52f, 0.60f, 0.74f, 0.42f);
            smMain.gravityModifier = -0.08f;
            smMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var smEm = lightningAfterSmoke.emission;
            smEm.rateOverTime = 0f;
            smEm.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 10) });
            var smSh = lightningAfterSmoke.shape; smSh.shapeType = ParticleSystemShapeType.Sphere; smSh.radius = 0.45f;
            var smPsr = lightningAfterSmoke.GetComponent<ParticleSystemRenderer>();
            smPsr.sharedMaterial = sVolSmokeMat;
            smPsr.shadowCastingMode = ShadowCastingMode.Off;

            SetBoltVisualAlpha(0f);
            nextStrikeTime = Time.time + 2.4f;
        }

        LineRenderer CreateBoltRenderer(Transform parent, string nm, float startW, float endW, Material mat)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = mat;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void TriggerLightningStrike(float now, int deterministicIdx = -1)
        {
            if (lightningTargets.Count == 0) return;
            int idx;
            if (deterministicIdx >= 0)
            {
                // Pick the most camera-prominent Thunder Pillar (prefer Pillar over small stake for clear visual landmark!)
                idx = 0;
                for (int i = 0; i < lightningTargets.Count; i++)
                {
                    if (lightningTargets[i].name.IndexOf("ThunderPillar", StringComparison.OrdinalIgnoreCase) >= 0)
                    { idx = i; break; }
                }
            }
            else
            {
                idx = UnityEngine.Random.Range(0, lightningTargets.Count);
                if (lightningTargets.Count > 1 && idx == lastTargetIdx)
                    idx = (idx + 1) % lightningTargets.Count;
            }
            lastTargetIdx = idx;

            Transform tgt = lightningTargets[idx];
            // Compute exact conductive tip (top of the bronze thunder pillar / stake!)
            var rs = tgt.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(tgt.position, Vector3.one * 2f);
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            activeStrikePoint = new Vector3(b.center.x, b.max.y - 0.15f, b.center.z);
            var rng = deterministicIdx >= 0 ? new System.Random(202606) : new System.Random(Environment.TickCount ^ idx * 997);
            float NextF(float a, float c) => a + (float)rng.NextDouble() * (c - a);

            Vector3 cloudTop = activeStrikePoint + new Vector3(NextF(-3.4f, 3.4f), 36.0f, NextF(-2.6f, 2.6f));
            // 48-segment multi-scale midpoint-displaced fractal discharge (razor-authentic atmospheric lightning — ZERO coarse zigzags!)
            int segs = 48;
            var pts = new Vector3[segs + 1];
            Vector3 drift = Vector3.zero;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 p = Vector3.Lerp(cloudTop, activeStrikePoint, t);
                if (i > 0 && i < segs)
                {
                    float env = Mathf.Sin(t * Mathf.PI);
                    drift = Vector3.Lerp(drift, new Vector3(NextF(-1.4f, 1.4f), 0f, NextF(-1.2f, 1.2f)), 0.35f);
                    float fine = 0.42f * env;
                    p += drift * (1.35f * env) + new Vector3(NextF(-fine, fine), NextF(-0.14f, 0.14f), NextF(-fine, fine));
                }
                pts[i] = p;
            }
            mainBolt.positionCount = pts.Length;
            mainBolt.SetPositions(pts);
            if (mainCoronaBolt)
            {
                mainCoronaBolt.positionCount = pts.Length;
                mainCoronaBolt.SetPositions(pts);
            }

            // Generate 6 delicate downward fractal forks (4 primary splits + 2 fine secondary capillary twigs!)
            Vector3[][] primaryBranches = new Vector3[4][];
            for (int br = 0; br < branchBolts.Count; br++)
            {
                Vector3 startP;
                float bLen;
                int bSegs;
                if (br < 4)
                {
                    int splitIdx = Mathf.Clamp(7 + br * 8, 5, segs - 8);
                    startP = pts[splitIdx];
                    bLen = NextF(6.5f, 14.5f) * (1.12f - br * 0.14f);
                    bSegs = 14;
                }
                else
                {
                    var parentArr = primaryBranches[br - 4];
                    startP = parentArr != null && parentArr.Length > 5 ? parentArr[4] : pts[16];
                    bLen = NextF(3.2f, 6.2f);
                    bSegs = 8;
                }
                Vector3 branchDir = new Vector3(NextF(-1f, 1f), -NextF(0.75f, 1.35f), NextF(-1f, 1f)).normalized;
                var bPts = new Vector3[bSegs + 1];
                Vector3 bDrift = Vector3.zero;
                for (int k = 0; k <= bSegs; k++)
                {
                    float bt = k / (float)bSegs;
                    Vector3 bp = startP + branchDir * (bLen * bt);
                    if (k > 0)
                    {
                        bDrift = Vector3.Lerp(bDrift, new Vector3(NextF(-0.65f, 0.65f), NextF(-0.18f, 0.12f), NextF(-0.65f, 0.65f)), 0.45f);
                        bp += bDrift * bt + new Vector3(NextF(-0.22f, 0.22f), NextF(-0.08f, 0.08f), NextF(-0.22f, 0.22f));
                    }
                    bPts[k] = bp;
                }
                if (br < 4) primaryBranches[br] = bPts;
                branchBolts[br].positionCount = bPts.Length;
                branchBolts[br].SetPositions(bPts);
            }

            if (lightningFlashLight)
                lightningFlashLight.transform.position = activeStrikePoint + Vector3.up * 4.5f;
            if (lightningCloudLight)
                lightningCloudLight.transform.position = cloudTop - Vector3.up * 6.0f;

            if (lightningStrikeSparks)
            {
                lightningStrikeSparks.transform.position = activeStrikePoint;
                lightningStrikeSparks.Play(true);
            }
            if (lightningAfterSmoke)
            {
                lightningAfterSmoke.transform.position = activeStrikePoint + Vector3.up * 0.25f;
                lightningAfterSmoke.Play(true);
            }

            strikeStartTime = now;
            strikeDuration = 0.24f;
            strikeActiveUntil = now + strikeDuration;
        }

        void SetBoltVisualAlpha(float a)
        {
            bool on = a > 0.02f;
            if (mainBolt)
            {
                mainBolt.enabled = on;
                if (on)
                {
                    mainBolt.startColor = new Color(0.92f, 0.97f, 1.0f, a);
                    mainBolt.endColor = new Color(1.0f, 0.99f, 1.0f, a);
                }
            }
            if (mainCoronaBolt)
            {
                mainCoronaBolt.enabled = on;
                if (on)
                {
                    mainCoronaBolt.startColor = new Color(0.54f, 0.68f, 1.0f, a * 0.58f);
                    mainCoronaBolt.endColor = new Color(0.72f, 0.86f, 1.0f, a * 0.72f);
                }
            }
            for (int i = 0; i < branchBolts.Count; i++)
            {
                var br = branchBolts[i];
                if (!br) continue;
                br.enabled = on;
                if (on)
                {
                    float w = i < 4 ? 0.78f : 0.52f;
                    br.startColor = new Color(0.74f, 0.88f, 1.0f, a * w);
                    br.endColor = new Color(0.45f, 0.62f, 1.0f, 0f);
                }
            }
        }

        // =========================================================================
        // Clean URP Particle Factories (Physically Scaled, Zero Confetti)
        // =========================================================================
        ParticleSystem CreateFallingLeafEmitter(Transform parent, string nm, Vector3 worldPos, Vector3 boxSize, Material mat, float rate, float szMin, float szMax)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(szMin, szMax);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.075f; // Realistic leaf aerodynamic drag (gentle floating fall!)
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;

            var fol = ps.forceOverLifetime;
            fol.enabled = true;
            fol.space = ParticleSystemSimulationSpace.World;
            fol.x = 0.72f; fol.y = 0f; fol.z = 0.45f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
            rot.y = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
            rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.52f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.10f), new GradientAlphaKey(0.92f, 0.80f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var coll = ps.collision;
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.dampen = 0.88f;
            coll.bounce = 0.04f;
            coll.lifetimeLoss = 0.35f;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateVolcanicEmberEmitter(Transform parent, string nm, Vector3 worldPos, float radius, float rate, float riseSpeed)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.65f, riseSpeed * 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.72f, 0.22f, 1f), new Color(1.0f, 0.34f, 0.05f, 1f));
            main.gravityModifier = -0.14f; // Buoyant hot air lift!
            main.maxParticles = 75;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 24f;
            sh.radius = radius;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var fol = ps.forceOverLifetime;
            fol.enabled = true;
            fol.space = ParticleSystemSimulationSpace.World;
            fol.x = 0.45f; fol.y = 0.35f; fol.z = 0.28f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.95f;
            noise.frequency = 0.75f;
            noise.scrollSpeed = 0.65f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.32f, 0.04f), 0.65f), new GradientColorKey(new Color(0.28f, 0.12f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.85f, 0.70f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sEmberMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.045f;
            psr.lengthScale = 1.4f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateVolcanicAshEmitter(Transform parent, string nm, Vector3 worldPos, float radius, float rate)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startColor = new Color(0.18f, 0.16f, 0.16f, 0.65f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var fol = ps.forceOverLifetime; fol.enabled = true; fol.space = ParticleSystemSimulationSpace.World; fol.x = 0.55f; fol.y = 0.18f; fol.z = 0.35f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.55f; noise.frequency = 0.45f;
            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sAshMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateAlpineSnowfallEmitter(Transform parent, string nm, Vector3 worldPos, Vector3 boxSize, float rate)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.70f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.052f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.98f, 1.0f, 0.85f), new Color(0.84f, 0.91f, 0.98f, 0.72f));
            main.gravityModifier = 0.16f;
            main.maxParticles = 420;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = boxSize;
            var fol = ps.forceOverLifetime;
            fol.enabled = true;
            fol.space = ParticleSystemSimulationSpace.World;
            fol.x = 1.15f; fol.y = -0.35f; fol.z = 0.65f; // Crisp alpine wind-angled snowfall!

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.48f;
            noise.frequency = 0.52f;
            noise.scrollSpeed = 0.35f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.12f), new GradientAlphaKey(0.82f, 0.84f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sSnowMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateBrazierSmokeEmitter(Transform parent, string nm, Vector3 worldPos)
        {
            // Dynamic curling dark-amber backlit volcanic smoke plume (rich layered particles -> ZERO static blurred smoke quad!)
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.25f, 2.20f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.45f, 2.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 1f);
            main.gravityModifier = -0.06f;
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var em = ps.emission; em.rateOverTime = 12.0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.58f;
            var fol = ps.forceOverLifetime; fol.enabled = true; fol.space = ParticleSystemSimulationSpace.World; fol.x = 0.65f; fol.y = 0.25f; fol.z = 0.38f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.90f; noise.frequency = 0.45f; noise.scrollSpeed = 0.35f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.62f, 1f, 2.35f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.68f, 0.28f, 0.10f), 0f),
                    new GradientColorKey(new Color(0.24f, 0.18f, 0.18f), 0.28f),
                    new GradientColorKey(new Color(0.16f, 0.16f, 0.18f), 1f)
                },
                new[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.64f, 0.14f),
                    new GradientAlphaKey(0.42f, 0.58f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sVolSmokeMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateIncenseWispEmitter(Transform parent, string nm, Vector3 worldPos)
        {
            // Delicate curling silk temple incense wisps (soft organic cloud puffs drifting & spiraling downwind -> ZERO stiff white cylinder!)
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.92f, 0.95f, 0.96f, 0.62f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var em = ps.emission; em.rateOverTime = 9.0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.12f;
            var fol = ps.forceOverLifetime; fol.enabled = true; fol.space = ParticleSystemSimulationSpace.World; fol.x = 0.24f; fol.y = 0.10f; fol.z = 0.14f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.46f; noise.frequency = 0.72f; noise.scrollSpeed = 0.35f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.50f, 1f, 2.95f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.94f, 0.96f, 0.94f), 0f), new GradientColorKey(new Color(0.84f, 0.90f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.56f, 0.16f), new GradientAlphaKey(0.32f, 0.56f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sIncenseMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem CreateSunbeamMotes(Transform parent, string nm, Vector3 worldPos, Color tint)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 10.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.042f);
            main.startColor = tint;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 6.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14f, 6f, 18f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.18f; noise.frequency = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0.55f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sPollenMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // =========================================================================
        // Shared Procedural URP 14 Particle Materials (Zero Missing Shaders / Zero Pink!)
        // =========================================================================
        static void EnsureSharedMaterials()
        {
            if (sLeafWarmMat != null && sBoltMat != null && sBoltCoronaMat != null && sVolSmokeMat != null) return;

            sLeafTex = BuildLeafTexture(64);
            sSoftDiscTex = BuildSoftDiscTexture(64, 2.2f);
            sSparkTex = BuildSoftDiscTexture(64, 3.6f);
            sVolSmokeTex = BuildCloudSmokePuffTexture(64);
            sIncenseTex = sVolSmokeTex;

            Shader shAlpha = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shAlpha) shAlpha = Shader.Find("Universal Render Pipeline/Unlit");

            sLeafWarmMat = MakeParticleMat("M_NH_LivingLeafWarm", shAlpha, sLeafTex, new Color(0.76f, 0.28f, 0.12f, 0.96f), additive: false);
            sLeafJadeMat = MakeParticleMat("M_NH_LivingLeafJade", shAlpha, sLeafTex, new Color(0.46f, 0.56f, 0.22f, 0.94f), additive: false);
            sLeafPeachMat = MakeParticleMat("M_NH_LivingLeafPeach", shAlpha, sLeafTex, new Color(0.95f, 0.72f, 0.76f, 0.92f), additive: false);
            sPineNeedleMat = MakeParticleMat("M_NH_LivingPineNeedle", shAlpha, sLeafTex, new Color(0.32f, 0.36f, 0.20f, 0.92f), additive: false);
            sEmberMat = MakeParticleMat("M_NH_LivingEmber", shAlpha, sSparkTex, new Color(2.4f, 0.92f, 0.22f, 1f), additive: true);
            sAshMat = MakeParticleMat("M_NH_LivingAsh", shAlpha, sLeafTex, new Color(0.22f, 0.20f, 0.20f, 0.65f), additive: false);
            sVolSmokeMat = MakeParticleMat("M_NH_LivingVolSmoke", shAlpha, sVolSmokeTex, new Color(1.0f, 1.0f, 1.0f, 0.78f), additive: false);
            sSnowMat = MakeParticleMat("M_NH_LivingSnow", shAlpha, sSoftDiscTex, new Color(0.95f, 0.98f, 1.0f, 0.88f), additive: false);
            sIncenseMat = MakeParticleMat("M_NH_LivingIncense", shAlpha, sIncenseTex, new Color(0.90f, 0.92f, 0.95f, 0.52f), additive: false);
            sPollenMat = MakeParticleMat("M_NH_LivingPollen", shAlpha, sSoftDiscTex, new Color(1.25f, 1.15f, 0.85f, 0.75f), additive: true);
            sBoltMat = MakeParticleMat("M_NH_LivingLightningBolt", shAlpha, BuildLightningBeamTexture(64, 34.0f), new Color(3.6f, 4.4f, 6.2f, 1f), additive: true);
            sBoltCoronaMat = MakeParticleMat("M_NH_LivingLightningCorona", shAlpha, BuildLightningBeamTexture(64, 4.5f), new Color(0.95f, 1.35f, 2.65f, 0.85f), additive: true);
        }

        static Material MakeParticleMat(string name, Shader sh, Texture2D tex, Color col, bool additive)
        {
            var m = new Material(sh) { name = name };
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = additive ? 3120 : 3080;
            return m;
        }

        static Texture2D BuildLeafTexture(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = (y + 0.5f) / sz * 2f - 1f; // -1..+1 length
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    // Pointed elliptical leaf silhouette with subtle central vein shading
                    float widthAtV = Mathf.Max(0f, (1f - v * v) * 0.62f * (1f - 0.18f * v));
                    float d = Mathf.Abs(u) / Mathf.Max(0.001f, widthAtV);
                    float alpha = Mathf.Clamp01((1f - d) * 4.5f) * Mathf.Clamp01((1f - Mathf.Abs(v)) * 6f);
                    float vein = 0.86f + 0.14f * Mathf.Exp(-Mathf.Abs(u) * 14f);
                    px[y * sz + x] = new Color(vein, vein, vein, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildSoftDiscTexture(int sz, float power)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), power);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildCloudSmokePuffTexture(int sz)
        {
            // Organic multi-octave procedural cloud puff (soft wispy smoke tendrils, NEVER a hard circular dot!)
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float v = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n1 = Mathf.PerlinNoise(u * 2.4f + 5.1f, v * 2.4f + 8.3f);
                    float n2 = Mathf.PerlinNoise(u * 5.2f + 19.7f, v * 5.2f + 3.4f);
                    float wisp = n1 * 0.68f + n2 * 0.32f;
                    float radial = Mathf.Pow(Mathf.Clamp01(1f - r * (0.86f + 0.28f * (1f - wisp))), 2.0f);
                    float alpha = Mathf.Clamp01(radial * (0.45f + 0.85f * wisp));
                    float shade = 0.82f + 0.18f * n1;
                    px[y * sz + x] = new Color(shade, shade, shade, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildLightningBeamTexture(int sz, float coreSharpness = 26.0f)
        {
            // Photoreal plasma bolt beam: blazing pure-white core at v=0.5, electric violet-cyan corona fading smoothly to edges
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float dv = Mathf.Abs((y + 0.5f) / sz * 2f - 1f);
                float core = Mathf.Exp(-dv * dv * coreSharpness);
                float corona = Mathf.Pow(Mathf.Clamp01(1f - dv), 2.8f);
                float alpha = Mathf.Clamp01(core + corona * 0.62f);
                Color col = Color.Lerp(new Color(0.52f, 0.72f, 1.0f, alpha), new Color(1.0f, 0.99f, 1.0f, alpha), core);
                for (int x = 0; x < sz; x++) px[y * sz + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
