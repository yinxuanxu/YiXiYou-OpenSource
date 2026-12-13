using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V31 3D Spatial Audio & Dynamic Zone Crossfade Director:
    /// 1. Dual-deck smooth stereo ambient crossfade (1.8s) tracking player biome/zone in real time
    ///    (Underworld Cavern <-> Molten Cliff <-> Ice Abyss; Act 3 T3 Woodland -> T4 Volcanic -> T5 Frost -> T6 Storm -> T7 Jade -> T8/T9 Summit).
    /// 2. True 3D Point-Source Spatial Audio Emitters (spatialBlend = 1.0, logarithmic rolloff) automatically bound to
    ///    Braziers/Beacons (fire crackle), Naihe River/Waterfalls (rushing water), Karma Mirror/Portals (jade/bronze hum),
    ///    and Pavilions (pentatonic wind chimes).
    /// 3. Shared static AudioClip cache (24kHz) + 100% clean teardown in OnDestroy.
    /// </summary>
    public class RealmSpatialAudioDirector : MonoBehaviour
    {
        public enum ActMode
        {
            Act1Underworld,
            Act2NineHeavensT1T2,
            Act3NineHeavensT3T9
        }

        public enum PointEmitterKind
        {
            FireCrackle,
            WaterRush,
            MysticHum,
            TempleChime
        }

        public ActMode actMode = ActMode.Act2NineHeavensT1T2;
        [Range(0f, 0.5f)] public float ambientVolume = 0.20f;
        [Range(0f, 0.7f)] public float spatialEmitterVolume = 0.30f;

        static readonly Dictionary<string, AudioClip> s_ZoneBedCache = new Dictionary<string, AudioClip>();
        static readonly Dictionary<PointEmitterKind, AudioClip> s_PointCache = new Dictionary<PointEmitterKind, AudioClip>();
        static AudioClip[] s_SessionDAmbClips;
        static bool s_SessionDAmbScanned;

        AudioSource deckA, deckB;
        bool deckAActive = true;
        float fadeT = 1f;
        const float CrossfadeDuration = 1.8f;
        string currentZoneKey;
        bool initialized;
        bool usingSessionDRealAmbience;
        float duckGain = 1f;
        readonly List<AudioSource> spatialSources = new List<AudioSource>();
        readonly List<float> spatialBaseVols = new List<float>();

        Transform playerTr;
        Transform emitterRoot;
        float zonePollTimer;

        void Start()
        {
            if (!Application.isPlaying) return;

            // Silence legacy single-bed NineHeavenAmbientSoundscape in this scene to prevent double beds
            foreach (var legacy in FindObjectsOfType<NineHeavenAmbientSoundscape>(true))
                if (legacy && legacy.gameObject != gameObject) legacy.enabled = false;

            deckA = CreateBedSource("AmbientDeckA");
            deckB = CreateBedSource("AmbientDeckB");

            currentZoneKey = ResolveZoneKey(Vector3.zero, out var initFallback);
            deckA.clip = GetOrBuildZoneBed(currentZoneKey, initFallback);
            deckA.volume = ambientVolume;
            deckA.Play();
            deckB.volume = 0f;
            deckAActive = true;
            fadeT = 1f;
            initialized = true;

            SpawnSpatial3DEmitters();
        }

        void OnDestroy()
        {
            if (emitterRoot) Destroy(emitterRoot.gameObject);
        }

        void Update()
        {
            if (!Application.isPlaying || !initialized) return;

            // V32 Audio Coordination: Duck quietly during MainMenu/Cutscene and sit gracefully underneath Session B/D's AdaptiveOST!
            bool menuOpen = MainMenu.IsOpen;
            var sysAudio = Zaomeng.Systems.Audio.NineHeavenAudioDirector.Instance;
            float targetDuck = menuOpen ? 0f : (sysAudio != null ? 0.58f : 1.0f);
            duckGain = Mathf.MoveTowards(duckGain, targetDuck, Time.unscaledDeltaTime * 2.2f);
            float effAmbVol = ambientVolume * duckGain;

            if (!playerTr)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) playerTr = pGo.transform;
            }

            zonePollTimer += Time.deltaTime;
            if (zonePollTimer >= 0.45f && playerTr)
            {
                zonePollTimer = 0f;
                string targetKey = ResolveZoneKey(playerTr.position, out var targetFallback);
                if (targetKey != currentZoneKey)
                {
                    currentZoneKey = targetKey;
                    StartCrossfade(targetKey, targetFallback);
                }
            }

            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + Time.deltaTime / CrossfadeDuration);
                float smooth = fadeT * fadeT * (3f - 2f * fadeT);
                if (deckAActive)
                {
                    deckA.volume = effAmbVol * smooth;
                    deckB.volume = effAmbVol * (1f - smooth);
                    if (fadeT >= 1f && deckB.isPlaying) deckB.Stop();
                }
                else
                {
                    deckB.volume = effAmbVol * smooth;
                    deckA.volume = effAmbVol * (1f - smooth);
                    if (fadeT >= 1f && deckA.isPlaying) deckA.Stop();
                }
            }
            else
            {
                if (deckAActive && deckA) deckA.volume = effAmbVol;
                else if (!deckAActive && deckB) deckB.volume = effAmbVol;
            }

            // Apply title-screen / cutscene ducking cleanly to 3D point emitters too
            for (int i = 0; i < spatialSources.Count; i++)
            {
                if (spatialSources[i])
                    spatialSources[i].volume = spatialBaseVols[i] * (menuOpen ? 0f : 1f);
            }
        }

        AudioSource CreateBedSource(string nm)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.priority = 64;
            return s;
        }

        void StartCrossfade(string nextKey, NineHeavenAmbientSoundscape.SoundscapeKind fallbackKind)
        {
            deckAActive = !deckAActive;
            var incoming = deckAActive ? deckA : deckB;
            incoming.clip = GetOrBuildZoneBed(nextKey, fallbackKind);
            incoming.volume = 0f;
            incoming.Play();
            fadeT = 0f;
        }

        string ResolveZoneKey(Vector3 pos, out NineHeavenAmbientSoundscape.SoundscapeKind fallbackKind)
        {
            switch (actMode)
            {
                case ActMode.Act1Underworld:
                    if (pos.y > -64f && pos.y < -42f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.VolcanicMagma; return "T4_Lava"; }
                    if (pos.y >= -42f && pos.y < -20f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.FrostPeakWind; return "T5_Frost"; }
                    fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.UnderworldCavern;
                    return "UW_Chains";

                case ActMode.Act3NineHeavensT3T9:
                    float y = pos.y;
                    // V79: Aligned strictly to NineHeavenURPRealmController actual tier altitudes (T3=185, T4=305, T5=415, T6=565, T7=735, T8=840, T9=925)
                    if (y >= 260f && y < 380f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.VolcanicMagma; return "T4_Lava"; }
                    if (y >= 380f && y < 520f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.FrostPeakWind; return "T5_Frost"; }
                    if (y >= 520f && y < 670f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.StormThunderRain; return "T6_Storm"; }
                    if (y >= 670f && y < 810f) { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.JadeSanctuary; return "T7_Jade"; }
                    if (y >= 810f)             { fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.AlpinePineWind; return "T8T9_Heaven"; }
                    fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.AlpinePineWind;
                    return "T3_Jianmu";

                default:
                    fallbackKind = NineHeavenAmbientSoundscape.SoundscapeKind.AlpinePineWind;
                    return "T1T2_Pine";
            }
        }

        void SpawnSpatial3DEmitters()
        {
            emitterRoot = new GameObject("V31_Spatial3DEmitters").transform;
            emitterRoot.SetParent(transform, false);

            var placedPos = new List<Vector3>();
            int totalSpawned = 0;
            const int MaxEmitters = 48;

            bool IsFarEnough(Vector3 p, float minSep)
            {
                for (int i = 0; i < placedPos.Count; i++)
                    if (Vector3.SqrMagnitude(placedPos[i] - p) < minSep * minSep) return false;
                return true;
            }

            void AttachEmitter(string tag, Vector3 pos, PointEmitterKind kind, float volMul, float maxDist)
            {
                if (totalSpawned >= MaxEmitters || !IsFarEnough(pos, 7.5f)) return;
                placedPos.Add(pos);
                totalSpawned++;

                var go = new GameObject($"SFX3D_{kind}_{totalSpawned}_{tag}");
                go.transform.SetParent(emitterRoot, false);
                go.transform.position = pos;
                var a = go.AddComponent<AudioSource>();
                a.clip = GetOrBuildPointClip(kind);
                a.loop = true;
                a.playOnAwake = false;
                a.spatialBlend = 1.0f; // True 3D spatialization!
                a.rolloffMode = AudioRolloffMode.Logarithmic;
                a.minDistance = 2.6f;
                a.maxDistance = maxDist;
                a.dopplerLevel = 0f;
                a.volume = spatialEmitterVolume * volMul;
                a.time = UnityEngine.Random.Range(0f, a.clip.length * 0.9f);
                a.Play();
                spatialSources.Add(a);
                spatialBaseVols.Add(spatialEmitterVolume * volMul);
            }

            // Scan scene transforms (including Act 3 culled TierRoots so T4..T9 landmarks also receive 3D spatial sound!)
            foreach (var tr in FindObjectsOfType<Transform>(true))
            {
                if (totalSpawned >= MaxEmitters) break;
                if (!tr || tr.gameObject.scene != gameObject.scene) continue;
                if (!tr.gameObject.activeSelf) continue;
                if (!tr.gameObject.activeInHierarchy && actMode != ActMode.Act3NineHeavensT3T9) continue;
                string nm = tr.name.ToLowerInvariant();

                if (nm.Contains("brazier") || nm.Contains("beacon") || nm.Contains("firebowl") || nm.Contains("flamemound"))
                    AttachEmitter(tr.name, tr.position + Vector3.up * 1.4f, PointEmitterKind.FireCrackle, 0.95f, 18f);
                else if (nm.Contains("waterfall") || nm.Contains("river") || nm.Contains("cascade"))
                    AttachEmitter(tr.name, tr.position, PointEmitterKind.WaterRush, 1.05f, 28f);
                else if (nm.Contains("mirror") || nm.Contains("portal") || nm.Contains("uh10"))
                    AttachEmitter(tr.name, tr.position + Vector3.up * 1.8f, PointEmitterKind.MysticHum, 0.72f, 20f);
                else if (nm.Contains("pavilion") || nm.Contains("pagoda") || nm.Contains("changhe") || nm.Contains("peachtemple"))
                    AttachEmitter(tr.name, tr.position + Vector3.up * 3.0f, PointEmitterKind.TempleChime, 0.65f, 24f);
            }
        }

        public static AudioClip TryFindSessionDAmbienceClip(params string[] keywords)
        {
            if (!s_SessionDAmbScanned)
            {
                s_SessionDAmbScanned = true;
                s_SessionDAmbClips = Resources.LoadAll<AudioClip>("Audio/Ambience");
            }
            if (s_SessionDAmbClips == null || s_SessionDAmbClips.Length == 0) return null;
            for (int k = 0; k < keywords.Length; k++)
            {
                string kw = keywords[k];
                if (string.IsNullOrEmpty(kw)) continue;
                for (int i = 0; i < s_SessionDAmbClips.Length; i++)
                {
                    var c = s_SessionDAmbClips[i];
                    if (c != null && c.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                        return c;
                }
            }
            return null;
        }

        static AudioClip GetOrBuildZoneBed(string zoneKey, NineHeavenAmbientSoundscape.SoundscapeKind fallbackKind)
        {
            if (s_ZoneBedCache.TryGetValue(zoneKey, out var clip) && clip) return clip;
            // V32 Exact 1:1 Hot-Load of Session D's 12 real 48kHz spatial ambience WAVs from Resources/Audio/Ambience/!
            switch (zoneKey)
            {
                case "UW_Chains":
                    clip = TryFindSessionDAmbienceClip("AMB_Underworld_ChainsWind", "underworld_chains", "underworld");
                    break;
                case "T1T2_Pine":
                    clip = TryFindSessionDAmbienceClip("AMB_T1T2_KunlunPineWind", "t1t2", "pine");
                    break;
                case "T3_Jianmu":
                    clip = TryFindSessionDAmbienceClip("AMB_T3_JianmuForest", "jianmu", "t3");
                    break;
                case "T4_Lava":
                    clip = TryFindSessionDAmbienceClip("AMB_T4_VolcanicLava", "volcanic", "lava");
                    break;
                case "T5_Frost":
                    clip = TryFindSessionDAmbienceClip("AMB_T5_FrostBlizzard", "frost", "blizzard");
                    break;
                case "T6_Storm":
                    clip = TryFindSessionDAmbienceClip("AMB_T6_ThunderStorm", "thunderstorm", "storm");
                    break;
                case "T7_Jade":
                    clip = TryFindSessionDAmbienceClip("AMB_T7_JadeWaterfall", "jade", "waterfall");
                    break;
                case "T8T9_Heaven":
                    clip = TryFindSessionDAmbienceClip("AMB_T8T9_HighHeavenWind", "highheaven", "t8t9");
                    break;
            }
            if (!clip) clip = SynthesizeRichBed(fallbackKind);
            s_ZoneBedCache[zoneKey] = clip;
            return clip;
        }

        static AudioClip SynthesizeRichBed(NineHeavenAmbientSoundscape.SoundscapeKind kind)
        {
            const int sr = 24000;
            const int secs = 6;
            int n = sr * secs;
            var data = new float[n * 2];
            var rng = new System.Random((int)kind * 10007 + 3101);

            float lpL = 0f, lpR = 0f, bpL = 0f, bpR = 0f;
            float cutoff = kind == NineHeavenAmbientSoundscape.SoundscapeKind.UnderworldCavern ? 0.018f
                         : kind == NineHeavenAmbientSoundscape.SoundscapeKind.VolcanicMagma ? 0.026f
                         : kind == NineHeavenAmbientSoundscape.SoundscapeKind.FrostPeakWind ? 0.11f
                         : kind == NineHeavenAmbientSoundscape.SoundscapeKind.StormThunderRain ? 0.22f
                         : 0.060f;

            float twoPi = Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float loopPhase = twoPi * (i / (float)n);
                float swell = 0.70f + 0.30f * Mathf.Sin(loopPhase);
                float swell2 = 0.78f + 0.22f * Mathf.Cos(loopPhase * 2f + 1.1f);

                float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
                float wR = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpL += (wL - lpL) * cutoff;
                lpR += (wR - lpR) * cutoff;
                bpL += (lpL - bpL) * (cutoff * 0.45f);
                bpR += (lpR - bpR) * (cutoff * 0.45f);

                float outL, outR;
                switch (kind)
                {
                    case NineHeavenAmbientSoundscape.SoundscapeKind.UnderworldCavern:
                        float drone = Mathf.Sin(loopPhase * 288f) * 0.065f + Mathf.Sin(loopPhase * 432f) * 0.032f;
                        outL = lpL * 0.50f * swell + drone;
                        outR = lpR * 0.50f * swell2 + drone * 0.94f;
                        break;
                    case NineHeavenAmbientSoundscape.SoundscapeKind.VolcanicMagma:
                        outL = (Mathf.Sin(loopPhase * 330f) * 0.08f + lpL * 0.65f) * swell;
                        outR = (Mathf.Sin(loopPhase * 330f + 0.5f) * 0.08f + lpR * 0.65f) * swell2;
                        break;
                    case NineHeavenAmbientSoundscape.SoundscapeKind.FrostPeakWind:
                        float whistle = Mathf.Sin(loopPhase * 2880f + Mathf.Sin(loopPhase * 3f) * 2.6f) * 0.025f * swell;
                        outL = (lpL - bpL * 0.4f) * 0.58f * swell + whistle;
                        outR = (lpR - bpR * 0.4f) * 0.58f * swell2 + whistle * 0.85f;
                        break;
                    case NineHeavenAmbientSoundscape.SoundscapeKind.StormThunderRain:
                        float thEnv = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(loopPhase)), 5f);
                        outL = (lpL - bpL * 0.68f) * 0.34f + bpL * 0.88f * thEnv;
                        outR = (lpR - bpR * 0.68f) * 0.34f + bpR * 0.88f * thEnv;
                        break;
                    case NineHeavenAmbientSoundscape.SoundscapeKind.JadeSanctuary:
                        outL = (lpL - bpL * 0.32f) * 0.30f * swell;
                        outR = (lpR - bpR * 0.32f) * 0.30f * swell2;
                        break;
                    default:
                        outL = (lpL - bpL * 0.36f) * 0.46f * swell;
                        outR = (lpR - bpR * 0.36f) * 0.46f * swell2;
                        break;
                }

                data[i * 2] = Mathf.Clamp(outL, -0.85f, 0.85f);
                data[i * 2 + 1] = Mathf.Clamp(outR, -0.85f, 0.85f);
            }

            // Smooth circular seam crossfade (last 0.25s blended with start)
            int seam = sr / 4;
            for (int i = 0; i < seam; i++)
            {
                float w = i / (float)seam;
                int tail = n - seam + i;
                data[i * 2] = Mathf.Lerp(data[tail * 2], data[i * 2], w);
                data[i * 2 + 1] = Mathf.Lerp(data[tail * 2 + 1], data[i * 2 + 1], w);
            }

            var clip = AudioClip.Create($"V31_Bed_{kind}", n, 2, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip GetOrBuildPointClip(PointEmitterKind kind)
        {
            if (s_PointCache.TryGetValue(kind, out var clip) && clip) return clip;
            // Prefer Session D 48kHz real spatial point loops if deployed under Resources/Audio/Ambience/
            switch (kind)
            {
                case PointEmitterKind.FireCrackle:
                    clip = TryFindSessionDAmbienceClip("AMB_Point_BrazierFire", "brazier", "fire");
                    break;
                case PointEmitterKind.WaterRush:
                    clip = TryFindSessionDAmbienceClip("AMB_Underworld_RiverDrip", "AMB_T7_JadeWaterfall", "river", "waterfall");
                    break;
                case PointEmitterKind.MysticHum:
                    clip = TryFindSessionDAmbienceClip("mirror", "portal", "mystic", "karma");
                    break;
                case PointEmitterKind.TempleChime:
                    clip = TryFindSessionDAmbienceClip("AMB_Point_TempleBell", "templebell", "bell", "chime");
                    break;
            }
            if (!clip) clip = SynthesizePointClip(kind);
            s_PointCache[kind] = clip;
            return clip;
        }

        static AudioClip SynthesizePointClip(PointEmitterKind kind)
        {
            const int sr = 24000;
            const int secs = 4;
            int n = sr * secs;
            var data = new float[n];
            var rng = new System.Random((int)kind * 4219 + 311);
            float lp = 0f, lp2 = 0f;

            // Pre-bake sparse pops / chimes
            int evCount = kind == PointEmitterKind.FireCrackle ? 22 : (kind == PointEmitterKind.TempleChime ? 3 : 0);
            int[] evStart = new int[evCount];
            float[] evFreq = new float[evCount];
            float[] penta = { 523.25f, 587.33f, 659.25f, 783.99f, 880.0f };
            for (int e = 0; e < evCount; e++)
            {
                evStart[e] = rng.Next(sr / 4, n - sr / 2);
                evFreq[e] = kind == PointEmitterKind.FireCrackle ? 1800f + (float)rng.NextDouble() * 2400f : penta[rng.Next(penta.Length)];
            }

            float twoPi = Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float phase = twoPi * (i / (float)n);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float s = 0f;

                switch (kind)
                {
                    case PointEmitterKind.FireCrackle:
                        lp += (w - lp) * 0.045f;
                        s = lp * 0.42f * (0.75f + 0.25f * Mathf.Sin(phase * 3f));
                        break;
                    case PointEmitterKind.WaterRush:
                        lp += (w - lp) * 0.22f;
                        lp2 += (lp - lp2) * 0.06f;
                        s = (lp - lp2 * 0.45f) * 0.48f * (0.85f + 0.15f * Mathf.Sin(phase * 2f));
                        break;
                    case PointEmitterKind.MysticHum:
                        // Ethereal low bronze-jade resonant fifth chord (130.8Hz + 196.0Hz + 392Hz shimmer)
                        float breathe = 0.65f + 0.35f * Mathf.Sin(phase);
                        s = (Mathf.Sin(phase * 524f) * 0.22f + Mathf.Sin(phase * 784f) * 0.14f + Mathf.Sin(phase * 1568f) * 0.05f) * breathe;
                        break;
                    case PointEmitterKind.TempleChime:
                        lp += (w - lp) * 0.05f;
                        s = lp * 0.08f;
                        break;
                }

                for (int e = 0; e < evCount; e++)
                {
                    int dt = i - evStart[e];
                    if (dt < 0) continue;
                    float sec = dt / (float)sr;
                    if (kind == PointEmitterKind.FireCrackle && sec < 0.045f)
                        s += Mathf.Sin(sec * twoPi * evFreq[e]) * Mathf.Exp(-sec * 120f) * 0.42f;
                    else if (kind == PointEmitterKind.TempleChime && sec < 1.8f)
                        s += (Mathf.Sin(sec * twoPi * evFreq[e]) * 0.22f + Mathf.Sin(sec * twoPi * evFreq[e] * 2.01f) * 0.07f) * Mathf.Exp(-sec * 2.6f);
                }
                data[i] = Mathf.Clamp(s, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create($"V31_3D_{kind}", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
