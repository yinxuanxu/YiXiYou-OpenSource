using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Settings;

namespace Zaomeng.Systems.Cutscene
{
    [Serializable]
    public sealed class StoryVideoSubtitleLine
    {
        public float startSec;
        public float endSec;
        public string speaker;
        public string text;
    }

    /// <summary>
    /// 《忆西游》统一全屏 1080p 电影播放器（硬件流式直读 StreamingAssets/Cinematics/ 及其 BossIntros/ 子目录）：
    /// - 托管游戏内全部全屏电影（影集回看、L3 过场大片、六大 1080p 宋刻鎏金 Boss 实拍登场过场、隐藏卷记忆影片）；
    /// - 0.35s 丝滑黑渐隐入场 + 零黑闪帧切换 + 播映期间严格暂停世界战斗 AI（防止看片挨打）+ 播完丝滑黑幕渐散切回实战；
    /// - 支持右下角极简暗金提示「长按 [Space] / [Esc] / (B) 跳过」、BGM 自动淡出恢复与音轨零爆音淡入。
    /// </summary>
    public sealed class StoryVideoPlayer : MonoBehaviour
    {
        const string ModalId = "StoryVideoPlayer";
        const float HoldSkipSeconds = 0.72f;
        const float FadeInDuration = 0.35f;
        const float VideoRevealDuration = 0.18f;
        const float PostExitVeilDuration = 0.28f;

        public static StoryVideoPlayer Instance { get; private set; }
        public static bool IsPlaying => Instance != null && Instance.playing;

        VideoPlayer vp;
        AudioSource audioOut;
        RenderTexture rt;

        bool playing;
        bool prepared;
        bool playbackStarted;
        bool finishing;
        bool ownsWorldPause;
        string currentTitle;
        string currentFileName;
        float elapsed;
        float skippableAfterSec = 1.2f;
        float holdSkipTimer;
        float fadeAlpha;
        float videoAlpha;
        float postExitVeilAlpha;
        float volumeRamp;
        bool letterbox220;
        StoryVideoSubtitleLine[] subtitles;
        Action onCompleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static StoryVideoPlayer EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<StoryVideoPlayer>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<StoryVideoPlayer>();
            return Instance;
        }

        public static string GetCinematicsDir() =>
            Path.Combine(Application.streamingAssetsPath, "Cinematics");

        public static string ResolveVideoPath(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string norm = fileName.Replace('\\', '/').Trim().TrimStart('/');
            if (norm.StartsWith("Cinematics/", StringComparison.OrdinalIgnoreCase))
                norm = norm.Substring("Cinematics/".Length);

            string cinematicsDir = GetCinematicsDir();

            // 1. 支持相对子目录路径（如 BossIntros/YiXiYou_BossIntro_B01_Julingshen_1080p.mp4）
            string relPath = Path.Combine(cinematicsDir, norm.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(relPath)) return relPath;

            // 2. 兼容平铺文件名（StreamingAssets/Cinematics/<file>）
            string clean = Path.GetFileName(norm);
            string flatPath = Path.Combine(cinematicsDir, clean);
            if (File.Exists(flatPath)) return flatPath;

            // 3. 兼容裸文件名查询 BossIntros 子目录
            string bossPath = Path.Combine(cinematicsDir, "BossIntros", clean);
            if (File.Exists(bossPath)) return bossPath;

            // 4. 绝对路径兜底
            if (File.Exists(fileName)) return fileName;
            return null;
        }

        public static bool HasStreamingVideo(string fileName) =>
            !string.IsNullOrEmpty(ResolveVideoPath(fileName));

        public static bool Play(string fileName, string title, Action onDone = null,
            bool forceLetterbox = false, float skipDelaySec = 1.2f, StoryVideoSubtitleLine[] subtitleTrack = null)
        {
            var inst = EnsureExists();
            if (inst == null) return false;
            return inst.StartPlayback(fileName, title, onDone, forceLetterbox, skipDelaySec, subtitleTrack);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            audioOut = gameObject.AddComponent<AudioSource>();
            audioOut.playOnAwake = false;
            audioOut.loop = false;
            audioOut.spatialBlend = 0f;
            audioOut.ignoreListenerPause = true;

            vp = gameObject.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.source = VideoSource.Url;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.SetTargetAudioSource(0, audioOut);
            vp.prepareCompleted += OnVideoPrepared;
            vp.loopPointReached += OnVideoFinished;
            vp.errorReceived += OnVideoError;

            InkGoldUI.RegisterModal(ModalId, () => playing, () => playing, () => StopPlayback(true), escPriority: 105);
        }

        void OnDisable()
        {
            if (playing)
                StopPlayback(skipped: true, invokeCallback: false);
            else if (ownsWorldPause)
            {
                ownsWorldPause = false;
                if (!MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                    Time.timeScale = 1f;
            }
        }

        void OnDestroy()
        {
            if (playing) StopPlayback(skipped: true, invokeCallback: false);
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
            if (vp != null)
            {
                vp.prepareCompleted -= OnVideoPrepared;
                vp.loopPointReached -= OnVideoFinished;
                vp.errorReceived -= OnVideoError;
            }
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
                rt = null;
            }
        }

