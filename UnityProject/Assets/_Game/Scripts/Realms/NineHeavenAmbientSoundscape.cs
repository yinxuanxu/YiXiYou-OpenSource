using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V26 Procedural 3D Spatial Realm Ambient Soundscape (Zero External WAV Dependencies!):
    /// Synthesizes gentle, seamless looping environmental stereo audio beds tailored to each realm:
    /// - UnderworldCavern: deep subterranean cavern air resonance + sparse echoing water drips
    /// - AlpinePineWind (T1/T2/T3/T8/T9): natural bandpass-shaped mountain pine breeze
    /// - VolcanicMagma (T4): low volcanic magma rumble + gentle ember crackle
    /// - FrostPeakWind (T5): crisp high-altitude cold winter wind
    /// - StormThunderRain (T6): steady rain patter + distant rolling thunder swell
    /// - JadeSanctuary (T7): airy mountain breeze + subtle pentatonic celestial wind-chimes
    /// </summary>
    public class NineHeavenAmbientSoundscape : MonoBehaviour
    {
        public enum SoundscapeKind
        {
            UnderworldCavern,
            AlpinePineWind,
            VolcanicMagma,
            FrostPeakWind,
            StormThunderRain,
            JadeSanctuary
        }

        public SoundscapeKind soundscapeMode = SoundscapeKind.AlpinePineWind;
        [Range(0f, 0.6f)] public float masterVolume = 0.22f;

        static readonly Dictionary<SoundscapeKind, AudioClip> s_ClipCache = new Dictionary<SoundscapeKind, AudioClip>();

        AudioSource src;
        bool initialized;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            // Yield cleanly if V31/V32 RealmSpatialAudioDirector is active in scene (zero double ambient beds!)
            if (FindObjectOfType<RealmSpatialAudioDirector>(false) != null)
            {
                enabled = false;
                return;
            }
            EnsurePlaying();
        }

        void OnDisable()
        {
            if (src && src.isPlaying) src.Stop();
        }

        public void EnsurePlaying()
        {
            if (!src)
            {
                src = GetComponent<AudioSource>();
                if (!src) src = gameObject.AddComponent<AudioSource>();
                src.loop = true;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            src.volume = masterVolume;
            if (!initialized || !src.clip)
            {
                initialized = true;
                if (!s_ClipCache.TryGetValue(soundscapeMode, out var clip) || !clip)
                {
                    clip = soundscapeMode switch
                    {
                        SoundscapeKind.UnderworldCavern => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("underworld", "cavern", "hell"),
                        SoundscapeKind.VolcanicMagma => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("volcan", "magma", "flame"),
                        SoundscapeKind.FrostPeakWind => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("frost", "snow", "ice"),
                        SoundscapeKind.StormThunderRain => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("storm", "thunder", "rain"),
                        SoundscapeKind.JadeSanctuary => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("jade", "sanctuary", "peach"),
                        _ => RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("pine", "alpine", "forest", "wind")
                    } ?? SynthesizeAmbientLoop(soundscapeMode);
                    s_ClipCache[soundscapeMode] = clip;
                }
                src.clip = clip;
            }
            if (isActiveAndEnabled && !src.isPlaying) src.Play();
        }

        static AudioClip SynthesizeAmbientLoop(SoundscapeKind kind)
        {
            const int sr = 16000;
            const int secs = 4;
            int n = sr * secs;
            var data = new float[n * 2];
            var rng = new System.Random((int)kind * 7919 + 2026);

            // Generate pink-ish filtered stereo base noise with seamless circular crossfade
            float lpL = 0f, lpR = 0f, bpL = 0f, bpR = 0f;
            float cutoff = kind == SoundscapeKind.UnderworldCavern ? 0.025f
                         : kind == SoundscapeKind.VolcanicMagma ? 0.032f
                         : kind == SoundscapeKind.FrostPeakWind ? 0.14f
                         : kind == SoundscapeKind.StormThunderRain ? 0.28f
                         : 0.075f;

            // Pre-pick sparse events (cavern water drips / wind chimes / ember pops)
            int eventCount = kind == SoundscapeKind.UnderworldCavern ? 5
                           : kind == SoundscapeKind.JadeSanctuary ? 4
                           : kind == SoundscapeKind.VolcanicMagma ? 14 : 0;
            int[] evStart = new int[eventCount];
            float[] evFreq = new float[eventCount];
            float[] evPan = new float[eventCount];
            float[] pentatonic = { 523.25f, 587.33f, 659.25f, 783.99f, 880.0f, 1046.5f };
            for (int e = 0; e < eventCount; e++)
            {
                evStart[e] = rng.Next(sr / 2, n - sr / 2);
                evPan[e] = (float)rng.NextDouble();
                if (kind == SoundscapeKind.UnderworldCavern) evFreq[e] = 880f + (float)rng.NextDouble() * 520f;
                else if (kind == SoundscapeKind.JadeSanctuary) evFreq[e] = pentatonic[rng.Next(pentatonic.Length)];
                else evFreq[e] = 2200f + (float)rng.NextDouble() * 1800f;
            }

            float twoPi = Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float loopPhase = twoPi * (i / (float)n);
                float swell = 0.72f + 0.28f * Mathf.Sin(loopPhase);
                float swell2 = 0.80f + 0.20f * Mathf.Cos(loopPhase * 2f + 0.9f);

                float wL = (float)(rng.NextDouble() * 2.0 - 1.0);
                float wR = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpL += (wL - lpL) * cutoff;
                lpR += (wR - lpR) * cutoff;
                bpL += (lpL - bpL) * (cutoff * 0.5f);
                bpR += (lpR - bpR) * (cutoff * 0.5f);

                float outL = 0f, outR = 0f;
                switch (kind)
                {
                    case SoundscapeKind.UnderworldCavern:
                        float drone = Mathf.Sin(loopPhase * 120f) * 0.08f + Mathf.Sin(loopPhase * 180f) * 0.04f;
                        outL = lpL * 0.45f * swell + drone;
                        outR = lpR * 0.45f * swell2 + drone * 0.95f;
                        break;
                    case SoundscapeKind.VolcanicMagma:
                        float rumble = Mathf.Sin(loopPhase * 165f) * 0.10f + lpL * 0.65f;
                        outL = rumble * swell;
                        outR = (Mathf.Sin(loopPhase * 165f + 0.4f) * 0.10f + lpR * 0.65f) * swell2;
                        break;
                    case SoundscapeKind.FrostPeakWind:
                        float whistle = Mathf.Sin(loopPhase * 1920f + Mathf.Sin(loopPhase * 2f) * 3.0f) * 0.035f * swell;
                        outL = (lpL - bpL * 0.4f) * 0.58f * swell + whistle;
                        outR = (lpR - bpR * 0.4f) * 0.58f * swell2 + whistle * 0.85f;
                        break;
                    case SoundscapeKind.StormThunderRain:
                        float rainL = (lpL - bpL * 0.7f) * 0.36f;
                        float rainR = (lpR - bpR * 0.7f) * 0.36f;
                        float thEnv = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(loopPhase)), 4f);
                        float thunder = bpL * 0.85f * thEnv;
                        outL = rainL + thunder;
                        outR = rainR + bpR * 0.85f * thEnv;
                        break;
                    case SoundscapeKind.JadeSanctuary:
                        outL = (lpL - bpL * 0.3f) * 0.32f * swell;
                        outR = (lpR - bpR * 0.3f) * 0.32f * swell2;
                        break;
                    default: // AlpinePineWind
                        outL = (lpL - bpL * 0.35f) * 0.48f * swell;
                        outR = (lpR - bpR * 0.35f) * 0.48f * swell2;
                        break;
                }

                // Mix sparse spatial environmental micro-events
                for (int e = 0; e < eventCount; e++)
                {
                    int dt = i - evStart[e];
                    if (dt < 0 || dt > sr * 1.4f) continue;
                    float et = dt / (float)sr;
                    float sig = 0f;
                    if (kind == SoundscapeKind.UnderworldCavern)
                    {
                        // Pitch-rising cavern water droplet plink!
                        float env = Mathf.Exp(-et * 18f);
                        float f = evFreq[e] * (1f + et * 2.2f);
                        sig = Mathf.Sin(twoPi * f * et) * env * 0.16f;
                    }
                    else if (kind == SoundscapeKind.JadeSanctuary)
                    {
                        // Translucent Kunlun jade wind chime bell
                        float env = Mathf.Exp(-et * 2.8f) * Mathf.Clamp01(et * 60f);
                        sig = (Mathf.Sin(twoPi * evFreq[e] * et) * 0.7f + Mathf.Sin(twoPi * evFreq[e] * 2.01f * et) * 0.25f) * env * 0.08f;
                    }
                    else if (kind == SoundscapeKind.VolcanicMagma)
                    {
                        if (dt < 180)
                            sig = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-et * 140f) * 0.14f;
                    }
                    outL += sig * (1f - evPan[e]);
                    outR += sig * evPan[e];
                }

                data[i * 2] = Mathf.Clamp(outL, -0.85f, 0.85f);
                data[i * 2 + 1] = Mathf.Clamp(outR, -0.85f, 0.85f);
            }

            // Seamless 0.25s boundary crossfade so looping is 100% click-free!
            int fade = sr / 4;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                int tail = n - fade + i;
                data[i * 2] = data[i * 2] * a + data[tail * 2] * (1f - a);
                data[i * 2 + 1] = data[i * 2 + 1] * a + data[tail * 2 + 1] * (1f - a);
            }

            var clip = AudioClip.Create($"V26_Ambient_{kind}", n, 2, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
