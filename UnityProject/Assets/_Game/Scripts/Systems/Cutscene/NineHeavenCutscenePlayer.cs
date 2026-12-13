using System;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Cutscene
{
    /// <summary>
    /// 《忆西游》上篇电影过场总导演（完整支持 9 场 L2 实机多机位过场 + L3 主线大片 + 6 支 1080p 宋刻鎏金 Boss 实拍过场）：
    /// - [DefaultExecutionOrder(980)] 在 LateUpdate 优雅接管 Camera.main 运镜与 FOV，播完无损归位；
    /// - 优先直读 shot.voicePath（Resources/Voice/Cutscene/...），缺省自动回退已有 NPC/对话/Boss 配音，并与 AudioDirector 平滑闪避；
    /// - 首次踏入对应 Boss 领地/遭遇战时，自动优先触发 StreamingAssets/Cinematics/BossIntros/ 对应 1080p 电影（B01~B06），
    ///   每档仅播一次并持久化，缺失时优雅回退 L2 实机镜头，零卡死零重复打断；
    /// - 击败巨灵神触发 ON_BOSS_JULINGSHEN_DEFEATED 时自动播放终幕大片并解锁 B06 南天门眺望过场。
    /// </summary>
    [DefaultExecutionOrder(980)]
    public sealed class NineHeavenCutscenePlayer : MonoBehaviour
    {
        const string ModalId = "NineHeavenCutscene";
        const string PlayedFlagPrefix = "CS_PLAYED:";

        public static NineHeavenCutscenePlayer Instance { get; private set; }
        public static bool IsPlaying => (Instance != null && Instance.activeCutscene != null) || StoryVideoPlayer.IsPlaying;
        public static event Action<string> CutsceneStarted;
        public static event Action<string> CutsceneCompleted;

        public CutsceneDef ActiveCutscene => activeCutscene;
        public int CurrentShotIndex => shotCursor;

        CutsceneDef activeCutscene;
        int shotCursor = -1;
        float shotElapsed;
        float cutsceneElapsed;
        float letterboxBlend;
        int openedFrame = -10;
        float nextAutoTriggerCheckAt;
        bool savedOriginalCamState;
        float savedOriginalFov = 60f;
        Camera controlledCamera;
        TravelController cachedPlayer;
        AudioSource voiceOverlaySource;
        static bool sApplicationQuitting;
        static bool sQuitHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            CutsceneStarted = null;
            CutsceneCompleted = null;
            sApplicationQuitting = false;
            if (!sQuitHooked)
            {
                sQuitHooked = true;
                Application.quitting += HandleApplicationQuitting;
            }
        }

        static void HandleApplicationQuitting()
        {
            sApplicationQuitting = true;
        }

        public static NineHeavenCutscenePlayer EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenCutscenePlayer>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<NineHeavenCutscenePlayer>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            NineHeavenCutsceneCatalog.EnsureLoaded();

            var voiceGo = new GameObject("CutscenePlayer_Voice2D");
            voiceGo.transform.SetParent(transform, false);
            voiceOverlaySource = voiceGo.AddComponent<AudioSource>();
            voiceOverlaySource.playOnAwake = false;
            voiceOverlaySource.loop = false;
            voiceOverlaySource.spatialBlend = 0f;
            voiceOverlaySource.ignoreListenerPause = true;
            voiceOverlaySource.volume = 0.96f;

            InkGoldUI.RegisterModal(ModalId, () => activeCutscene != null, () => false, HandleEscSkip, escPriority: 95);
        }

        void OnEnable()
        {
            Instance = this;
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;
        }

        void OnApplicationQuit()
        {
            sApplicationQuitting = true;
        }

        void OnDisable()
        {
            CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            if (activeCutscene != null)
            {
                bool tearingDown = sApplicationQuitting || !Application.isPlaying || !gameObject.scene.isLoaded;
                FinishCutscene(skipped: true, silentTeardown: tearingDown);
            }
        }

        void OnDestroy()
        {
            StopAllCoroutines();
            if (voiceOverlaySource != null && voiceOverlaySource.isPlaying)
                voiceOverlaySource.Stop();
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
            RestoreCameraFov();
        }

        public static bool HasPlayed(string cutsceneId)
        {
            return !string.IsNullOrEmpty(cutsceneId) && UnifiedSaveManager.HasWorldFlag(PlayedFlagPrefix + cutsceneId);
        }

        public static bool PlayById(string cutsceneId, bool forceReplay = false)
        {
            var inst = EnsureExists();
            if (inst == null) return false;
            var cs = NineHeavenCutsceneCatalog.GetById(cutsceneId);
            if (cs == null) return false;
            if (!forceReplay && HasPlayed(cs.id)) return false;
            return inst.BeginCutscene(cs, markAsPlayed: !forceReplay);
        }

        /// <summary>尝试按触发事件播放 L3 全屏电影（若成片已同步到 StreamingAssets），未同步则返回 false 供回退 L2。</summary>
        public static bool TryPlayL3ByTrigger(string triggerEvent, Action onDone = null, bool forceReplay = false)
        {
            var def = NineHeavenCutsceneCatalog.GetL3VideoByTrigger(triggerEvent);
            if (def == null) return false;
            if (!forceReplay && HasPlayed(def.id)) return false;

            string fileName = MapL3VideoToStreamingFile(def.id);
            if (string.IsNullOrEmpty(fileName) || !StoryVideoPlayer.HasStreamingVideo(fileName))
                return false;

            if (!forceReplay)
                UnifiedSaveManager.SetWorldFlag(PlayedFlagPrefix + def.id, "1");

            CutsceneStarted?.Invoke(def.id);
            return StoryVideoPlayer.Play(fileName, def.title, () =>
            {
                CutsceneCompleted?.Invoke(def.id);
                UnifiedSaveManager.AutoSave();
                onDone?.Invoke();
            }, forceLetterbox: false, skipDelaySec: Mathf.Max(0.8f, def.skippableAfterSec), subtitleTrack: def.voiceScript);
        }

        static string MapL3VideoToStreamingFile(string l3Id)
        {
            switch (l3Id)
            {
                case "VID_L3_00_WORLD_OVERTURE": return "YiXiYou_ColdOpen_ToMainMenu_1080p.mp4";
                case "VID_L3_01_PROLOGUE_SENLUO": return "YiXiYou_Prologue01_DirectorCut_1080p.mp4";
                case "VID_L3_02_CLOUD_RETURN_SOUTHGATE": return "YiXiYou_Ending02_CloudSouthGate_1080p.mp4";
                default: return null;
            }
        }

        bool BeginCutscene(CutsceneDef cs, bool markAsPlayed)
        {
            if (cs == null || cs.shots == null || cs.shots.Length == 0) return false;
            if (activeCutscene != null)
                FinishCutscene(skipped: true);

            if (DialogueManager.IsOpen)
                DialogueManager.Instance?.EndDialogue();

            activeCutscene = cs;
            shotCursor = -1;
            shotElapsed = 0f;
            cutsceneElapsed = 0f;
            openedFrame = Time.frameCount;

            if (markAsPlayed)
                UnifiedSaveManager.SetWorldFlag(PlayedFlagPrefix + cs.id, "1");

            controlledCamera = Camera.main;
            if (controlledCamera != null)
            {
                savedOriginalFov = controlledCamera.fieldOfView;
                savedOriginalCamState = true;
            }

            if (!string.IsNullOrEmpty(cs.bgmPath))
            {
                bool loopBgm = !cs.bgmPath.Contains("Victory");
                NineHeavenAudioDirector.EnsureExists().PlayCutsceneBgm(cs.bgmPath, 0.44f, loopBgm);
            }

            CutsceneStarted?.Invoke(cs.id);
            AdvanceShot();
            return true;
        }

        void AdvanceShot()
        {
            if (activeCutscene == null || activeCutscene.shots == null) return;
            shotCursor++;
            if (shotCursor >= activeCutscene.shots.Length)
            {
                FinishCutscene(skipped: false);
                return;
            }

            shotElapsed = 0f;
            var shot = activeCutscene.shots[shotCursor];
            if (shot == null)
            {
                AdvanceShot();
                return;
            }

            if (!string.IsNullOrEmpty(shot.sfxPath))
                NineHeavenAudioDirector.EnsureExists().PlayOneShot(shot.sfxPath, 0.78f, 1.0f);

            PlayShotVoice(activeCutscene.id, shot);
        }

        void PlayShotVoice(string cutsceneId, CutsceneShotDef shot)
        {
            if (voiceOverlaySource == null || shot == null) return;

            AudioClip clip = null;
            if (!string.IsNullOrEmpty(shot.voicePath))
                clip = NineHeavenAudioDirector.LoadVerifiedClip(shot.voicePath);

            if (clip == null)
            {
                string fallbackPath = null;
                if (cutsceneId == "CS_NH_01_EXIT_UNDERWORLD" && shot.shotIndex == 3)
                    fallbackPath = "Voice/Npc/npc_t1_warden/approach_hi_0";
                else if ((cutsceneId == "CS_NH_07_JULINGSHEN_INTRO" || cutsceneId == "CS_NH_04_JULINGSHEN_INTRO") && shot.shotIndex == 2)
                    fallbackPath = "Voice/Dialogue/dlg_t9_julingshen_confront_n1";
                else if ((cutsceneId == "CS_NH_07_JULINGSHEN_INTRO" || cutsceneId == "CS_NH_04_JULINGSHEN_INTRO") && shot.shotIndex == 3)
                    fallbackPath = "Voice/Dialogue/dlg_t9_julingshen_confront_n2";
                else if (cutsceneId == "CS_NH_05_CLOUD_RETURN_SOUTH_GATE" && shot.shotIndex == 1)
                    fallbackPath = "Voice/Monster/MON_JULINGSHEN_BOSS/defeat_0";

                if (!string.IsNullOrEmpty(fallbackPath))
                    clip = NineHeavenAudioDirector.LoadVerifiedClip(fallbackPath);
                if (clip == null && (cutsceneId == "CS_NH_07_JULINGSHEN_INTRO" || cutsceneId == "CS_NH_04_JULINGSHEN_INTRO") && shot.shotIndex == 2)
                    clip = NineHeavenAudioDirector.LoadVerifiedClip("Voice/Monster/MON_JULINGSHEN_BOSS/engage");
            }

            if (clip == null) return;
            voiceOverlaySource.Stop();
            voiceOverlaySource.clip = clip;
            voiceOverlaySource.volume = Zaomeng.Systems.Settings.GameSettingsManager.VoiceVolume * 0.96f;
            voiceOverlaySource.Play();
        }

        void HandleEscSkip()
        {
            if (activeCutscene == null) return;
            if (activeCutscene.skippable)
                FinishCutscene(skipped: true);
        }

        public void FinishCutscene(bool skipped, bool silentTeardown = false)
        {
            if (activeCutscene == null) return;
            string finishedId = activeCutscene.id;
            activeCutscene = null;
            shotCursor = -1;
            shotElapsed = 0f;

            if (voiceOverlaySource != null && voiceOverlaySource.isPlaying)
                voiceOverlaySource.Stop();

            NineHeavenAudioDirector.Instance?.StopCutsceneBgm();
            RestoreCameraFov();

            if (silentTeardown || sApplicationQuitting || !Application.isPlaying)
                return;

            CutsceneCompleted?.Invoke(finishedId);
            UnifiedSaveManager.AutoSave();
            if (skipped)
                Toast.Show("已跳过过场演出", 1.2f);
        }

        void RestoreCameraFov()
        {
            if (savedOriginalCamState && controlledCamera != null)
                controlledCamera.fieldOfView = savedOriginalFov;
            savedOriginalCamState = false;
            controlledCamera = null;
        }

        void HandleEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            string upper = monsterId.ToUpperInvariant();
            if (upper == "MON_JULINGSHEN_BOSS" || upper.Contains("JULINGSHEN"))
            {
                UnifiedSaveManager.SetWorldFlag("FLAG_SOUTH_GATE_REVEALED", "1");
                // 优先播放 L3 终幕电影《断斧唤云 · 遥望南天门》；若未就绪则尝试 B06 南天门实拍大片，再回退 L2 尾声过场
                if (!TryPlayL3ByTrigger("ON_BOSS_JULINGSHEN_DEFEATED", () =>
                {
                    if (!HasPlayed("CS_NH_08_SOUTH_GATE_EPILOGUE"))
                        PlayById("CS_NH_08_SOUTH_GATE_EPILOGUE", forceReplay: false);
                }))
                {
                    if (!BossCinematicDirector.HasPlayedBossIntro("B06")
                        && BossCinematicDirector.TryPlayBossIntro("B06", null, () =>
                        {
                            if (!HasPlayed("CS_NH_08_SOUTH_GATE_EPILOGUE"))
                                PlayById("CS_NH_08_SOUTH_GATE_EPILOGUE", forceReplay: false);
                        }))
                    {
                        return;
                    }
                    if (!HasPlayed("CS_NH_08_SOUTH_GATE_EPILOGUE") && NineHeavenCutsceneCatalog.GetById("CS_NH_08_SOUTH_GATE_EPILOGUE") != null)
                        PlayById("CS_NH_08_SOUTH_GATE_EPILOGUE", forceReplay: false);
                    else if (!HasPlayed("CS_NH_05_CLOUD_RETURN_SOUTH_GATE"))
                        PlayById("CS_NH_05_CLOUD_RETURN_SOUTH_GATE", forceReplay: false);
                }
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            float targetBlend = activeCutscene != null ? 1f : 0f;
            letterboxBlend = Mathf.MoveTowards(letterboxBlend, targetBlend, dt * (activeCutscene != null ? 2.4f : 3.2f));

            if (activeCutscene != null)
            {
                InkGoldUI.SyncCursorState();
                cutsceneElapsed += dt;
                shotElapsed += dt;

                var shot = (shotCursor >= 0 && activeCutscene.shots != null && shotCursor < activeCutscene.shots.Length)
                    ? activeCutscene.shots[shotCursor]
                    : null;

                if (Time.frameCount > openedFrame)
                {
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.JoystickButton0))
                    {
                        AdvanceShot();
                        return;
                    }
                    if (activeCutscene.skippable && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)))
                    {
                        FinishCutscene(skipped: true);
                        return;
                    }
                }

                float dur = shot != null && shot.durationSec > 0.5f ? shot.durationSec : 3.8f;
                if (shotElapsed >= dur)
                    AdvanceShot();
                return;
            }

            if (Time.unscaledTime >= nextAutoTriggerCheckAt)
            {
                nextAutoTriggerCheckAt = Time.unscaledTime + 0.35f;
                PollAutomaticTriggers();
            }
        }

        void PollAutomaticTriggers()
        {
            if (MainMenu.IsOpen || GameFlow.IsPausedModal || InkGoldUI.ShouldPauseWorld || DialogueManager.IsOpen || StoryVideoPlayer.IsPlaying)
                return;

            // 演武试炼期间绝不打断单挑节奏
            if (ShrineSparTrialController.Instance != null && ShrineSparTrialController.Instance.IsTrialActive)
                return;

            var all = NineHeavenCutsceneCatalog.All;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var cs = all[i];
                    if (cs == null || HasPlayed(cs.id)) continue;
                    if (!string.IsNullOrEmpty(cs.triggerFlag) && UnifiedSaveManager.HasWorldFlag(cs.triggerFlag))
                    {
                        PlayById(cs.id, forceReplay: false);
                        return;
                    }
                }
            }

            if (cachedPlayer == null && GameManager.Instance != null && GameManager.Instance.PlayerTransform != null)
                cachedPlayer = GameManager.Instance.PlayerTransform.GetComponent<TravelController>();

            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            if (tier != null)
            {
                if (tier.zoneId == "NH_Z7_JadeCourt")
                {
                    string id7 = NineHeavenCutsceneCatalog.GetById("CS_NH_05_PIERCE_THUNDER_TO_JADE") != null
                        ? "CS_NH_05_PIERCE_THUNDER_TO_JADE"
                        : "CS_NH_03_PIERCE_THUNDER_TO_JADE";
                    if (!HasPlayed(id7))
                    {
                        PlayById(id7, forceReplay: false);
                        return;
                    }
                }

                if (tier.zoneId == "NH_Z9_ChangheGate")
                {
                    // 1. 首次踏入第九重阊阖门：自动播映 B05《黑金大圣 · 孤影指双阙》1080p 过场
                    if (!BossCinematicDirector.HasPlayedBossIntro("B05"))
                    {
                        if (BossCinematicDirector.TryPlayBossIntro("B05"))
                            return;
                    }

                    // 2. 踏入双阙广场或逼近巨灵神 34m 内：优先播映 B01 巨灵神 1080p 实拍过场，缺失则回退 L2 实机镜头
                    if (cachedPlayer != null)
                    {
                        bool nearArena = WorldAnchorRegistry.TryGetPosition("T9_A03_TwinQueArena", out Vector3 arenaPos)
                                         && (cachedPlayer.transform.position - arenaPos).sqrMagnitude <= 36f * 36f;
                        bool nearJulingshen = false;
                        var enemies = MythEnemyBase.ActiveEnemies;
                        for (int i = 0; i < enemies.Count; i++)
                        {
                            var e = enemies[i];
                            if (e == null || e.IsDead || string.IsNullOrEmpty(e.monsterId)) continue;
                            if (e.monsterId.IndexOf("JULINGSHEN", StringComparison.OrdinalIgnoreCase) >= 0
                                && (cachedPlayer.transform.position - e.transform.position).sqrMagnitude <= 34f * 34f)
                            {
                                nearJulingshen = true;
                                break;
                            }
                        }

                        if (nearArena || nearJulingshen)
                        {
                            if (!BossCinematicDirector.HasPlayedBossIntro("B01")
                                && BossCinematicDirector.TryPlayBossIntro("B01", "MON_JULINGSHEN_BOSS"))
                            {
                                return;
                            }

                            string bossIntroId = NineHeavenCutsceneCatalog.GetById("CS_NH_07_JULINGSHEN_INTRO") != null
                                ? "CS_NH_07_JULINGSHEN_INTRO"
                                : "CS_NH_04_JULINGSHEN_INTRO";
                            if (!HasPlayed(bossIntroId) && !BossCinematicDirector.HasPlayedBossIntro("B01"))
                            {
                                PlayById(bossIntroId, forceReplay: false);
                                return;
                            }
                        }

                        // 3. 巨灵神战后行至南天门观景台：播映 B06《南天门 · 三十三天仙阵压顶》1080p 实拍过场
                        if (UnifiedSaveManager.HasWorldFlag("FLAG_SOUTH_GATE_REVEALED")
                            && !BossCinematicDirector.HasPlayedBossIntro("B06"))
                        {
                            bool nearVista = !WorldAnchorRegistry.TryGetPosition("T9_A04_SouthGateVista", out Vector3 vistaPos)
                                             || (cachedPlayer.transform.position - vistaPos).sqrMagnitude <= 30f * 30f;
                            if (nearVista && BossCinematicDirector.TryPlayBossIntro("B06"))
                                return;
                        }
                    }
                }
            }

            // 4. 0-GC 遭遇战邻近兜底：逼近毕方影(B02) / 独足夔影(B03) / 苍角土蝼首(B04) 22m 内自动触发 1080p 实拍过场
            if (cachedPlayer != null)
            {
                Vector3 pPos = cachedPlayer.transform.position;
                var active = MythEnemyBase.ActiveEnemies;
                for (int i = 0; i < active.Count; i++)
                {
                    var e = active[i];
                    if (e == null || e.IsDead || string.IsNullOrEmpty(e.monsterId)) continue;
                    var intro = BossCinematicDirector.GetBossIntroByMonsterId(e.monsterId);
                    if (intro == null || BossCinematicDirector.HasPlayedBossIntro(intro.code)) continue;
                    float trigRadius = intro.code == "B01" ? 34f : 22f;
                    if ((pPos - e.transform.position).sqrMagnitude <= trigRadius * trigRadius)
                    {
                        if (BossCinematicDirector.TryPlayBossIntro(intro.code, e.monsterId))
                            return;
                    }
                }
            }
        }

        void LateUpdate()
        {
            if (activeCutscene == null || activeCutscene.shots == null) return;
            if (shotCursor < 0 || shotCursor >= activeCutscene.shots.Length) return;

            if (controlledCamera == null) controlledCamera = Camera.main;
            var cam = controlledCamera;
            if (cam == null) return;

            var shot = activeCutscene.shots[shotCursor];
            if (shot == null) return;

            float dur = Mathf.Max(0.5f, shot.durationSec);
            float t = Mathf.Clamp01(shotElapsed / dur);
            float ease = t * t * (3f - 2f * t);

            Vector3 focus = ResolveShotFocus(shot.anchorId);
            Vector3 fwd = ResolveReferenceForward();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;

            Vector3 camPos;
            Vector3 lookTarget = focus + Vector3.up * 1.6f;

            switch (shot.cameraMove)
            {
                case "SlowPushOverShoulderToMirror":
                    camPos = focus - fwd * Mathf.Lerp(4.2f, 2.5f, ease) + right * 0.9f + Vector3.up * 1.75f;
                    lookTarget = focus + fwd * 2.2f + Vector3.up * 1.85f;
                    break;
                case "CloseUpMirrorStarfieldStone":
                    camPos = focus - fwd * Mathf.Lerp(2.4f, 1.65f, ease) + Vector3.up * 1.85f;
                    lookTarget = focus + fwd * 1.5f + Vector3.up * 1.95f;
                    break;
                case "HeroCloseUpSmirkReturn":
                    camPos = focus + fwd * Mathf.Lerp(2.6f, 2.0f, ease) + right * 0.75f + Vector3.up * 1.72f;
                    lookTarget = focus + Vector3.up * 1.62f;
                    break;
                case "SlowDollyOutFromDarkCave":
                    camPos = focus - fwd * Mathf.Lerp(2.4f, 6.2f, ease) + Vector3.up * Mathf.Lerp(1.6f, 2.3f, ease);
                    lookTarget = focus + fwd * 4.0f + Vector3.up * 1.9f;
                    break;
                case "TiltUpCloudSeaNineTiers":
                case "GrandTiltUpCloudSeaNineTiers":
                    camPos = focus - fwd * 6.5f + right * Mathf.Lerp(-1.8f, 1.8f, ease) + Vector3.up * 2.2f;
                    lookTarget = focus + fwd * 12f + Vector3.up * Mathf.Lerp(2.0f, 11.5f, ease);
                    break;
                case "FocusOnXuanhengWarden":
                case "FocusOnXuanhengTurnAround":
                    camPos = focus + fwd * Mathf.Lerp(4.4f, 3.0f, ease) + right * 1.2f + Vector3.up * 1.9f;
                    lookTarget = focus + Vector3.up * 1.65f;
                    break;
                case "OrbitLowAngleSteleGlow":
                {
                    float ang = Mathf.Lerp(-0.75f, 0.75f, ease);
                    camPos = focus + new Vector3(Mathf.Sin(ang) * 4.8f, 1.35f + ease * 1.1f, -Mathf.Cos(ang) * 4.8f);
                    lookTarget = focus + Vector3.up * 2.1f;
                    break;
                }
                case "PanAcrossMistToTier2":
                    camPos = focus - fwd * 5.0f + right * Mathf.Lerp(-3.8f, 3.8f, ease) + Vector3.up * 3.8f;
                    lookTarget = focus + fwd * 16f + Vector3.up * 4.2f;
                    break;
                case "CraneUpThroughSunlitCanopy":
                    camPos = focus - fwd * 5.6f + right * Mathf.Lerp(-1.5f, 1.5f, ease) + Vector3.up * Mathf.Lerp(1.6f, 6.8f, ease);
                    lookTarget = focus + fwd * 4.0f + Vector3.up * Mathf.Lerp(2.0f, 5.4f, ease);
                    break;
                case "BriefGlanceSecretHollowForeshadow":
                    camPos = focus - fwd * Mathf.Lerp(4.5f, 2.8f, ease) + right * 1.1f + Vector3.up * 1.9f;
                    lookTarget = focus + Vector3.up * 1.7f;
                    break;
                case "CloseUpLanternWarmthInSnow":
                    camPos = focus - fwd * Mathf.Lerp(3.2f, 2.2f, ease) + right * 0.85f + Vector3.up * 1.5f;
                    lookTarget = focus + Vector3.up * 1.35f;
                    break;
                case "TwoShotSnowfallQuiet":
                    camPos = focus - fwd * 4.6f + right * Mathf.Lerp(-1.1f, 0.8f, ease) + Vector3.up * 1.9f;
                    lookTarget = focus + Vector3.up * 1.55f;
                    break;
                case "BackHeroWalkIntoBlizzard":
                    camPos = focus - fwd * Mathf.Lerp(4.2f, 6.8f, ease) + Vector3.up * Mathf.Lerp(1.6f, 2.5f, ease);
                    lookTarget = focus + fwd * 10f + Vector3.up * 2.2f;
                    break;
                case "AscendThroughStormCloudLayer":
                    camPos = focus - fwd * 7.0f + Vector3.up * Mathf.Lerp(1.8f, 8.6f, ease);
                    lookTarget = focus + fwd * 14f + Vector3.up * Mathf.Lerp(3.0f, 9.5f, ease);
                    break;
                case "TrackPatrolCelestialGuards":
                    camPos = focus + right * Mathf.Lerp(-5.2f, 5.2f, ease) - fwd * 5.2f + Vector3.up * 2.6f;
                    lookTarget = focus + Vector3.up * 1.8f;
                    break;
                case "CloseUpNineSlipsAlign":
                    camPos = focus - fwd * Mathf.Lerp(3.4f, 2.2f, ease) + right * 0.6f + Vector3.up * 1.85f;
                    lookTarget = focus + Vector3.up * 1.45f;
                    break;
                case "SlowPushThroughPetalsToTwinQue":
                    camPos = focus - fwd * Mathf.Lerp(6.5f, 3.6f, ease) + Vector3.up * Mathf.Lerp(2.4f, 3.8f, ease);
                    lookTarget = focus + fwd * 20f + Vector3.up * 6.5f;
                    break;
                case "LowHeroWalkUpGoldenStairs":
                    camPos = focus - fwd * Mathf.Lerp(6.2f, 3.8f, ease) + right * 1.6f + Vector3.up * 1.35f;
                    lookTarget = focus + fwd * 6.0f + Vector3.up * 2.6f;
                    break;
                case "HeroLowAngleAxeSlam":
                    camPos = focus - fwd * 5.4f + right * Mathf.Lerp(-1.4f, 0.8f, ease) + Vector3.up * 1.25f;
                    lookTarget = focus + Vector3.up * Mathf.Lerp(2.4f, 3.9f, ease);
                    break;
                case "OverShoulderWukongReady":
                    camPos = focus - fwd * 4.2f + right * 1.55f + Vector3.up * 1.85f;
                    lookTarget = focus + fwd * 8.5f + Vector3.up * 2.3f;
                    break;
                case "SeamlessBlendToCombatCamera":
                    camPos = focus - fwd * Mathf.Lerp(4.4f, 5.6f, ease) + right * Mathf.Lerp(1.2f, 0f, ease) + Vector3.up * Mathf.Lerp(1.85f, 2.55f, ease);
                    lookTarget = focus + fwd * 6.0f + Vector3.up * 1.8f;
                    break;
                case "SlowOrbitDefeatedBoss":
                {
                    float ang = Mathf.Lerp(-0.6f, 0.9f, ease);
                    camPos = focus + new Vector3(Mathf.Sin(ang) * 6.0f, 2.4f + ease * 1.2f, -Mathf.Cos(ang) * 6.0f);
                    lookTarget = focus + Vector3.up * 1.7f;
                    break;
                }
                case "GrandCraneRevealSouthHeavenGate":
                    camPos = focus - fwd * Mathf.Lerp(5.5f, 11.5f, ease) + Vector3.up * Mathf.Lerp(2.5f, 10.2f, ease);
                    lookTarget = focus + fwd * 24f + Vector3.up * Mathf.Lerp(3.5f, 11.0f, ease);
                    break;
                case "WukongBackSilhouetteWide":
                    camPos = focus - fwd * Mathf.Lerp(6.0f, 9.2f, ease) + Vector3.up * Mathf.Lerp(2.2f, 3.4f, ease);
                    lookTarget = focus + fwd * 18f + Vector3.up * 4.5f;
                    break;
                default:
                    camPos = focus - fwd * Mathf.Lerp(5.8f, 4.4f, ease) + right * Mathf.Lerp(-1.6f, 1.6f, ease) + Vector3.up * 2.4f;
                    lookTarget = focus + Vector3.up * 1.8f;
                    break;
            }

            float breatheX = Mathf.Sin(cutsceneElapsed * 0.92f) * 0.038f + Mathf.Cos(cutsceneElapsed * 1.65f) * 0.014f;
            float breatheY = Mathf.Cos(cutsceneElapsed * 0.74f) * 0.028f + Mathf.Sin(cutsceneElapsed * 1.38f) * 0.010f;
            Vector3 finalPos = camPos + right * breatheX + Vector3.up * breatheY;

            cam.transform.position = finalPos;
            Vector3 lookDir = lookTarget - finalPos;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                float microRoll = Mathf.Sin(cutsceneElapsed * 0.63f) * 0.32f;
                cam.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, microRoll);
            }

            float targetFov = shot.fov >= 24f && shot.fov <= 78f ? shot.fov : savedOriginalFov;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
        }

        Vector3 ResolveShotFocus(string anchorId)
        {
            if (!string.IsNullOrEmpty(anchorId) && WorldAnchorRegistry.TryGetPosition(anchorId, out Vector3 anchorPos))
                return anchorPos;

            if (cachedPlayer == null && GameManager.Instance != null && GameManager.Instance.PlayerTransform != null)
                cachedPlayer = GameManager.Instance.PlayerTransform.GetComponent<TravelController>();
            if (cachedPlayer != null) return cachedPlayer.transform.position;

            var cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 6f : Vector3.zero;
        }

        Vector3 ResolveReferenceForward()
        {
            if (cachedPlayer == null && GameManager.Instance != null && GameManager.Instance.PlayerTransform != null)
                cachedPlayer = GameManager.Instance.PlayerTransform.GetComponent<TravelController>();
            if (cachedPlayer != null)
            {
                Vector3 f = cachedPlayer.transform.forward;
                f.y = 0f;
                if (f.sqrMagnitude > 0.01f) return f.normalized;
            }
            return Vector3.forward;
        }

        void OnGUI()
        {
            if (letterboxBlend <= 0.005f || StoryVideoPlayer.IsPlaying) return;

            GUI.depth = -60;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float sw = Screen.width;
            float sh = Screen.height;

            float barH = Mathf.Clamp(sh * 0.135f, 88f * s, 146f * s) * letterboxBlend;
            Color barCol = new Color(0.014f, 0.018f, 0.024f, 0.96f * letterboxBlend);
            InkGoldUI.Fill(new Rect(0f, 0f, sw, barH), barCol);
            InkGoldUI.Fill(new Rect(0f, sh - barH, sw, barH), barCol);

            Color goldLine = new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.42f * letterboxBlend);
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.06f, barH - 1f, sw * 0.88f, 1f), goldLine);
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.06f, sh - barH, sw * 0.88f, 1f), goldLine);

            if (activeCutscene == null || activeCutscene.shots == null || shotCursor < 0 || shotCursor >= activeCutscene.shots.Length)
                return;

            var shot = activeCutscene.shots[shotCursor];
            float dur = Mathf.Max(0.5f, shot.durationSec);
            float subAlpha = Mathf.Clamp01(shotElapsed / 0.45f) * Mathf.Clamp01((dur - shotElapsed) / 0.42f) * letterboxBlend;

            float titleAlpha = Mathf.Clamp01(cutsceneElapsed / 0.55f) * letterboxBlend;
            if (titleAlpha > 0.02f)
            {
                float sealSz = 26f * s;
                float tx = sw * 0.07f;
                float ty = (barH - sealSz) * 0.5f;
                InkGoldUI.DrawCinnabarSeal(new Rect(tx, ty, sealSz, sealSz), "幕", 0.92f * titleAlpha);
                InkGoldUI.DrawText(new Rect(tx + sealSz + 12f * s, ty - 4f * s, 460f * s, 34f * s),
                    activeCutscene.title, InkGoldUI.BrushFont, F(27f),
                    new Color(InkGoldUI.GoldBright.r, InkGoldUI.GoldBright.g, InkGoldUI.GoldBright.b, titleAlpha),
                    TextAnchor.MiddleLeft, FontStyle.Normal, true);
            }

            string hint = activeCutscene.skippable
                ? $"镜 {shotCursor + 1}/{activeCutscene.shots.Length}   ·   [Space] 下一镜   [ESC] 跳过"
                : $"镜 {shotCursor + 1}/{activeCutscene.shots.Length}   ·   [Space] 下一镜";
            InkGoldUI.DrawText(new Rect(sw - 420f * s, 0f, 360f * s, barH),
                hint, InkGoldUI.SansFont, F(13f),
                new Color(InkGoldUI.PrepMuted.r, InkGoldUI.PrepMuted.g, InkGoldUI.PrepMuted.b, 0.86f * letterboxBlend),
                TextAnchor.MiddleRight);

            if (!string.IsNullOrEmpty(shot.subtitle) && subAlpha > 0.02f)
            {
                float subW = Mathf.Min(sw * 0.78f, 1080f * s);
                string displayLine = (!string.IsNullOrEmpty(shot.speaker) && shot.speaker != "旁白")
                    ? $"{shot.speaker}：{shot.subtitle}"
                    : shot.subtitle;
                Rect subRect = new Rect((sw - subW) * 0.5f, sh - barH + 10f * s, subW, barH - 22f * s);
                InkGoldUI.DrawWrappedText(subRect, displayLine, InkGoldUI.ScrollFont, F(21f),
                    new Color(InkGoldUI.Ivory.r, InkGoldUI.Ivory.g, InkGoldUI.Ivory.b, subAlpha),
                    TextAnchor.MiddleCenter);
            }

            float progress = Mathf.Clamp01((shotCursor + Mathf.Clamp01(shotElapsed / dur)) / Mathf.Max(1, activeCutscene.shots.Length));
            InkGoldUI.Fill(new Rect(0f, sh - 2f, sw * progress, 2f),
                new Color(InkGoldUI.GoldBright.r, InkGoldUI.GoldBright.g, InkGoldUI.GoldBright.b, 0.65f * letterboxBlend));
        }
    }
}