        bool StartPlayback(string fileName, string title, Action onDone, bool forceLetterbox, float skipDelaySec, StoryVideoSubtitleLine[] subtitleTrack)
        {
            string fullPath = ResolveVideoPath(fileName);
            if (string.IsNullOrEmpty(fullPath))
            {
                Debug.LogWarning($"[StoryVideo] 未在 StreamingAssets/Cinematics 找到成片：{fileName}");
                return false;
            }

            if (playing) StopPlayback(skipped: true, invokeCallback: false);

            if (rt == null)
            {
                rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
                {
                    name = "StoryVideo_RT_1080p",
                    filterMode = FilterMode.Bilinear
                };
                rt.Create();
            }

            // 清空上一支影片残留帧，杜绝切入黑闪或旧帧闪烁
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prevActive;

            currentFileName = Path.GetFileName(fileName);
            currentTitle = title ?? "";
            onCompleted = onDone;
            letterbox220 = forceLetterbox;
            skippableAfterSec = Mathf.Max(0.25f, skipDelaySec);
            subtitles = subtitleTrack;
            elapsed = 0f;
            holdSkipTimer = 0f;
            fadeAlpha = 0f;
            videoAlpha = 0f;
            postExitVeilAlpha = 0f;
            volumeRamp = 0f;
            prepared = false;
            playbackStarted = false;
            finishing = false;
            playing = true;

            // 播片期间严格暂停战斗 AI 与世界时间流逝（防止看片挨打），并立刻静音手柄震动
            if (!MainMenu.IsOpen)
            {
                ownsWorldPause = true;
                Time.timeScale = 0f;
            }
            GamepadHapticsDirector.Instance?.StopAllImmediately();

            audioOut.volume = 0f;
            vp.targetTexture = rt;
            vp.url = new Uri(fullPath).AbsoluteUri;
            vp.Prepare();

            NineHeavenAudioDirector.Instance?.SetVideoMuteDuck(true);
            InkGoldUI.SyncCursorState();
            return true;
        }

        void OnVideoPrepared(VideoPlayer source)
        {
            if (!playing) return;
            prepared = true;
            if (fadeAlpha >= 0.85f && !playbackStarted)
            {
                playbackStarted = true;
                source.Play();
            }
        }

        void OnVideoFinished(VideoPlayer source)
        {
            if (!playing || finishing) return;
            StopPlayback(skipped: false, invokeCallback: true);
        }

