using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RealmAtmosphere))]
    public sealed class NineHeavenAudioManager : MonoBehaviour
    {
        public enum MusicState { Exploration, Skirmish, BossPhase1, BossPhase2, Victory }

        const string ResourcePath = "NineHeavenAudio/";
        const string CavernClip = "Amb_Underworld_Cavern";
        public bool InUnderworld { get; set; }
        const string BossPhase1Clip = "BGM_Boss_Phase1";
        const string BossPhase2Clip = "BGM_Boss_Phase2";
        const float StingerFade = 0.8f;

        static readonly string[] AmbienceClips =
        {
            "Amb_01_CloudIsland", "Amb_02_StoneStairs", "Amb_03_CloudPalace",
            "Amb_04_Volcano", "Amb_05_SnowPeak", "Amb_06_Thunderstorm",
            "Amb_07_GiantForest", "Amb_08_HeavenPavilion", "Amb_09_GoldenSummit"
        };

        static readonly string[] ExplorationClips =
        {
            "Exp_Act1_Ascend", "Exp_Act2_Trials", "Exp_Act3_Summit"
        };

        [Header("九重天音量")]
        [SerializeField, Range(0f, 1f)] float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] float sfxVolume = 0.75f;

        public MusicState CurrentState { get; private set; }
        public int CurrentTier { get; private set; }
        public float TierProgress { get; private set; }
        public bool IsPaused { get; private set; }
        public float PauseGain { get; private set; } = 1f;
        public float AmbienceDuck { get; private set; } = 1f;

        sealed class LoopVoice
        {
            public AudioSource Source;
            public float Gain;
        }

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, List<AudioClip>> stepVariants = new Dictionary<string, List<AudioClip>>();
        readonly System.Random random = new System.Random();
        readonly LoopVoice[] ambience = new LoopVoice[2];
        LoopVoice phase1, phase2, cavern;
        AudioSource stinger, bell, victory, footsteps;
        RealmAtmosphere realm;
        Motor3D motor;
        Transform player;
        Damageable bossHealth;
        float stingerRemaining, stingerGain, stepCycle;
        bool wasMainMenuOpen, stingerScheduled, stingerFading, bossDefeated, victoryPending;

        void Awake()
        {
            realm = GetComponent<RealmAtmosphere>();
            for (int i = 0; i < ambience.Length; i++) ambience[i] = CreateLoop();
            phase1 = CreateLoop();
            cavern = CreateLoop();
            phase2 = CreateLoop();
            stinger = CreateSource(false);
            bell = CreateSource(false);
            victory = CreateSource(false);
            footsteps = CreateSource(false);
        }

        void OnEnable()
        {
            realm.TierChanged += OnTierChanged;
            wasMainMenuOpen = MainMenu.IsOpen;
        }

        void OnDisable()
        {
            realm.TierChanged -= OnTierChanged;
            BindBossHealth(null);
            foreach (LoopVoice voice in ambience) StopLoop(voice);
            StopLoop(phase1);
            StopLoop(cavern);
            StopLoop(phase2);
            stinger.Stop();
            bell.Stop();
            victory.Stop();
            footsteps.Stop();
            stingerScheduled = stingerFading = false;
            stingerGain = 0f;
            stepCycle = 0f;
        }

        void LateUpdate()
        {
            float fadeDelta = Time.unscaledDeltaTime;
            IsPaused = MainMenu.IsOpen || Time.timeScale <= 0f;
            PauseGain = Mathf.MoveTowards(PauseGain, IsPaused ? 0.35f : 1f, fadeDelta / 0.35f);

            if (player != realm.player)
            {
                player = realm.player;
                motor = player != null ? player.GetComponent<Motor3D>() : null;
                stepCycle = 0f;
            }
            if (player != null)
            {
                TierProgress = LevelLayout.TierProgress(player.position.z);
                CurrentTier = Mathf.Min(Mathf.FloorToInt(TierProgress), LevelLayout.TierCount - 1);
            }

            float gameplayDelta = IsPaused ? 0f : Time.deltaTime;
            UpdateCombatState();
            bool combat = IsBossMusic(CurrentState);
            AmbienceDuck = Mathf.MoveTowards(AmbienceDuck, combat ? 0.5f : 1f, fadeDelta * 0.8f);

            float master = masterVolume * PauseGain * (1f - MainMenu.TitleMusicGain);
            float voiceDuck = Zaomeng.Systems.Audio.VoiceDirector.DuckGain;
            UpdateAmbience(master * ambienceVolume * AmbienceDuck * voiceDuck, fadeDelta);
            UpdateMusic(master * musicVolume * voiceDuck * (InUnderworld ? 0f : 1f), fadeDelta, InUnderworld ? 0f : gameplayDelta);

            bell.volume = victory.volume = footsteps.volume = master * sfxVolume;
            if (victoryPending)
            {
                PlayCue(victory, "SFX_Boss_Victory");
                victoryPending = false;
            }
            UpdateFootsteps(gameplayDelta);
            wasMainMenuOpen = MainMenu.IsOpen;
        }

        void UpdateCombatState()
        {
            if (bossDefeated)
            {
                CurrentState = MusicState.Victory;
                return;
            }

            TravelEnemyAI boss = null;
            var enemies = TravelEnemyAI.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                TravelEnemyAI enemy = enemies[i];
                if (enemy.gameObject.scene != gameObject.scene) continue;
                if (enemy.isBoss) boss = enemy;
            }

            BindBossHealth(boss != null ? boss.Health : null);
            if (boss != null && boss.Current == TravelEnemyAI.State.Dead)
            {
                MarkVictory();
                return;
            }

            if (boss != null && boss.IsCombatEngaged)
            {
                bool phaseTwo = boss.phase >= 2 || boss.Health.HealthPercent <= 0.5f;
                CurrentState = phaseTwo ? MusicState.BossPhase2 : MusicState.BossPhase1;
            }
            else
            {
                CurrentState = MusicState.Exploration;
            }
        }

        void BindBossHealth(Damageable health)
        {
            if (bossHealth == health) return;
            if (bossHealth != null) bossHealth.Died -= OnBossDied;
            bossHealth = health;
            if (bossHealth != null) bossHealth.Died += OnBossDied;
        }

        void OnBossDied(DamageInfo damage)
        {
            MarkVictory();
        }

        void MarkVictory()
        {
            if (bossDefeated) return;
            bossDefeated = true;
            victoryPending = true;
            CurrentState = MusicState.Victory;
        }

        void UpdateAmbience(float volume, float dt)
        {
            FadeLoop(cavern, CavernClip, InUnderworld ? 1f : 0f, volume, dt, 0.8f);
            if (InUnderworld)
            {
                foreach (LoopVoice voice in ambience)
                    FadeLoop(voice, null, 0f, volume, dt, 0.8f);
                return;
            }
            int next = Mathf.Min(CurrentTier + 1, AmbienceClips.Length - 1);
            float blend = next == CurrentTier ? 0f : Mathf.SmoothStep(0f, 1f, TierProgress - CurrentTier);

            // A tier keeps its source when it moves between the current and next slots.
            int currentVoice = CurrentTier % ambience.Length;
            FadeLoop(ambience[currentVoice], AmbienceClips[CurrentTier], 1f - blend, volume, dt, 0.3f);
            FadeLoop(ambience[1 - currentVoice], AmbienceClips[next], blend, volume, dt, 0.3f);
        }

        void UpdateMusic(float volume, float fadeDelta, float gameplayDelta)
        {
            bool switchingBossPhase = CurrentState == MusicState.BossPhase2 && phase1.Gain > 0f;
            FadeLoop(phase1, BossPhase1Clip, CurrentState == MusicState.BossPhase1 ? 1f : 0f,
                volume, fadeDelta, switchingBossPhase ? 1.5f : 0.8f);
            FadeLoop(phase2, BossPhase2Clip, CurrentState == MusicState.BossPhase2 ? 1f : 0f,
                volume, fadeDelta, CurrentState == MusicState.BossPhase2 ? 1.5f : 0.8f);

            bool allowStinger = player != null && CurrentState == MusicState.Exploration
                && CurrentTier < LevelLayout.TierCount - 1;
            if (!allowStinger)
            {
                stingerScheduled = false;
                stingerFading = stinger.isPlaying;
            }
            if (stingerFading)
            {
                stingerGain = Mathf.MoveTowards(stingerGain, 0f, fadeDelta / StingerFade);
                if (stingerGain == 0f)
                {
                    stinger.Stop();
                    stingerFading = false;
                }
            }
            if (allowStinger && gameplayDelta > 0f)
            {
                if (!stingerScheduled) ScheduleStinger();
                stingerRemaining -= gameplayDelta;
                if (stingerRemaining <= 0f && !stinger.isPlaying)
                {
                    ScheduleStinger();
                    AudioClip clip = LoadExplorationClip(ExplorationClips[CurrentTier / 3]);
                    if (clip != null)
                    {
                        stingerGain = 1f;
                        stinger.volume = volume;
                        stinger.clip = clip;
                        stinger.Play();
                    }
                }
            }
            stinger.volume = volume * stingerGain;
        }

        void ScheduleStinger()
        {
            stingerScheduled = true;
            stingerRemaining = Mathf.Lerp(18f, 35f, (float)random.NextDouble());
        }

        AudioClip LoadExplorationClip(string name)
        {
            AudioClip single = LoadClip(name);
            if (single != null) return single;

            AudioClip first = LoadClip(name + "_01");
            AudioClip second = LoadClip(name + "_02");
            if (first == null) return second;
            if (second == null) return first;
            return random.Next(2) == 0 ? first : second;
        }

        void OnTierChanged()
        {
            if (InUnderworld || MainMenu.IsOpen || wasMainMenuOpen || Time.timeScale <= 0f) return;
            PlayCue(bell, "SFX_RealmGate_Bell", Mathf.Lerp(0.97f, 1.03f, (float)random.NextDouble()));
        }

        void UpdateFootsteps(float dt)
        {
            if (dt <= 0f || CurrentState == MusicState.Victory || motor == null || !motor.isActiveAndEnabled
                || !motor.IsGrounded || motor.IsDashing || motor.Planar.sqrMagnitude < 0.25f
                || motor.HorizontalSpeed < 0.5f)
            {
                stepCycle = 0f;
                return;
            }

            stepCycle += dt / Mathf.Lerp(0.55f, 0.24f, Mathf.InverseLerp(0.5f, 8f, motor.HorizontalSpeed));
            if (stepCycle < 1f) return;
            stepCycle %= 1f;

            string material = "Stone";
            switch (InUnderworld ? -1 : CurrentTier)
            {
                case 3: material = "Volcano"; break;
                case 4: material = "Snow"; break;
                case 6: material = "Forest"; break;
            }

            if (!stepVariants.TryGetValue(material, out var variants))
            {
                variants = new List<AudioClip>(3);
                string name = "SFX_Step_" + material;
                for (int i = 0; i < 3; i++)
                {
                    AudioClip clip = LoadClip(name + "_" + i);
                    if (clip != null) variants.Add(clip);
                }
                if (variants.Count == 0)
                {
                    AudioClip fallback = LoadClip(name);
                    if (fallback != null) variants.Add(fallback);
                }
                stepVariants.Add(material, variants);
            }
            footsteps.pitch = InUnderworld ? Mathf.Lerp(0.86f, 0.96f, (float)random.NextDouble()) : 1f;
            if (variants.Count > 0) footsteps.PlayOneShot(variants[random.Next(variants.Count)]);
        }

        static bool IsBossMusic(MusicState state)
        {
            return state == MusicState.BossPhase1 || state == MusicState.BossPhase2;
        }

        AudioClip LoadClip(string name)
        {
            if (!clips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>(ResourcePath + name);
                clips.Add(name, clip);
            }
            return clip;
        }

        AudioSource CreateSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        LoopVoice CreateLoop()
        {
            return new LoopVoice { Source = CreateSource(true) };
        }

        void FadeLoop(LoopVoice voice, string name, float target, float volume, float dt, float duration)
        {
            AudioClip desired = target > 0f ? LoadClip(name) : null;
            AudioSource source = voice.Source;
            float step = dt / duration;
            if (source.clip != desired)
            {
                // Teleports can change both ambience clips at once. Retire each voice before reusing it.
                voice.Gain = Mathf.MoveTowards(voice.Gain, 0f, step);
                if (voice.Gain == 0f)
                {
                    StopLoop(voice);
                    if (desired != null)
                    {
                        source.clip = desired;
                        source.Play();
                    }
                }
                else
                {
                    source.volume = volume * voice.Gain;
                    return;
                }
            }
            voice.Gain = Mathf.MoveTowards(voice.Gain, desired != null ? target : 0f, step);
            source.volume = volume * voice.Gain;
        }

        static void StopLoop(LoopVoice voice)
        {
            voice.Gain = 0f;
            voice.Source.volume = 0f;
            voice.Source.Stop();
            voice.Source.clip = null;
        }

        void PlayCue(AudioSource source, string name, float pitch = 1f)
        {
            AudioClip clip = LoadClip(name);
            if (clip == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip);
        }
    }

#if UNITY_EDITOR
    [UnityEditor.CustomEditor(typeof(NineHeavenAudioManager))]
    sealed class NineHeavenAudioManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var audio = (NineHeavenAudioManager)target;
            UnityEditor.EditorGUILayout.Space();
            UnityEditor.EditorGUILayout.LabelField("运行状态", UnityEditor.EditorStyles.boldLabel);
            UnityEditor.EditorGUILayout.LabelField("音乐状态", audio.CurrentState.ToString());
            UnityEditor.EditorGUILayout.LabelField("重天 / 连续进度", $"{audio.CurrentTier + 1} / {audio.TierProgress:F2}");
            UnityEditor.EditorGUILayout.LabelField("暂停 / 增益", $"{(audio.IsPaused ? "是" : "否")} / {audio.PauseGain:F2}");
            UnityEditor.EditorGUILayout.LabelField("环境压低增益", audio.AmbienceDuck.ToString("F2"));
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying;
    }
#endif
}
