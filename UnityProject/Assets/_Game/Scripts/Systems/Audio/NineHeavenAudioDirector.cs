using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Settings;

namespace Zaomeng.Systems.Audio
{
    public enum DynamicMusicState
    {
        Explore = 0,
        AlertCombat = 1,
        BossPhase1 = 2,
        BossPhase2 = 3,
        Cutscene = 4
    }

    /// <summary>
    /// 《忆西游》动态暗黑交响声场与空间混响总导演：
    /// - 四态平滑交叉淡入淡出配乐状态机（探索 / 遇敌预警 / Boss 一阶段 / Boss 二阶段 / 过场）；
    /// - 自动优先热检测会话 E 的 7 首暗黑 OST 专辑（Resources/Audio/OST_STier/），未入库时无损回退既有 NineHeavenAudio 曲库；
    /// - 依九重天所处重数自动切换真实空间声学混响（洞窟回声 / 高山峡风 / 雪峰吸音 / 朱廊木石共鸣 / 金顶宏阔）；
    /// - 完整兼容 VoiceDirector.DuckGain 人声闪避、StoryVideoPlayer 电影静音闪避、以及筋斗云低通滤波风啸。
    /// </summary>
    public sealed class NineHeavenAudioDirector : MonoBehaviour
    {
        public static NineHeavenAudioDirector Instance { get; private set; }

        static readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        static readonly string[] TierAmbiencePaths =
        {
            "NineHeavenAudio/Amb_01_CloudIsland",
            "NineHeavenAudio/Amb_02_StoneStairs",
            "NineHeavenAudio/Amb_07_GiantForest",
            "NineHeavenAudio/Amb_04_Volcano",
            "NineHeavenAudio/Amb_05_SnowPeak",
            "NineHeavenAudio/Amb_06_Thunderstorm",
            "NineHeavenAudio/Amb_03_CloudPalace",
            "NineHeavenAudio/Amb_08_HeavenPavilion",
            "NineHeavenAudio/Amb_09_GoldenSummit"
        };

        AudioSource sfxSource;
        AudioSource cloudWindSource;
        AudioSource ambSourceA;
        AudioSource ambSourceB;
        AudioSource bgmSourceA;
        AudioSource bgmSourceB;
        AudioSource stemExploreSource;
        AudioSource stemCombatSource;
        AudioSource cutsceneBgmSource;
        AudioReverbFilter reverbFilter;

        float cutsceneBgmTargetVol;
        bool videoMuteDuck;
        float videoDuckGain = 1f;
        bool useAmbA = true;
        bool useBgmA = true;
        int lastTierOrder = -1;
        float activeTierAmbVol = 0.24f;
        float activeBgmTargetVol = 0.36f;
        bool sceneHasNativeAudioManager;
        bool sTierOstAlbumInstalled;
        bool dualStemActive;
        string currentStemKey = "";
        float stemCombatBlend;
        float lastCombatEngageTime = -99f;
        float bgmCrossfadeRate = 0.40f;

        DynamicMusicState musicState = DynamicMusicState.Explore;
        string currentBgmPath = "";
        float nextStateEvalAt;
        AudioReverbPreset currentReverbPreset = AudioReverbPreset.Off;

        static AudioClip proceduralWindClip;

        public bool IsWindActive => cloudWindSource != null && cloudWindSource.isPlaying && cloudWindSource.volume > 0.01f;
        public int CachedClipCount => clipCache.Count;
        public DynamicMusicState CurrentMusicState => musicState;
        public AudioReverbPreset CurrentReverbPreset => currentReverbPreset;
        public bool IsDualStemModeActive => dualStemActive;
        public float CurrentCombatStemBlend => stemCombatBlend;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            clipCache.Clear();
        }