        void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"[StoryVideo] 播放异常 ({currentFileName}): {message}");
            if (playing) StopPlayback(skipped: true, invokeCallback: true);
        }

        public void StopPlayback(bool skipped, bool invokeCallback = true)
        {
            if (!playing) return;
            playing = false;
            prepared = false;
            playbackStarted = false;
            finishing = true;
            holdSkipTimer = 0f;
            postExitVeilAlpha = skipped ? 0.55f : 0.92f;

            if (vp != null && vp.isPlaying) vp.Stop();
            if (audioOut != null)
            {
                audioOut.volume = 0f;
                audioOut.Stop();
            }

            NineHeavenAudioDirector.Instance?.SetVideoMuteDuck(false);
            if (ownsWorldPause)
            {
                ownsWorldPause = false;
                if (!MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                    Time.timeScale = 1f;
            }
            InkGoldUI.SyncCursorState();

            var cb = onCompleted;
            onCompleted = null;
            if (invokeCallback) cb?.Invoke();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (!playing)
            {
                if (postExitVeilAlpha > 0.001f)
                    postExitVeilAlpha = Mathf.MoveTowards(postExitVeilAlpha, 0f, dt / PostExitVeilDuration);
                return;
            }

            // 播片期间持续锁死 Time.timeScale = 0 防止任何外部系统解除暂停导致看片被打
            if (ownsWorldPause && Time.timeScale > 0.001f)
                Time.timeScale = 0f;

            elapsed += dt;
            // 0.35s 丝滑黑渐隐入场
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt / FadeInDuration);

            // 黑幕到位且视频缓冲完成即刻零黑闪开播
            if (prepared && !playbackStarted && fadeAlpha >= 0.85f && vp != null)
            {
                playbackStarted = true;
                vp.Play();
            }

            if (playbackStarted)
            {
                videoAlpha = Mathf.MoveTowards(videoAlpha, 1f, dt / VideoRevealDuration);
                // 音频平滑淡入零爆音，严格遵循玩家全局设置音量
                if (audioOut != null)
                {
                    volumeRamp = Mathf.MoveTowards(volumeRamp, 1f, dt / 0.22f);
                    float master = GameSettingsManager.MasterVolume;
                    float bgm = GameSettingsManager.BgmVolume;
                    audioOut.volume = Mathf.Clamp01(master * Mathf.Max(0.45f, bgm)) * volumeRamp;
                }
            }

            // 防止播放器卡死在 Prepare（零卡死守护）
            if (!prepared && elapsed > 4.5f)
            {
                Debug.LogWarning($"[StoryVideo] 缓冲超时，跳过：{currentFileName}");
                StopPlayback(skipped: true, invokeCallback: true);
                return;
            }

            if (elapsed >= skippableAfterSec)
            {
                bool holding = Input.GetKey(KeyCode.Escape)
                            || Input.GetKey(KeyCode.Space)
                            || Input.GetKey(KeyCode.Return)
                            || Input.GetKey(KeyCode.JoystickButton1);
                if (holding)
                {
                    holdSkipTimer += dt;
                    if (holdSkipTimer >= HoldSkipSeconds)
                    {
                        StopPlayback(skipped: true, invokeCallback: true);
                        return;
                    }
                }
                else
                {
                    holdSkipTimer = Mathf.MoveTowards(holdSkipTimer, 0f, dt * 2.4f);
                }
            }
        }

        void OnGUI()
        {
            if (!playing)
            {
                if (postExitVeilAlpha > 0.005f)
                {
                    GUI.depth = -95;
                    InkGoldUI.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, postExitVeilAlpha));
                }
                return;
            }
            GUI.depth = -95;

            float sw = Screen.width;
            float sh = Screen.height;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);

            // 全屏纯黑影院底（0.35s 丝滑黑渐隐）
            InkGoldUI.Fill(new Rect(0f, 0f, sw, sh), new Color(0f, 0f, 0f, fadeAlpha));

            if (prepared && playbackStarted && rt != null && videoAlpha > 0.005f)
            {
                // 等比铺满（16:9 适配 1080p / 2K / 4K / 带鱼屏零拉伸）
                float videoAspect = 16f / 9f;
                float screenAspect = sw / Mathf.Max(1f, sh);
                Rect dst;
                if (screenAspect > videoAspect)
                {
                    float w = sh * videoAspect;
                    dst = new Rect((sw - w) * 0.5f, 0f, w, sh);
                }
                else
                {
                    float h = sw / videoAspect;
                    dst = new Rect(0f, (sh - h) * 0.5f, sw, h);
                }

                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, videoAlpha);
                GUI.DrawTexture(dst, rt, ScaleMode.StretchToFill, false);
                GUI.color = prev;

                if (letterbox220)
                {
                    float targetH = dst.width / 2.25f;
                    float barH = Mathf.Max(0f, (sh - targetH) * 0.5f);
                    if (barH > 4f)
                    {
                        InkGoldUI.Fill(new Rect(0f, 0f, sw, barH), Color.black);
                        InkGoldUI.Fill(new Rect(0f, sh - barH, sw, barH), Color.black);
                    }
                }
            }

            // 外挂字幕轨（若配置了 voiceScript）
            if (subtitles != null && prepared && playbackStarted && vp != null)
            {
                double t = vp.time;
                for (int i = 0; i < subtitles.Length; i++)
                {
                    var line = subtitles[i];
                    if (line == null) continue;
                    if (t >= line.startSec && t <= line.endSec)
                    {
                        float subW = Mathf.Min(sw * 0.78f, 1080f * s);
                        Rect subR = new Rect((sw - subW) * 0.5f, sh - 104f * s, subW, 72f * s);
                        string txt = string.IsNullOrEmpty(line.speaker) ? line.text : $"{line.speaker}：{line.text}";
                        InkGoldUI.DrawWrappedText(subR, txt, InkGoldUI.ScrollFont, F(20f), InkGoldUI.Ivory, TextAnchor.MiddleCenter);
                        break;
                    }
                }
            }

            // 右下角极简暗金跳过提示与长按进度条
            if (elapsed >= skippableAfterSec)
            {
                float bw = 310f * s;
                float bh = 36f * s;
                Rect hintR = new Rect(sw - bw - 34f * s, sh - bh - 26f * s, bw, bh);
                float hintA = Mathf.Clamp01((elapsed - skippableAfterSec) / 0.45f) * 0.86f;
                Color darkGold = new Color(0.86f, 0.74f, 0.44f, hintA);
                InkGoldUI.DrawText(hintR, "长按 [Space] / [Esc] / (B) 跳过", InkGoldUI.SansFont, F(13.5f),
                    darkGold, TextAnchor.MiddleRight);

                if (holdSkipTimer > 0.01f)
                {
                    float pct = Mathf.Clamp01(holdSkipTimer / HoldSkipSeconds);
                    Rect barBg = new Rect(hintR.xMax - 186f * s, hintR.yMax - 4f * s, 186f * s, 3f * s);
                    InkGoldUI.Fill(barBg, new Color(1f, 1f, 1f, 0.18f));
                    InkGoldUI.Fill(new Rect(barBg.x, barBg.y, barBg.width * pct, barBg.height), InkGoldUI.GoldBright);
                }
            }
        }
    }
}
