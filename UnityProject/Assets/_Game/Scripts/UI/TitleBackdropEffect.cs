using UnityEngine;
using UnityEngine.Video;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》首页动态底图与「墨化筋斗云」过场渲染器（IMGUI + Built-in Shader，支持 Time.timeScale = 0）。
    /// 支持两种底图模式：
    /// 1) 若配置了 VideoClip（Inspector 拖入或放到 Resources/UI/Title/title_loop），自动无缝循环播放高清视频；
    /// 2) 否则自动加载静态原画（Resources/UI/Title/title_ink_havoc）并启用实时 Shader（红披风/围巾风吹 + 呼吸 + 雷云/墨火 + 火星粒子）。
    /// </summary>
    public class TitleBackdropEffect : MonoBehaviour
    {
        struct Ember
        {
            public float x, y, vx, vy, size, life, maxLife, phase;
        }

        const int EmberCount = 38;
        readonly Ember[] embers = new Ember[EmberCount];

        Texture2D fallbackTex;
        Texture2D softDotTex;
        Texture2D mistMaskTex;
        Material backdropMat;
        Material inkMat;

        VideoPlayer videoPlayer;
        RenderTexture videoRT;
        VideoClip activeClip;
        bool usingVideo;

        float unscaledClock;
        float lightningFlash;
        float nextLightningAt;
        float thunderAt = -1f;
        AudioClip distantThunder;
        bool initialized;

        public void EnsureInitialized(Texture2D overrideTex = null, VideoClip overrideClip = null)
        {
            if (!initialized)
            {
                initialized = true;
                unscaledClock = 0f;
                nextLightningAt = Random.Range(2.4f, 5.2f);
                CreateSoftDotTexture();
                CreateMistMaskTexture();
                CreateMaterials();
                InitEmbers();
            }

            if (overrideTex != null)
            {
                fallbackTex = overrideTex;
            }
            else if (fallbackTex == null)
            {
                fallbackTex = Resources.Load<Texture2D>("UI/Title/title_ink_havoc");
            }

            VideoClip clip = overrideClip != null ? overrideClip : Resources.Load<VideoClip>("UI/Title/title_loop");
            SetupVideoIfNeeded(clip);
        }

        public void SetBackdropSource(Texture2D tex, VideoClip clip)
        {
            EnsureInitialized(tex, clip);
        }

        public void TriggerLightning()
        {
            lightningFlash = 1f;
        }

        public void Tick(float dt, bool fireMode, bool isTransitioning, AudioSource ambience = null)
        {
            if (!initialized) return;
            unscaledClock += dt;

            // C1 墨云压天模式周期性惊雷
            if (!fireMode && !isTransitioning && unscaledClock >= nextLightningAt)
            {
                lightningFlash = Random.Range(0.70f, 0.85f);
                thunderAt = unscaledClock + Random.Range(1.1f, 1.7f);
                nextLightningAt = unscaledClock + Random.Range(17f, 26f);
            }
            if (fireMode || isTransitioning) thunderAt = -1f;
            if (thunderAt >= 0f && unscaledClock >= thunderAt)
            {
                thunderAt = -1f;
                if (ambience != null)
                {
                    if (distantThunder == null)
                        distantThunder = Resources.Load<AudioClip>("Audio/MainMenu/SFX_MainMenu_DistantThunder");
                    if (distantThunder != null) ambience.PlayOneShot(distantThunder, 0.35f);
                }
            }
            if (lightningFlash > 0f)
                lightningFlash = Mathf.Max(0f, lightningFlash - dt * 3.6f);

            // 更新山风火星/尘埃粒子（归一化屏幕坐标 0..1）
            float speedMul = isTransitioning ? 2.4f : (fireMode ? 1.35f : 1.0f);
            for (int i = 0; i < EmberCount; i++)
            {
                ref var e = ref embers[i];
                e.life += dt;
                e.x += e.vx * dt * speedMul;
                e.y += e.vy * dt * speedMul;
                if (e.life >= e.maxLife || e.x < -0.05f || e.x > 1.05f || e.y < -0.05f || e.y > 1.08f)
                    RespawnEmber(ref e, fireMode);
            }
        }

        /// <summary>绘制全屏等比裁切的首页动态底图（必须在 OnGUI 的 Repaint 事件中调用）。</summary>
        public void DrawBackdrop(float windBoost, bool fireMode, float zoom)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture src = (usingVideo && videoRT != null && videoPlayer != null && videoPlayer.isPlaying)
                ? (Texture)videoRT
                : fallbackTex;
            if (src == null) return;

            Rect screen = ComputeCoverRect(Screen.width, Screen.height, src.width, src.height);

            if (backdropMat != null)
            {
                backdropMat.SetFloat("_UnscaledTime", unscaledClock);
                backdropMat.SetFloat("_WindBoost", windBoost);
                backdropMat.SetFloat("_FireMode", fireMode ? 1f : 0f);
                backdropMat.SetFloat("_Lightning", lightningFlash);
                backdropMat.SetFloat("_Zoom", zoom);
                backdropMat.SetVector("_ZoomCenter", new Vector4(0.525f, 0.835f, 0f, 0f));
                backdropMat.SetFloat("_IsVideo", usingVideo ? 1f : 0f);
                Graphics.DrawTexture(screen, src, backdropMat);
            }
            else
            {
                GUI.DrawTexture(screen, src, ScaleMode.ScaleAndCrop, false);
            }

            // 叠加飘浮的火星/金尘粒子
            DrawEmbers(fireMode);
        }

        /// <summary>在原画右侧菜单/副标题区域铺一层柔和宣纸雾遮罩，用于干净承载可交互的 Unity UI。</summary>
        public void DrawRightInkFogMask(float alpha, bool fireMode)
        {
            if (Event.current.type != EventType.Repaint || mistMaskTex == null || alpha <= 0.01f) return;

            Color old = GUI.color;
            // C1 偏冷宣纸雾，C2 略带暖金雾气
            Color tint = fireMode
                ? new Color(0.90f, 0.88f, 0.84f, 0.96f * alpha)
                : new Color(0.89f, 0.91f, 0.91f, 0.96f * alpha);

            GUI.color = tint;

            // 遮罩原图右侧菜单区域和右下角角色文字区域
            GUI.DrawTexture(new Rect(Screen.width * 0.61f, Screen.height * 0.42f, Screen.width * 0.39f, Screen.height * 0.58f), mistMaskTex);
            GUI.color = old;
        }

        /// <summary>绘制全屏「墨化筋斗云」过场遮罩（progress: 0..1 墨色铺满, 1..2 中心撕开入关）。</summary>
        public void DrawInkTransition(float progress, bool fireMode)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (progress <= 0.001f || progress >= 1.999f) return;

            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (inkMat != null)
            {
                inkMat.SetFloat("_Progress", progress);
                inkMat.SetFloat("_UnscaledTime", unscaledClock);
                inkMat.SetFloat("_FireMode", fireMode ? 1f : 0f);
                Graphics.DrawTexture(full, Texture2D.whiteTexture, inkMat);
            }
            else
            {
                float a = progress <= 1f ? progress : (2f - progress);
                Color old = GUI.color;
                GUI.color = new Color(0.05f, 0.05f, 0.06f, Mathf.Clamp01(a));
                GUI.DrawTexture(full, Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        void DrawEmbers(bool fireMode)
        {
            if (softDotTex == null) return;
            Color old = GUI.color;
            for (int i = 0; i < EmberCount; i++)
            {
                var e = embers[i];
                float k = Mathf.Clamp01(e.life / e.maxLife);
                float a = Mathf.Sin(k * Mathf.PI) * (fireMode ? 0.85f : 0.48f);
                float flicker = 0.78f + 0.22f * Mathf.Sin(unscaledClock * 7.5f + e.phase);
                float sz = e.size * (Screen.height / 1080f) * flicker;

                GUI.color = fireMode
                    ? new Color(1f, Mathf.Lerp(0.45f, 0.82f, (i % 5) / 4f), 0.18f, a)
                    : new Color(0.98f, 0.86f, 0.56f, a);

                GUI.DrawTexture(new Rect(e.x * Screen.width - sz * 0.5f, e.y * Screen.height - sz * 0.5f, sz, sz), softDotTex);
            }
            GUI.color = old;
        }

        void SetupVideoIfNeeded(VideoClip clip)
        {
            if (clip == activeClip) return;
            activeClip = clip;

            if (clip == null)
            {
                usingVideo = false;
                if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
                return;
            }

            if (videoPlayer == null)
            {
                videoPlayer = gameObject.GetComponent<VideoPlayer>();
                if (videoPlayer == null) videoPlayer = gameObject.AddComponent<VideoPlayer>();
                videoPlayer.playOnAwake = false;
                videoPlayer.isLooping = true;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            }

            int vw = Mathf.Max(640, (int)clip.width);
            int vh = Mathf.Max(360, (int)clip.height);
            if (videoRT == null || videoRT.width != vw || videoRT.height != vh)
            {
                if (videoRT != null) videoRT.Release();
                videoRT = new RenderTexture(vw, vh, 0, RenderTextureFormat.ARGB32);
                videoRT.Create();
            }

            videoPlayer.targetTexture = videoRT;
            videoPlayer.clip = clip;
            videoPlayer.Play();
            usingVideo = true;
        }

        void CreateMaterials()
        {
            var shBg = Shader.Find("Zaomeng/TitleLiveBackdrop");
            if (shBg != null) backdropMat = new Material(shBg);

            var shInk = Shader.Find("Zaomeng/InkCloudTransition");
            if (shInk != null) inkMat = new Material(shInk);
        }

        void InitEmbers()
        {
            for (int i = 0; i < EmberCount; i++)
            {
                RespawnEmber(ref embers[i], false);
                embers[i].life = Random.Range(0f, embers[i].maxLife);
            }
        }

        void RespawnEmber(ref Ember e, bool fireMode)
        {
            if (fireMode && Random.value < 0.55f)
            {
                // 从远方天宫位置升起的火星
                e.x = Random.Range(0.42f, 0.62f);
                e.y = Random.Range(0.10f, 0.28f);
                e.vx = Random.Range(0.012f, 0.045f);
                e.vy = Random.Range(-0.045f, -0.015f);
            }
            else
            {
                e.x = Random.Range(0.0f, 0.78f);
                e.y = Random.Range(0.25f, 1.02f);
                e.vx = Random.Range(0.025f, 0.075f);
                e.vy = Random.Range(-0.032f, 0.008f);
            }
            e.size = Random.Range(5f, 13f);
            e.maxLife = Random.Range(1.8f, 3.8f);
            e.life = 0f;
            e.phase = Random.Range(0f, 6.28f);
        }

        static Rect ComputeCoverRect(float screenW, float screenH, float texW, float texH)
        {
            if (texW <= 0f || texH <= 0f) return new Rect(0f, 0f, screenW, screenH);
            float screenRatio = screenW / Mathf.Max(1f, screenH);
            float texRatio = texW / texH;
            if (screenRatio > texRatio)
            {
                float h = screenW / texRatio;
                return new Rect(0f, (screenH - h) * 0.5f, screenW, h);
            }
            else
            {
                float w = screenH * texRatio;
                return new Rect((screenW - w) * 0.5f, 0f, w, screenH);
            }
        }

        void CreateSoftDotTexture()
        {
            const int sz = 32;
            softDotTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    softDotTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softDotTex.Apply(false, true);
        }

        void CreateMistMaskTexture()
        {
            // 四周羽化的柔和雾气遮罩，用于无缝覆盖原画中的静态菜单文字
            const int sz = 64;
            mistMaskTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz;
                float ay = Mathf.SmoothStep(0f, 1f, Mathf.Min(ny, 1f - ny) / 0.16f);
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz;
                    // 左侧柔和渐入，右侧贴边全实
                    float ax = Mathf.SmoothStep(0f, 1f, nx / 0.24f);
                    mistMaskTex.SetPixel(x, y, new Color(1f, 1f, 1f, ax * ay));
                }
            }
            mistMaskTex.Apply(false, true);
        }

        void OnDestroy()
        {
            if (backdropMat != null) Destroy(backdropMat);
            if (inkMat != null) Destroy(inkMat);
            if (softDotTex != null) Destroy(softDotTex);
            if (mistMaskTex != null) Destroy(mistMaskTex);
            if (videoRT != null) { videoRT.Release(); Destroy(videoRT); }
        }
    }
}
