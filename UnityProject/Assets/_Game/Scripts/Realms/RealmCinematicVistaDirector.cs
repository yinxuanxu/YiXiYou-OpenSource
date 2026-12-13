using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V31 Cinematic Vista Camera Framing + Eastern Ink-Brush Calligraphy Zone Title Banner:
    /// - Triggers once per iconic realm/zone when Wukong crosses into a new area across all 3 Acts.
    /// - Gently breathes main camera FOV (+4.2 deg additive ease-in-out) without ever fighting player mouse control.
    /// - Displays a restrained Black-Myth-style ink-wash brushstroke banner with Chinese calligraphy title,
    ///   4-character lore subtitle, and crimson篆印 seal stamp, accompanied by a solemn bronze temple bell resonance.
    /// - 100% self-contained in Scripts/Realms/ and cleans up its Canvas & textures cleanly on OnDestroy (zero scene leak errors).
    /// </summary>
    public class RealmCinematicVistaDirector : MonoBehaviour
    {
        public enum ActId
        {
            Act1Underworld,
            Act2NineHeavensT1T2,
            Act3NineHeavensT3T9
        }

        struct ZoneDef
        {
            public string id;
            public string title;
            public string subtitle;
            public string seal;
            public float minY;
            public float maxY;
            public float minZ;
            public float maxZ;
        }

        public ActId actId = ActId.Act2NineHeavensT1T2;
        [Range(0f, 0.7f)] public float chimeVolume = 0.28f;
        [Range(0f, 8f)] public float vistaFovBoost = 4.2f;

        readonly List<ZoneDef> zones = new List<ZoneDef>();
        readonly HashSet<string> shownZones = new HashSet<string>();

        static AudioClip s_BronzeBellClip;

        Transform playerTr;
        Camera mainCam;
        AudioSource chimeAudio;

        // Runtime Canvas UI elements (100% destroyed on OnDestroy)
        GameObject canvasGO;
        CanvasGroup bannerGroup;
        Text titleText;
        Text subText;
        Text sealText;
        Texture2D inkStrokeTex;
        Sprite inkSprite;
        Font calligraphyFont;

        // Active animation state
        float bannerTimer = -1f;
        const float FadeInSec = 0.75f;
        const float HoldSec = 2.60f;
        const float FadeOutSec = 1.15f;
        float currentFovOffset;
        float pollTimer;
        bool yieldBannerToZoneHud;

        void Start()
        {
            if (!Application.isPlaying) return;

            PopulateZones();
            chimeAudio = gameObject.AddComponent<AudioSource>();
            chimeAudio.playOnAwake = false;
            chimeAudio.loop = false;
            chimeAudio.spatialBlend = 0f;
            chimeAudio.volume = chimeVolume;
            if (!s_BronzeBellClip)
            {
                // V32 Priority: Use Session D's real 48kHz bronze temple bell WAV if present, else existing RealmGate bell, else procedural bell!
                s_BronzeBellClip = RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("bell", "gong", "chime", "temple_bell")
                                ?? Resources.Load<AudioClip>("NineHeavenAudio/SFX_RealmGate_Bell")
                                ?? SynthesizeBronzeBell();
            }

            BuildCalligraphyCanvas();

            // Reveal initial starting zone smoothly after 0.6s settle
            pollTimer = -0.55f;
        }

        bool ShouldYieldBannerToNineHeavenHUD()
        {
            // In Act 2 & Act 3 (Nine Heavens T1-T9), Session B's NineHeavenZoneBannerHUD owns the 9-tier ink-wash banner;
            // yield banner visual & bell to it so two banners NEVER stack on screen (while keeping subtle FOV breathe!).
            if (actId == ActId.Act1Underworld) return false;
            var hud = NineHeavenZoneBannerHUD.Instance ?? FindObjectOfType<NineHeavenZoneBannerHUD>(false);
            return hud != null && hud.isActiveAndEnabled;
        }

        void OnDestroy()
        {
            // Restore camera FOV cleanly if destroyed mid-breathe
            if (mainCam && Mathf.Abs(currentFovOffset) > 0.001f)
            {
                mainCam.fieldOfView -= currentFovOffset;
                currentFovOffset = 0f;
            }
            if (canvasGO) Destroy(canvasGO);
            if (inkSprite) Destroy(inkSprite);
            if (inkStrokeTex) Destroy(inkStrokeTex);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (MainMenu.IsOpen)
            {
                if (bannerGroup && bannerGroup.alpha > 0.001f) bannerGroup.alpha = 0f;
                return;
            }

            if (!playerTr)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) playerTr = pGo.transform;
            }
            if (!mainCam) mainCam = Camera.main;

            pollTimer += Time.deltaTime;
            if (pollTimer >= 0.35f && playerTr && bannerTimer < 0f)
            {
                pollTimer = 0f;
                CheckZoneReveal(playerTr.position);
            }

            if (bannerTimer >= 0f)
            {
                bannerTimer += Time.deltaTime;
                float total = FadeInSec + HoldSec + FadeOutSec;
                float alpha;
                if (bannerTimer < FadeInSec)
                    alpha = Smooth01(bannerTimer / FadeInSec);
                else if (bannerTimer < FadeInSec + HoldSec)
                    alpha = 1f;
                else if (bannerTimer < total)
                    alpha = 1f - Smooth01((bannerTimer - FadeInSec - HoldSec) / FadeOutSec);
                else
                {
                    alpha = 0f;
                    bannerTimer = -1f;
                }

                if (bannerGroup) bannerGroup.alpha = yieldBannerToZoneHud ? 0f : alpha;

                // Additive non-intrusive vista FOV breathe (smoothly opens and settles without overriding player camera controller!)
                if (mainCam)
                {
                    float targetOffset = (bannerTimer >= 0f) ? Mathf.Sin(Mathf.Clamp01(bannerTimer / total) * Mathf.PI) * vistaFovBoost : 0f;
                    float delta = targetOffset - currentFovOffset;
                    if (Mathf.Abs(delta) > 0.0001f)
                    {
                        mainCam.fieldOfView += delta;
                        currentFovOffset = targetOffset;
                    }
                }
            }
        }

        void PopulateZones()
        {
            zones.Clear();
            switch (actId)
            {
                case ActId.Act1Underworld:
                    zones.Add(new ZoneDef { id = "UW_WheelHall", title = "幽冥地府 · 轮回殿", subtitle = "奈何桥畔，生死簿前", seal = "阴", minY = -999f, maxY = -68f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "UW_S1",        title = "森罗暗阶 · 判官祠", subtitle = "鬼火幽明，石阶通冥", seal = "冥", minY = -68f,  maxY = -58f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "UW_S2",        title = "焦热崖栈 · 铜枢狱", subtitle = "熔岩灼骨，铁锁横江", seal = "炎", minY = -58f,  maxY = -40f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "UW_S3",        title = "寒渊孽镜 · 玄冰洞", subtitle = "明镜照业，冰棱森然", seal = "寒", minY = -40f,  maxY = -18f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "UW_S4",        title = "鬼门关隘 · 幽冥尽头", subtitle = "天光初漏，重返阳间", seal = "关", minY = -18f,  maxY = 999f, minZ = -999f, maxZ = 999f });
                    break;

                case ActId.Act2NineHeavensT1T2:
                    zones.Add(new ZoneDef { id = "NH_T1", title = "南天初阶 · 苍松云道", subtitle = "破云登峰，仙山入目", seal = "天", minY = -999f, maxY = 999f, minZ = -999f, maxZ = 56f });
                    zones.Add(new ZoneDef { id = "NH_J1", title = "绝壁悬桥 · 凌风古栈", subtitle = "千仞绝壁，一线飞渡", seal = "险", minY = -999f, maxY = 999f, minZ = 56f,   maxZ = 96f });
                    zones.Add(new ZoneDef { id = "NH_T2", title = "南天巨阙 · 镇关古门", subtitle = "残桥古寺，仙阙巍峨", seal = "阙", minY = -999f, maxY = 999f, minZ = 96f,   maxZ = 999f });
                    break;

                case ActId.Act3NineHeavensT3T9:
                    // V79: Aligned strictly to NineHeavenURPRealmController actual tier altitudes (T3=185, T4=305, T5=415, T6=565, T7=735, T8=840, T9=925)
                    zones.Add(new ZoneDef { id = "NH_T3", title = "建木古林 · 垂荫接天", subtitle = "盘根成桥，古刹藏云", seal = "木", minY = 140f, maxY = 260f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T4", title = "炎火危崖 · 赤穹烽燧", subtitle = "神火不灭，赤岩焚天", seal = "火", minY = 260f, maxY = 380f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T5", title = "寒渊雪峰 · 冰瀑琼台", subtitle = "飞雪千丈，玄冰垂帷", seal = "雪", minY = 380f, maxY = 520f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T6", title = "雷泽古台 · 紫电惊涛", subtitle = "雨镜映雷，劫云压顶", seal = "雷", minY = 520f, maxY = 670f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T7", title = "瑶池玉阙 · 浮岛仙桃", subtitle = "碧瓦白玉，仙树垂云", seal = "瑶", minY = 670f, maxY = 810f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T8", title = "朱廊秋枫 · 天柱星环", subtitle = "丹枫飞阁，华表通穹", seal = "枫", minY = 810f, maxY = 900f, minZ = -999f, maxZ = 999f });
                    zones.Add(new ZoneDef { id = "NH_T9", title = "凌霄宝殿 · 阊阖天门", subtitle = "金阙御道，九重极巅", seal = "霄", minY = 900f, maxY = 9999f, minZ = -999f, maxZ = 999f });
                    break;
            }
        }

        void CheckZoneReveal(Vector3 pos)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                if (pos.y >= z.minY && pos.y < z.maxY && pos.z >= z.minZ && pos.z < z.maxZ)
                {
                    if (shownZones.Add(z.id))
                        ShowZoneBanner(z);
                    break;
                }
            }
        }

        public void ShowZoneBanner(string title, string subtitle, string seal)
        {
            ShowZoneBanner(new ZoneDef { title = title, subtitle = subtitle, seal = seal });
        }

        void ShowZoneBanner(ZoneDef z)
        {
            yieldBannerToZoneHud = ShouldYieldBannerToNineHeavenHUD();
            if (!yieldBannerToZoneHud)
            {
                if (titleText) titleText.text = z.title;
                if (subText) subText.text = z.subtitle;
                if (sealText) sealText.text = z.seal;
                if (chimeAudio && s_BronzeBellClip)
                    chimeAudio.PlayOneShot(s_BronzeBellClip, chimeVolume);
            }
            bannerTimer = 0f;
        }

        void BuildCalligraphyCanvas()
        {
            calligraphyFont = Font.CreateDynamicFontFromOSFont(
                new[] { "STXingkai", "KaiTi", "FangSong", "SimSun", "Microsoft YaHei" }, 46);
            if (!calligraphyFont) calligraphyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            canvasGO = new GameObject("V31_CalligraphyZoneCanvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panelGO = new GameObject("InkBannerPanel");
            panelGO.transform.SetParent(canvasGO.transform, false);
            var prt = panelGO.AddComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.80f);
            prt.anchorMax = new Vector2(0.5f, 0.80f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(760f, 148f);

            bannerGroup = panelGO.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.interactable = false;
            bannerGroup.blocksRaycasts = false;

            // Feathered horizontal ink-wash brush backdrop
            inkStrokeTex = CreateInkBrushTexture(512, 128);
            inkSprite = Sprite.Create(inkStrokeTex, new Rect(0, 0, 512, 128), new Vector2(0.5f, 0.5f));
            var bgImg = panelGO.AddComponent<Image>();
            bgImg.sprite = inkSprite;
            bgImg.color = new Color(0.05f, 0.06f, 0.08f, 0.72f);

            // Delicate antique gold divider line
            var lineGO = new GameObject("GoldHairline");
            lineGO.transform.SetParent(panelGO.transform, false);
            var lrt = lineGO.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.42f);
            lrt.anchorMax = new Vector2(0.5f, 0.42f);
            lrt.sizeDelta = new Vector2(440f, 2f);
            var lImg = lineGO.AddComponent<Image>();
            lImg.color = new Color(0.84f, 0.70f, 0.40f, 0.78f);

            // Main Chinese Calligraphy Title
            var tGO = new GameObject("ZoneTitle");
            tGO.transform.SetParent(panelGO.transform, false);
            var trt = tGO.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.66f);
            trt.anchorMax = new Vector2(0.5f, 0.66f);
            trt.sizeDelta = new Vector2(640f, 64f);
            titleText = tGO.AddComponent<Text>();
            titleText.font = calligraphyFont;
            titleText.fontSize = 44;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = new Color(0.96f, 0.93f, 0.86f, 1f);
            var sh1 = tGO.AddComponent<Shadow>();
            sh1.effectColor = new Color(0f, 0f, 0f, 0.82f);
            sh1.effectDistance = new Vector2(2f, -2f);

            // Poetic Subtitle
            var sGO = new GameObject("ZoneSubtitle");
            sGO.transform.SetParent(panelGO.transform, false);
            var srt = sGO.AddComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0.22f);
            srt.anchorMax = new Vector2(0.5f, 0.22f);
            srt.sizeDelta = new Vector2(560f, 38f);
            subText = sGO.AddComponent<Text>();
            subText.font = calligraphyFont;
            subText.fontSize = 22;
            subText.alignment = TextAnchor.MiddleCenter;
            subText.color = new Color(0.82f, 0.76f, 0.64f, 0.92f);

            // Vermilion Seal Stamp (朱红篆印) to the right of title
            var sealGO = new GameObject("VermilionSeal");
            sealGO.transform.SetParent(panelGO.transform, false);
            var sealRt = sealGO.AddComponent<RectTransform>();
            sealRt.anchorMin = new Vector2(0.88f, 0.66f);
            sealRt.anchorMax = new Vector2(0.88f, 0.66f);
            sealRt.sizeDelta = new Vector2(40f, 40f);
            var sealBg = sealGO.AddComponent<Image>();
            sealBg.color = new Color(0.72f, 0.14f, 0.10f, 0.90f);

            var sealTxtGO = new GameObject("SealChar");
            sealTxtGO.transform.SetParent(sealGO.transform, false);
            var stRt = sealTxtGO.AddComponent<RectTransform>();
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            sealText = sealTxtGO.AddComponent<Text>();
            sealText.font = calligraphyFont;
            sealText.fontSize = 24;
            sealText.alignment = TextAnchor.MiddleCenter;
            sealText.color = new Color(0.98f, 0.92f, 0.84f, 1f);
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static Texture2D CreateInkBrushTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    // Feathered horizontal calligraphy brush stroke with organic frayed ends
                    float n1 = Mathf.PerlinNoise(x * 0.045f, y * 0.12f);
                    float n2 = Mathf.PerlinNoise(x * 0.14f + 7.1f, y * 0.25f);
                    float horizFade = 1f - Mathf.SmoothStep(0.55f, 0.98f, Mathf.Abs(nx) + (n1 - 0.5f) * 0.18f);
                    float vertFade = 1f - Mathf.SmoothStep(0.42f, 0.95f, Mathf.Abs(ny) + (n2 - 0.5f) * 0.25f);
                    float a = Mathf.Clamp01(horizFade * vertFade * (0.78f + 0.22f * n1));
                    cols[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        static AudioClip SynthesizeBronzeBell()
        {
            const int sr = 24000;
            const float dur = 3.2f;
            int n = Mathf.CeilToInt(sr * dur);
            var data = new float[n * 2];
            float twoPi = Mathf.PI * 2f;

            // Authentic ancient Chinese temple bronze bell partial series (fundamental 146.8Hz D3 + solemn inharmonic partials)
            float[] freqs = { 146.83f, 293.66f, 440.0f, 587.33f, 742.0f, 1174.66f };
            float[] amps  = { 0.42f,   0.26f,   0.18f,  0.11f,   0.06f,  0.03f };
            float[] decs  = { 1.15f,   1.65f,   2.25f,  3.10f,   4.20f,  6.00f };

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float attack = 1f - Mathf.Exp(-t * 140f);
                float sumL = 0f, sumR = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float env = Mathf.Exp(-t * decs[k]) * amps[k];
                    float beat = 1f + 0.08f * Mathf.Sin(t * (2.4f + k * 0.7f));
                    sumL += Mathf.Sin(twoPi * freqs[k] * t) * env * beat;
                    sumR += Mathf.Sin(twoPi * (freqs[k] + 0.35f) * t + 0.2f) * env * beat;
                }
                data[i * 2]     = Mathf.Clamp(sumL * attack * 0.65f, -0.9f, 0.9f);
                data[i * 2 + 1] = Mathf.Clamp(sumR * attack * 0.65f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("V31_BronzeZoneBell", n, 2, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