        public static NineHeavenAudioDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenAudioDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<NineHeavenAudioDirector>();
            return Instance;
        }

        void Awake()
        {
            Instance = this;
            NineHeavenAudioFeelCatalog.EnsureLoaded();
            sfxSource = Create2DSource("AudioDirector_SFX", false, 0.72f, attachReverb: true);
            cloudWindSource = Create2DSource("AudioDirector_CloudWind", true, 0f);
            ambSourceA = Create2DSource("AudioDirector_AmbA", true, 0f);
            ambSourceB = Create2DSource("AudioDirector_AmbB", true, 0f);
            bgmSourceA = Create2DSource("AudioDirector_BgmA", true, 0f);
            bgmSourceB = Create2DSource("AudioDirector_BgmB", true, 0f);
            stemExploreSource = Create2DSource("AudioDirector_StemExplore", true, 0f);
            stemCombatSource = Create2DSource("AudioDirector_StemCombat", true, 0f);
            cutsceneBgmSource = Create2DSource("AudioDirector_CutsceneBgm", true, 0f);
            cutsceneBgmSource.ignoreListenerPause = true;

            cloudWindSource.clip = LoadVerifiedClip("Audio/Traversal/TRV_Cloud_WindLoop") ?? EnsureProceduralWindClip();
        }

        void Start()
        {
            var nativeMgr = FindObjectOfType<NineHeavenAudioManager>();
            sceneHasNativeAudioManager = nativeMgr != null;
            sTierOstAlbumInstalled = LoadVerifiedClip("Audio/OST_STier/OST_01_T1_T2_KunlunAscent") != null;
            if (sceneHasNativeAudioManager && sTierOstAlbumInstalled && nativeMgr != null)
            {
                // 若 7 首 S 级暗黑唐宋史诗 OST 已入库，静默接管配乐层（保留原环境音层），彻底告别旧轻快仙侠曲
                var childSources = nativeMgr.GetComponentsInChildren<AudioSource>(true);
                for (int i = 0; i < childSources.Length; i++)
                {
                    var s = childSources[i];
                    if (s == null) continue;
                    string n = s.gameObject.name.ToLowerInvariant();
                    if (n.Contains("music") || n.Contains("bgm") || n.Contains("exp_") || n.Contains("boss"))
                        s.mute = true;
                }
            }
        }

        void OnEnable()
        {
            Instance = this;
            CloudSomersaultController.StateChanged += HandleFlightStateChanged;
            CloudSomersaultController.SlamLanded += HandleSlamLanded;
            HittableWorldProp.NoiseEmitted += HandlePropNoise;
            CombatEventBus.OnEnemyStaggered += HandleEnemyStaggered;
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;
            AchievementTracker.AchievementUnlocked += HandleAchievementUnlocked;
        }

        void OnDisable()
        {
            CloudSomersaultController.StateChanged -= HandleFlightStateChanged;
            CloudSomersaultController.SlamLanded -= HandleSlamLanded;
            HittableWorldProp.NoiseEmitted -= HandlePropNoise;
            CombatEventBus.OnEnemyStaggered -= HandleEnemyStaggered;
            CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            AchievementTracker.AchievementUnlocked -= HandleAchievementUnlocked;
            if (cloudWindSource != null && cloudWindSource.isPlaying) cloudWindSource.Stop();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource Create2DSource(string goName, bool loop, float vol, bool attachReverb = false)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = vol;
            if (attachReverb)
            {
                reverbFilter = go.AddComponent<AudioReverbFilter>();
                reverbFilter.reverbPreset = AudioReverbPreset.Mountains;
            }
            return src;
        }

        public static AudioClip LoadVerifiedClip(string resourcesPath)
        {
            if (string.IsNullOrEmpty(resourcesPath)) return null;
            if (clipCache.TryGetValue(resourcesPath, out var cached)) return cached;
            var clip = Resources.Load<AudioClip>(resourcesPath);
            if (clip != null) clipCache[resourcesPath] = clip;
            return clip;
        }

        /// <summary>优先尝试加载会话 E 暗黑交响 OST（Audio/OST_STier/...），缺失时无缝回退既有曲库。</summary>
        public static AudioClip LoadPreferredOst(string sTierOstPath, string fallbackPath, out string resolvedPath)
        {
            var sTier = LoadVerifiedClip(sTierOstPath);
            if (sTier != null)
            {
                resolvedPath = sTierOstPath;
                return sTier;
            }
            resolvedPath = fallbackPath;
            return LoadVerifiedClip(fallbackPath);
        }

        public bool PlayUiFoley(string cueName, float volume = 0.62f, float pitch = 1f)
        {
            return Sfx.TryPlayUi3AFoley(cueName, volume, pitch);
        }

        public bool PlayStinger(string stingerName, float volume = 0.74f)
        {
            return Sfx.PlayStinger(stingerName, volume);
        }

        public void PlayOneShot(string resourcesPath, float volume = 0.72f, float pitch = 1f)
        {
            if (sfxSource == null) return;
            var clip = LoadVerifiedClip(resourcesPath);
            if (clip == null) return;
            sfxSource.pitch = Mathf.Clamp(pitch, 0.6f, 1.5f);
            sfxSource.PlayOneShot(clip, volume * GameSettingsManager.SfxVolume);
        }

        public bool PlayCombatFeelEvent(string eventKey, Vector3 shakeDir, bool triggerJuice = true)
        {
            var def = NineHeavenAudioFeelCatalog.GetCombatFeel(eventKey);
            if (def == null || def.clips == null || def.clips.Length == 0) return false;
            string chosen = def.clips[Random.Range(0, def.clips.Length)];
            float jitter = Mathf.Clamp(def.pitchJitter, 0f, 0.25f);
            float pitch = 1f + Random.Range(-jitter, jitter);
            PlayOneShot(chosen, Mathf.Clamp(def.volume * 0.85f, 0.1f, 1f), pitch);
            if (triggerJuice && (def.hitstopSec > 0.001f || def.cameraShake > 0.001f))
                CombatFeelJuice.TriggerDataDriven(def.hitstopSec, def.cameraShake, shakeDir);
            return true;
        }

        public bool PlayWorldInteractSfx(string interactTag, float pitchOverride = 1f)
        {
            var def = NineHeavenAudioFeelCatalog.GetWorldInteract(interactTag);
            if (def == null || string.IsNullOrEmpty(def.clipPath)) return false;
            PlayOneShot(def.clipPath, Mathf.Clamp(def.volume * 0.82f, 0.1f, 1f), pitchOverride);
            return true;
        }

        public void PlayCutsceneBgm(string resourcesPath, float volume = 0.42f, bool loop = true)
        {
            if (cutsceneBgmSource == null || string.IsNullOrEmpty(resourcesPath)) return;
            var clip = LoadVerifiedClip(resourcesPath);
            if (clip == null) return;
            cutsceneBgmSource.loop = loop;
            if (cutsceneBgmSource.clip != clip || !cutsceneBgmSource.isPlaying)
            {
                cutsceneBgmSource.clip = clip;
                cutsceneBgmSource.volume = 0f;
                cutsceneBgmSource.Play();
            }
            cutsceneBgmTargetVol = Mathf.Clamp(volume, 0f, 0.85f);
            musicState = DynamicMusicState.Cutscene;
        }

        public void StopCutsceneBgm()
        {
            cutsceneBgmTargetVol = 0f;
            if (musicState == DynamicMusicState.Cutscene)
                musicState = DynamicMusicState.Explore;
        }

        /// <summary>供 StoryVideoPlayer 全屏放电影时丝滑静音闪避 BGM 与环境音。</summary>
        public void SetVideoMuteDuck(bool muted)
        {
            videoMuteDuck = muted;
        }

        /// <summary>
        /// Boss 1080p 实拍登场过场播毕瞬息调用：立即解除视频静音闪避、拉满战斗双轨 OST 并鸣响开战铜锣！
        /// </summary>
        public void TriggerPostBossIntroCombatResume(string bossMonsterId)
        {
            videoMuteDuck = false;
            videoDuckGain = 1f;
            cutsceneBgmTargetVol = 0f;
            lastCombatEngageTime = Time.unscaledTime;
            nextStateEvalAt = 0f;

            if (string.IsNullOrEmpty(bossMonsterId)) return;

            musicState = DynamicMusicState.BossPhase1;
            activeBgmTargetVol = 0.44f;
            bgmCrossfadeRate = 1.45f;
            stemCombatBlend = 0.90f;

            string upper = bossMonsterId.ToUpperInvariant();
            string stemBase = (upper == "MON_UW_GATE_WARDEN" || upper == "MON_UNDERWORLD_BOSS")
                ? "OST_UnderworldBoss"
                : (upper.Contains("JULINGSHEN") ? "OST_06_Boss_Julingshen_Epic" : "OST_05_Boss_MountainBeast");

            if (TryActivateDualStems(stemBase))
                dualStemActive = true;
            Sfx.UiBossAlertGong(perilous: true);
        }

        void HandleFlightStateChanged(CloudFlightState next)
        {
            if (next == CloudFlightState.SummonCloud)
            {
                if (!Sfx.PlayTraversalCue(Sfx.TrvCloudMountBurst, 0.78f))
                {
                    if (!PlayCombatFeelEvent("CloudSummonAndGlide", Vector3.up, triggerJuice: true))
                        PlayOneShot("CombatAudio/CloudSomersault", 0.68f, 1.0f);
                }
            }
            else if (next == CloudFlightState.CloudBoost || next == CloudFlightState.CloudDive)
            {
                if (!Sfx.PlayTraversalCue(Sfx.TrvCloudDiveWhoosh, 0.62f))
                    PlayOneShot("CombatAudio/FlameDash", 0.42f, 1.18f);
            }
        }

        void HandleSlamLanded(Vector3 pos, float radius)
        {
            if (!Sfx.PlayTraversalCue(Sfx.TrvCloudSlamImpact, 0.86f))
            {
                if (!PlayCombatFeelEvent("CloudSlamLanding", Vector3.down, triggerJuice: true))
                    PlayOneShot("CombatAudio/FireDemonLand", 0.80f, 0.94f);
            }
        }

        void HandlePropNoise(Vector3 pos, string subType)
        {
            if (subType == "BronzeBellEasterEgg" || subType == "ChimeEasterEgg")
            {
                if (!PlayWorldInteractSfx("BronzeBellHit", subType == "ChimeEasterEgg" ? 1.24f : 0.96f))
                    PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.76f, subType == "ChimeEasterEgg" ? 1.24f : 0.96f);
            }
            else
            {
                if (!PlayWorldInteractSfx("TreeShakeOrRockBreak", Random.Range(0.92f, 1.08f)))
                    PlayOneShot("StaffAudio/Stone", 0.60f, Random.Range(0.92f, 1.08f));
            }
        }

        void HandleEnemyStaggered(string monsterId, Vector3 pos, string reason)
        {
            if (!PlayCombatFeelEvent("GuardStoneBreak", Vector3.down, triggerJuice: false))
                PlayOneShot("CombatAudio/StaffComboSmashImpact", 0.82f, 0.95f);
        }

        void HandleEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            if (isBoss)
            {
                if (!Sfx.PlayStinger(Sfx.StingerBossVictory, 0.78f))
                {
                    if (!PlayCombatFeelEvent("BossDeath", Vector3.down, triggerJuice: true))
                        PlayOneShot("NineHeavenAudio/SFX_Boss_Victory", 0.78f, 1.0f);
                }
            }
            else
            {
                PlayCombatFeelEvent("EnemyDeath", Vector3.down, triggerJuice: false);
            }
        }

        void HandleAchievementUnlocked(AchievementUnlockNotice notice)
        {
            if (notice != null && notice.isGrand)
            {
                if (!PlayWorldInteractSfx("AchievementUnlocked", 1.0f))
                    PlayOneShot("NineHeavenAudio/SFX_Boss_Victory", 0.68f, 1.0f);
            }
            else
            {
                if (!PlayWorldInteractSfx("SkyGateWaypointIgnite", 1.16f))
                    PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.56f, 1.18f);
            }
        }

        void Update()
        {
            UpdateCloudWindSound();
            UpdateCutsceneBgmFade();

            if (Time.unscaledTime >= nextStateEvalAt)
            {
                nextStateEvalAt = Time.unscaledTime + 0.40f;
                EvaluateDynamicSoundscape();
            }

            if (!sceneHasNativeAudioManager)
                UpdateFallbackTierAmbience();
            if (!sceneHasNativeAudioManager || sTierOstAlbumInstalled)
                UpdateDynamicBgmCrossfade();
        }

        void EvaluateDynamicSoundscape()
        {
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int ord = tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1;
            string sceneName = SceneManager.GetActiveScene().name;
            bool inUnderworldScene = !string.IsNullOrEmpty(sceneName)
                && sceneName.IndexOf("Underworld", System.StringComparison.OrdinalIgnoreCase) >= 0;

            // 1. 按所处重天或幽冥地府动态切换真实空间声学混响
            AudioReverbPreset desiredReverb = inUnderworldScene ? AudioReverbPreset.Cave : ResolveReverbForTier(ord);
            if (desiredReverb != currentReverbPreset)
            {
                currentReverbPreset = desiredReverb;
                if (reverbFilter != null) reverbFilter.reverbPreset = currentReverbPreset;
            }

            if (cutsceneBgmTargetVol > 0.01f)
            {
                musicState = DynamicMusicState.Cutscene;
                return;
            }

            // 2. 自动感知探索 / 遇敌 / Boss 一阶段 / Boss 二阶段（含第一幕鬼门锁魂判官专属双轨 OST_UnderworldBoss）
            DynamicMusicState nextState = DynamicMusicState.Explore;
            bool underworldBossEngaged = false;
            MythEnemyBase activeUnderworldBoss = null;
            var enemies = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead || !e.IsEngaged) continue;
                bool isUwBoss = !string.IsNullOrEmpty(e.monsterId)
                    && (e.monsterId == "MON_UW_GATE_WARDEN" || e.monsterId == "MON_UNDERWORLD_BOSS");
                if (e.IsBoss)
                {
                    if (isUwBoss)
                    {
                        underworldBossEngaged = true;
                        activeUnderworldBoss = e;
                    }
                    nextState = e.BossPhase >= 2 ? DynamicMusicState.BossPhase2 : DynamicMusicState.BossPhase1;
                    break;
                }
                if (nextState == DynamicMusicState.Explore)
                    nextState = DynamicMusicState.AlertCombat;
            }
            musicState = nextState;

            if ((sceneHasNativeAudioManager && !sTierOstAlbumInstalled && !underworldBossEngaged) || MainMenu.IsOpen) return;

            bool postEnding = Zaomeng.Systems.Save.UnifiedSaveManager.HasWorldFlag("FLAG_SOUTH_GATE_REVEALED")
                           || Zaomeng.Systems.Save.UnifiedSaveManager.HasWorldFlag("FLAG_NH_COMPLETED");
            ResolveDesiredBgmTrack(musicState, ord, postEnding, out string ostPath, out string fallbackPath, out float targetVol, out float fadeRate);
            activeBgmTargetVol = targetVol;
            bgmCrossfadeRate = fadeRate;

            // 优先探测会话 E 互动双轨（含第一幕鬼门锁魂判官专属 OST_UnderworldBoss_Explore & _Combat），毫秒级同相位无缝切换！
            string stemBase = (underworldBossEngaged || inUnderworldScene)
                ? "OST_UnderworldBoss"
                : ResolveStemBaseName(ord, musicState, postEnding);
            if (TryActivateDualStems(stemBase))
            {
                dualStemActive = true;
                if (activeUnderworldBoss != null)
                    MuteDuplicateLocalBossBgm(activeUnderworldBoss);
                return;
            }
            // 若地府双轨文件暂未就绪，优雅回退常规战曲（0 报错）
            if (stemBase == "OST_UnderworldBoss")
            {
                string fbStem = ResolveStemBaseName(ord, musicState, postEnding);
                if (TryActivateDualStems(fbStem))
                {
                    dualStemActive = true;
                    return;
                }
            }

            dualStemActive = false;
            var clip = LoadPreferredOst(ostPath, fallbackPath, out string chosenPath);
            if (clip != null && chosenPath != currentBgmPath)
            {
                currentBgmPath = chosenPath;
                useBgmA = !useBgmA;
                var incoming = useBgmA ? bgmSourceA : bgmSourceB;
                if (incoming != null)
                {
                    incoming.clip = clip;
                    incoming.volume = 0f;
                    incoming.Play();
                }
            }
        }

        public static string ResolveStemBaseName(int tierOrder, DynamicMusicState st, bool postEnding)
        {
            if (st == DynamicMusicState.BossPhase1 || st == DynamicMusicState.BossPhase2)
                return "OST_06_Boss_Julingshen_Epic";
            if (postEnding && tierOrder >= 9)
                return "OST_07_Ending_CloudAndSouthGate";
            if (tierOrder <= 2) return "OST_01_T1_T2_KunlunAscent";
            if (tierOrder <= 4) return "OST_02_T3_T4_JianmuAndEmber";
            if (tierOrder <= 6) return "OST_03_T5_T6_FrostAndThunder";
            return "OST_04_T7_T8_JadeAndHistory";
        }

        static void MuteDuplicateLocalBossBgm(MythEnemyBase boss)
        {
            if (boss == null) return;
            var sources = boss.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                var s = sources[i];
                if (s != null && s.loop && !s.mute)
                    s.mute = true;
            }
        }

        public bool TryActivateDualStems(string stemBase)
        {
            if (string.IsNullOrEmpty(stemBase) || stemExploreSource == null || stemCombatSource == null) return false;
            if (dualStemActive && stemBase == currentStemKey && stemExploreSource.clip != null && stemCombatSource.clip != null)
                return true;

            // 严格对齐会话 E 交接规范：兼容 <Track>_Explore_Stem 与 <Track>_Explore（如 OST_UnderworldBoss_Explore/Combat）
            var expClip = LoadVerifiedClip("Audio/AdaptiveOST/" + stemBase + "_Explore_Stem")
                       ?? LoadVerifiedClip("Audio/AdaptiveOST/" + stemBase + "_Explore")
                       ?? LoadVerifiedClip("Audio/OST_Stems/" + stemBase + "_Explore");
            var cbtClip = LoadVerifiedClip("Audio/AdaptiveOST/" + stemBase + "_Combat_Stem")
                       ?? LoadVerifiedClip("Audio/AdaptiveOST/" + stemBase + "_Combat")
                       ?? LoadVerifiedClip("Audio/OST_Stems/" + stemBase + "_Combat");
            if (expClip == null || cbtClip == null)
                return false;

            currentStemKey = stemBase;
            stemExploreSource.Stop();
            stemCombatSource.Stop();
            stemExploreSource.clip = expClip;
            stemCombatSource.clip = cbtClip;
            stemExploreSource.loop = true;
            stemCombatSource.loop = true;
            stemExploreSource.volume = 0f;
            stemCombatSource.volume = 0f;

            // 毫秒级锁相起播：两轨在精确相同的 DSP 时钟起点同步起播并持续循环（0 采样相位漂移）
            double dspStart = AudioSettings.dspTime + 0.08;
            stemExploreSource.PlayScheduled(dspStart);
            stemCombatSource.PlayScheduled(dspStart);
            return true;
        }

        public static AudioReverbPreset ResolveReverbForTier(int tierOrder)
        {
            switch (tierOrder)
            {
                case 1:
                case 2: return AudioReverbPreset.Mountains;    // 高山峡风
                case 3:
                case 4: return AudioReverbPreset.Cave;         // 建木深林 / 炎火洞窟回声
                case 5: return AudioReverbPreset.PaddedCell;   // 寒峰风雪吸音静谧
                case 6: return AudioReverbPreset.Plain;        // 雷泽旷野雷鸣
                case 7:
                case 8: return AudioReverbPreset.Hallway;      // 玉槛朱廊木石共鸣
                case 9: return AudioReverbPreset.Arena;        // 阊阖金顶宏阔空间
                default: return AudioReverbPreset.Mountains;
            }
        }

        static void ResolveDesiredBgmTrack(DynamicMusicState st, int tierOrder, bool postEnding,
            out string sTierOst, out string fallback, out float vol, out float fadeRate)
        {
            switch (st)
            {
                case DynamicMusicState.BossPhase2:
                    sTierOst = "Audio/OST_STier/OST_06_Boss_Julingshen_Epic";
                    fallback = "NineHeavenAudio/BGM_Boss_Phase2";
                    vol = 0.46f;
                    fadeRate = 1.25f; // 0.8s 快速切入终局死战
                    return;
                case DynamicMusicState.BossPhase1:
                    sTierOst = "Audio/OST_STier/OST_06_Boss_Julingshen_Epic";
                    fallback = "NineHeavenAudio/BGM_Boss_Phase1";
                    vol = 0.42f;
                    fadeRate = 1.25f;
                    return;
                case DynamicMusicState.AlertCombat:
                    sTierOst = "Audio/OST_STier/OST_05_Boss_MountainBeast";
                    fallback = "NineHeavenAudio/BGM_Combat_Skirmish";
                    vol = 0.36f;
                    fadeRate = 1.10f;
                    return;
                default:
                    fadeRate = 0.40f; // 2.5s 平滑交叉淡化
                    if (postEnding && tierOrder >= 9)
                    {
                        sTierOst = "Audio/OST_STier/OST_07_Ending_CloudAndSouthGate";
                        fallback = "NineHeavenAudio/Exp_Act3_Summit_01";
                        vol = 0.34f;
                        return;
                    }
                    if (tierOrder <= 2)
                    {
                        sTierOst = "Audio/OST_STier/OST_01_T1_T2_KunlunAscent";
                        fallback = "NineHeavenAudio/Exp_Act1_Ascend_01";
                    }
                    else if (tierOrder <= 4)
                    {
                        sTierOst = "Audio/OST_STier/OST_02_T3_T4_JianmuAndEmber";
                        fallback = "NineHeavenAudio/Exp_Act2_FlameFrost_01";
                    }
                    else if (tierOrder <= 6)
                    {
                        sTierOst = "Audio/OST_STier/OST_03_T5_T6_FrostAndThunder";
                        fallback = "NineHeavenAudio/Exp_Act2_FlameFrost_01";
                    }
                    else
                    {
                        sTierOst = "Audio/OST_STier/OST_04_T7_T8_JadeAndHistory";
                        fallback = "NineHeavenAudio/Exp_Act3_Summit_01";
                    }
                    vol = 0.32f;
                    return;
            }
        }

        void UpdateDynamicBgmCrossfade()
        {
            float dt = Time.unscaledDeltaTime * Mathf.Max(0.25f, bgmCrossfadeRate);
            bool suppress = MainMenu.IsOpen || cutsceneBgmTargetVol > 0.01f;
            float envMul = suppress ? 0f : (VoiceDirector.DuckGain * GameSettingsManager.BgmVolume * videoDuckGain);

            if (dualStemActive && stemExploreSource != null && stemCombatSource != null)
            {
                // 压低单轨备用音源
                if (bgmSourceA != null && bgmSourceA.isPlaying)
                {
                    bgmSourceA.volume = Mathf.MoveTowards(bgmSourceA.volume, 0f, dt * 2f);
                    if (bgmSourceA.volume <= 0.002f) bgmSourceA.Stop();
                }
                if (bgmSourceB != null && bgmSourceB.isPlaying)
                {
                    bgmSourceB.volume = Mathf.MoveTowards(bgmSourceB.volume, 0f, dt * 2f);
                    if (bgmSourceB.volume <= 0.002f) bgmSourceB.Stop();
                }

                bool inCombatState = musicState == DynamicMusicState.AlertCombat
                                  || musicState == DynamicMusicState.BossPhase1
                                  || musicState == DynamicMusicState.BossPhase2;
                if (inCombatState)
                    lastCombatEngageTime = Time.unscaledTime;

                // 严格按会话 E 声学交接单：脱战后保留 3.0s 情绪宽限，战斗 0.65s S-Curve 叠入、脱战 2.40s 缓缓回落
                bool holdCombat = inCombatState || (Time.unscaledTime - lastCombatEngageTime) < 3.0f;
                float targetBlend = holdCombat ? 1.0f : 0.0f;
                float blendRate = targetBlend > stemCombatBlend ? (1f / 0.65f) : (1f / 2.40f);
                stemCombatBlend = Mathf.MoveTowards(stemCombatBlend, targetBlend, Time.unscaledDeltaTime * blendRate);

                // S-Curve 平滑曲线 + 加法相位叠加（Explore 常驻 1.0，Boss P2 为 Explore 0.92 + Combat 1.05）
                float sCurve = stemCombatBlend * stemCombatBlend * (3f - 2f * stemCombatBlend);
                float exploreLayerMul = musicState == DynamicMusicState.BossPhase2 ? Mathf.Lerp(1.0f, 0.92f, sCurve) : 1.0f;
                float combatLayerMul = musicState == DynamicMusicState.BossPhase2 ? 1.05f : 1.0f;

                float masterGain = activeBgmTargetVol * envMul;
                stemExploreSource.volume = Mathf.MoveTowards(stemExploreSource.volume, masterGain * exploreLayerMul, Time.unscaledDeltaTime * 1.4f);
                stemCombatSource.volume = masterGain * sCurve * combatLayerMul;

                // 轻柔防漂移锁相检查
                if (stemExploreSource.isPlaying && stemCombatSource.isPlaying && stemExploreSource.clip != null && stemCombatSource.clip != null)
                {
                    int diff = Mathf.Abs(stemExploreSource.timeSamples - stemCombatSource.timeSamples);
                    if (diff > 2048 && stemExploreSource.timeSamples < stemCombatSource.clip.samples)
                        stemCombatSource.timeSamples = stemExploreSource.timeSamples;
                }
                return;
            }

            if (stemExploreSource != null && stemExploreSource.isPlaying)
            {
                stemExploreSource.volume = Mathf.MoveTowards(stemExploreSource.volume, 0f, dt * 2f);
                if (stemExploreSource.volume <= 0.002f) stemExploreSource.Stop();
            }
            if (stemCombatSource != null && stemCombatSource.isPlaying)
            {
                stemCombatSource.volume = Mathf.MoveTowards(stemCombatSource.volume, 0f, dt * 2f);
                if (stemCombatSource.volume <= 0.002f) stemCombatSource.Stop();
            }

            var active = useBgmA ? bgmSourceA : bgmSourceB;
            var outgoing = useBgmA ? bgmSourceB : bgmSourceA;
            if (active != null && active.clip != null)
                active.volume = Mathf.MoveTowards(active.volume, activeBgmTargetVol * envMul, dt);
            if (outgoing != null && outgoing.isPlaying)
            {
                outgoing.volume = Mathf.MoveTowards(outgoing.volume, 0f, dt);
                if (outgoing.volume <= 0.002f) outgoing.Stop();
            }
        }

        void UpdateCutsceneBgmFade()
        {
            videoDuckGain = Mathf.MoveTowards(videoDuckGain, videoMuteDuck ? 0f : 1f, Time.unscaledDeltaTime * 3.5f);
            if (cutsceneBgmSource == null) return;
            float dt = Time.unscaledDeltaTime * 0.85f;
            float target = cutsceneBgmTargetVol * VoiceDirector.DuckGain * GameSettingsManager.BgmVolume * videoDuckGain;
            cutsceneBgmSource.volume = Mathf.MoveTowards(cutsceneBgmSource.volume, target, dt);
            if (cutsceneBgmTargetVol <= 0.001f && cutsceneBgmSource.volume <= 0.002f && cutsceneBgmSource.isPlaying)
                cutsceneBgmSource.Stop();
        }

        void UpdateCloudWindSound()
        {
            if (cloudWindSource == null) return;
            var cloud = CloudSomersaultController.Instance;
            bool flying = cloud != null && cloud.IsFlying && !MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld;

            float targetVol = 0f;
            float targetPitch = 0.82f;
            if (flying)
            {
                if (!cloudWindSource.isPlaying) cloudWindSource.Play();
                bool boost = cloud.State == CloudFlightState.CloudBoost || cloud.State == CloudFlightState.CloudDive;
                targetVol = boost ? 0.30f : 0.14f;
                targetPitch = boost ? 1.28f : 0.92f;
            }

            float dt = Time.unscaledDeltaTime;
            cloudWindSource.volume = Mathf.MoveTowards(cloudWindSource.volume, targetVol * videoDuckGain, dt * (flying ? 0.65f : 0.85f));
            cloudWindSource.pitch = Mathf.Lerp(cloudWindSource.pitch, targetPitch, 1f - Mathf.Exp(-5f * dt));
            if (!flying && cloudWindSource.volume <= 0.002f && cloudWindSource.isPlaying)
                cloudWindSource.Stop();
        }

        void UpdateFallbackTierAmbience()
        {
            if (MainMenu.IsOpen) return;
            string sceneName = SceneManager.GetActiveScene().name;
            bool inUnderworld = !string.IsNullOrEmpty(sceneName)
                && sceneName.IndexOf("Underworld", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int ord = inUnderworld ? 0 : (tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1);
            if (ord != lastTierOrder)
            {
                lastTierOrder = ord;
                string ambPath;
                if (inUnderworld)
                {
                    ambPath = "Audio/Ambience/AMB_Underworld_ChainsWind";
                    activeTierAmbVol = 0.28f;
                }
                else
                {
                    var tierCfg = tier != null ? NineHeavenAudioFeelCatalog.GetTierAmbience(tier.zoneId) : NineHeavenAudioFeelCatalog.GetTierAmbienceByOrder(ord);
                    ambPath = (tierCfg != null && !string.IsNullOrEmpty(tierCfg.ambiencePath))
                        ? tierCfg.ambiencePath
                        : TierAmbiencePaths[ord - 1];
                    activeTierAmbVol = tierCfg != null && tierCfg.volume > 0.05f ? tierCfg.volume * 0.36f : 0.24f;
                }

                var clip = LoadVerifiedClip(ambPath);
                if (clip != null)
                {
                    useAmbA = !useAmbA;
                    var incoming = useAmbA ? ambSourceA : ambSourceB;
                    if (incoming.clip != clip)
                    {
                        incoming.clip = clip;
                        incoming.volume = 0f;
                        incoming.Play();
                    }
                }
            }

            float dt = Time.unscaledDeltaTime * 0.22f;
            var activeSrc = useAmbA ? ambSourceA : ambSourceB;
            var fadeSrc = useAmbA ? ambSourceB : ambSourceA;
            if (activeSrc != null && activeSrc.clip != null)
                activeSrc.volume = Mathf.MoveTowards(activeSrc.volume, activeTierAmbVol * VoiceDirector.DuckGain * GameSettingsManager.AmbientVolume * videoDuckGain, dt);
            if (fadeSrc != null && fadeSrc.isPlaying)
            {
                fadeSrc.volume = Mathf.MoveTowards(fadeSrc.volume, 0f, dt);
                if (fadeSrc.volume <= 0.002f) fadeSrc.Stop();
            }
        }

        static AudioClip EnsureProceduralWindClip()
        {
            if (proceduralWindClip != null) return proceduralWindClip;
            const int sampleRate = 22050;
            const int samples = sampleRate * 24 / 10;
            var data = new float[samples];
            var rng = new System.Random(108);

            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += 0.045f * (white - lp1);
                lp2 += 0.032f * (lp1 - lp2);
                float t = i / (float)samples;
                float mod = 0.78f + 0.22f * Mathf.Sin(t * Mathf.PI * 2f);
                data[i] = Mathf.Clamp(lp2 * 4.2f * mod, -0.65f, 0.65f);
            }

            int fade = sampleRate * 15 / 100;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = Mathf.Lerp(data[samples - fade + i], data[i], k);
            }

            proceduralWindClip = AudioClip.Create("CloudWindLoop", samples, 1, sampleRate, false);
            proceduralWindClip.SetData(data, 0);
            return proceduralWindClip;
        }
    }
}
