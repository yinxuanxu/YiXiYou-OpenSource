using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 写实古风 · 千年残卷、阴刻古碑与六联浮雕壁画阅览器。
    /// - 书卷/石碑：直接加载 Resources/UI/Lore/<loreId>.png 带透明通道的做旧成品贴图；
    /// - 壁画（Mural）：上方展示高清壁画特写，下方配毛笔标题、解说题记、古风旁白朗读与 A/D（←/→）连贯翻阅。
    /// </summary>
    public sealed class LoreReaderUI : MonoBehaviour
    {
        static LoreReaderUI instance;
        static AudioSource voiceSource;
        static LoreEntry currentEntry;
        static string rewardNotice;
        static float openAnim;
        static int openedFrame = -10;
        static int closedFrame = -10;
        static readonly Dictionary<string, Texture2D> loreTexCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, AudioClip> voiceCache = new Dictionary<string, AudioClip>();
        static Font brushFont;

        // V3.1 残卷/石碑/六联壁画展卷器 UGUI 缓存（零 OnGUI）
        Canvas readerCanvas;
        CanvasGroup readerGroup;
        GameObject artModeGo, textCardGo, muralMetaGo;
        RawImage artRaw;
        AspectRatioFitter artArf;
        Button prevBtn, nextBtn;
        Text cardSealTxt, cardTitleTxt, cardBodyTxt;
        Text muralTitleTxt, muralSubTxt, muralBodyTxt;
        Text rewardTxt, cueTxt;

        public static bool IsOpen => currentEntry != null;
        public static bool ClosedThisFrame => Time.frameCount <= closedFrame + 1;
        public static event System.Action<string> LoreOpened;

        static Font BrushFont
        {
            get
            {
                if (brushFont != null) return brushFont;
                brushFont = Resources.Load<Font>("UI/Fonts/ZhiMangXing-Regular");
                if (brushFont == null) brushFont = InkGoldUI.ScrollFont;
                return brushFont;
            }
        }

        public static void ResetStatic()
        {
            StopVoice();
            currentEntry = null;
            rewardNotice = null;
            openAnim = 0f;
            openedFrame = -10;
            closedFrame = -10;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoWireWheelHallMurals()
        {
            var hall = GameObject.Find("WheelHallLit");
            if (hall == null) return;
            var group = hall.transform.Find("转轮殿六联浮雕壁画组");
            if (group == null) return;
            for (int i = 0; i < group.childCount; i++)
            {
                var ch = group.GetChild(i);
                if (!ch.name.StartsWith("浮雕壁画_") || ch.name.Length < 7) continue;
                string num = ch.name.Substring(5, 2);
                var lore = ch.GetComponent<LoreInteractable>();
                if (lore == null) lore = ch.gameObject.AddComponent<LoreInteractable>();
                lore.loreId = "mural_" + num;
                lore.interactRadius = 3.85f;
                lore.maxVerticalDelta = 3.2f;
            }
        }

        static void EnsureHost()
        {
            if (instance != null) return;
            var go = new GameObject("LoreReaderUI_Host");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoreReaderUI>();
            voiceSource = go.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.loop = false;
            voiceSource.spatialBlend = 0f;
            voiceSource.ignoreListenerPause = true;
            voiceSource.volume = 0.92f;
            if (!Application.isBatchMode) instance.EnsureReaderUgui();
        }

        void EnsureReaderUgui()
        {
            if (readerCanvas != null) return;
            readerCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_LoreReaderCanvas",
                Ui3ACanvasFactory.SortMainMenu - 16, interactive: true, out readerGroup);
            readerGroup.alpha = 0f;
            readerCanvas.enabled = false;

            // 全屏暗墨背景（点击空白处可合卷）
            var bg = Ui3ACanvasFactory.CreateImage(readerCanvas.transform, "Scrim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.018f, 0.020f, 0.025f, 0.86f), raycast: true);
            var bgBtn = bg.gameObject.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() => { if (Time.frameCount > openedFrame) Close(); });

            // 模式 1：带成品 PNG 书卷/石碑/壁画展幅
            var artBox = Ui3ACanvasFactory.CreateRect(readerCanvas.transform, "ArtModeRoot",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 52f), new Vector2(1380f, 640f));
            artRaw = Ui3ACanvasFactory.CreateRawImage(artBox, "ArtRaw",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, null, Color.white);
            artArf = artRaw.gameObject.AddComponent<AspectRatioFitter>();
            artArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            artArf.aspectRatio = 16f / 9f;
            artModeGo = artBox.gameObject;

            // 左右翻页箭头（壁画模式）
            prevBtn = CreateNavArrow(readerCanvas.transform, "PrevArrow", new Vector2(-746f, 52f), "‹", () =>
            {
                if (currentEntry != null && !string.IsNullOrEmpty(currentEntry.PrevId))
                {
                    var p = LoreLibrary.Get(currentEntry.PrevId);
                    if (p != null) Open(p);
                }
            });
            nextBtn = CreateNavArrow(readerCanvas.transform, "NextArrow", new Vector2(746f, 52f), "›", () =>
            {
                if (currentEntry != null && !string.IsNullOrEmpty(currentEntry.NextId))
                {
                    var n = LoreLibrary.Get(currentEntry.NextId);
                    if (n != null) Open(n);
                }
            });

            // 壁画下方标题与题记区
            var mRoot = Ui3ACanvasFactory.CreateRect(readerCanvas.transform, "MuralMeta",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 88f), new Vector2(1160f, 232f));
            muralTitleTxt = Ui3ACanvasFactory.CreateText(mRoot, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 34, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
            muralSubTxt = Ui3ACanvasFactory.CreateText(mRoot, "Sub",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -46f), new Vector2(0f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);
            muralBodyTxt = Ui3ACanvasFactory.CreateText(mRoot, "Body",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(0f, 146f), "",
                Ui3ACanvasFactory.SansMediumFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.UpperCenter, addShadow: false, wrap: true);
            muralMetaGo = mRoot.gameObject;

            // 模式 2：无图纯文本宋版石碑/残卷卡
            var tCard = Ui3ACanvasFactory.CreateImage(readerCanvas.transform, "TextCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 20f), new Vector2(820f, 560f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(tCard.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(tCard.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);
            Ui3ACanvasFactory.CreateV3TinySeal(tCard.transform, "Seal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -34f), 32f, "卷", out cardSealTxt);
            cardTitleTxt = Ui3ACanvasFactory.CreateText(tCard.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(-160f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 30, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
            Ui3ACanvasFactory.CreateHairline(tCard.transform, "Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -86f), new Vector2(-96f, 1f), Ui3ACanvasFactory.HairlineSoft);
            cardBodyTxt = Ui3ACanvasFactory.CreateText(tCard.transform, "Body",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -108f), new Vector2(-104f, 412f), "",
                Ui3ACanvasFactory.SansMediumFont, 19, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);
            textCardGo = tCard.gameObject;

            // 底部奖赏提示与合卷提示
            rewardTxt = Ui3ACanvasFactory.CreateText(readerCanvas.transform, "Reward",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(0f, 26f), "",
                Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
            cueTxt = Ui3ACanvasFactory.CreateText(readerCanvas.transform, "Cue",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(0f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);
        }

        static Button CreateNavArrow(Transform parent, string name, Vector2 pos, string glyph, UnityEngine.Events.UnityAction onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                pos, new Vector2(56f, 72f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(bg.transform, "G", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, glyph, Ui3ACanvasFactory.SerifBoldFont, 38, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        void RefreshReaderUgui()
        {
            if (readerCanvas == null || currentEntry == null) return;
            bool isMural = currentEntry.Kind == LoreKind.Mural;
            bool isScroll = currentEntry.Kind == LoreKind.Scroll;
            Texture2D art = GetLoreTexture(currentEntry.Id);

            if (isMural)
            {
                artModeGo.SetActive(true);
                textCardGo.SetActive(false);
                muralMetaGo.SetActive(true);
                var artRt = artModeGo.GetComponent<RectTransform>();
                artRt.anchoredPosition = new Vector2(0f, 128f);
                artRt.sizeDelta = new Vector2(1280f, 560f);
                artRaw.texture = art;
                artRaw.enabled = art != null;
                if (art != null) artArf.aspectRatio = (float)art.width / Mathf.Max(1, art.height);

                prevBtn.gameObject.SetActive(!string.IsNullOrEmpty(currentEntry.PrevId));
                nextBtn.gameObject.SetActive(!string.IsNullOrEmpty(currentEntry.NextId));
                muralTitleTxt.text = currentEntry.Title ?? "";
                muralSubTxt.text = currentEntry.Subtitle ?? "";
                muralBodyTxt.text = currentEntry.Body ?? "";
                rewardTxt.text = rewardNotice ?? "";
                cueTxt.text = "A / D 切换六景   ·   R 重听旁白   ·   G / ESC 收览";
            }
            else if (art != null)
            {
                artModeGo.SetActive(true);
                textCardGo.SetActive(false);
                muralMetaGo.SetActive(false);
                prevBtn.gameObject.SetActive(false);
                nextBtn.gameObject.SetActive(false);
                var artRt = artModeGo.GetComponent<RectTransform>();
                artRt.anchoredPosition = new Vector2(0f, 26f);
                artRt.sizeDelta = new Vector2(isScroll ? 1560f : 1320f, 820f);
                artRaw.texture = art;
                artRaw.enabled = true;
                artArf.aspectRatio = (float)art.width / Mathf.Max(1, art.height);
                rewardTxt.text = rewardNotice ?? "";
                cueTxt.text = isScroll ? "G / ESC / 点击空白   合 卷" : "G / ESC / 点击空白   收 览";
            }
            else
            {
                artModeGo.SetActive(false);
                muralMetaGo.SetActive(false);
                textCardGo.SetActive(true);
                prevBtn.gameObject.SetActive(false);
                nextBtn.gameObject.SetActive(false);
                cardSealTxt.text = isScroll ? "卷" : "碑";
                cardTitleTxt.text = currentEntry.Title ?? "";
                cardBodyTxt.text = currentEntry.Body ?? "";
                rewardTxt.text = rewardNotice ?? "";
                cueTxt.text = isScroll ? "G / ESC / 点击空白   合 卷" : "G / ESC / 点击空白   收 览";
            }
        }

        static Texture2D GetLoreTexture(string loreId)
        {
            if (string.IsNullOrEmpty(loreId)) return null;
            if (loreTexCache.TryGetValue(loreId, out var cached) && cached != null) return cached;
            var loaded = Resources.Load<Texture2D>("UI/Lore/" + loreId);
            if (loaded != null) loreTexCache[loreId] = loaded;
            return loaded;
        }

        static void PlayVoice(string audioPath)
        {
            StopVoice();
            if (string.IsNullOrEmpty(audioPath) || voiceSource == null) return;
            if (!voiceCache.TryGetValue(audioPath, out var clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>(audioPath);
                if (clip != null) voiceCache[audioPath] = clip;
            }
            if (clip != null)
            {
                voiceSource.clip = clip;
                voiceSource.Play();
            }
        }

        static void StopVoice()
        {
            if (voiceSource != null && voiceSource.isPlaying)
                voiceSource.Stop();
        }

        public static void Open(LoreEntry entry, string notice = null)
        {
            if (entry == null) return;
            EnsureHost();
            currentEntry = entry;
            rewardNotice = notice;
            openAnim = 0f;
            openedFrame = Time.frameCount;
            if (!string.IsNullOrEmpty(entry.Id))
            {
                UnifiedSaveManager.MarkLoreRead(entry.Id);
                LoreOpened?.Invoke(entry.Id);
            }
            PlayVoice(entry.AudioPath);
            if (instance != null) instance.RefreshReaderUgui();
            InkGoldUI.SyncCursorState();
        }

        public static void OpenById(string loreId, string notice = null)
        {
            var entry = LoreLibrary.Get(loreId);
            if (entry != null) Open(entry, notice);
        }

        public static void Close()
        {
            if (currentEntry == null) return;
            StopVoice();
            currentEntry = null;
            rewardNotice = null;
            closedFrame = Time.frameCount;
            InkGoldUI.NotifyModalClosed(0.20f);
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                voiceSource = null;
            }
            if (currentEntry != null)
            {
                currentEntry = null;
                rewardNotice = null;
            }
        }

        void Update()
        {
            if (currentEntry == null)
            {
                if (readerCanvas != null && readerCanvas.enabled) readerCanvas.enabled = false;
                return;
            }
            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 3.8f);
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && readerCanvas != null)
            {
                if (!readerCanvas.enabled) { readerCanvas.enabled = true; RefreshReaderUgui(); }
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
                readerGroup.alpha = Mathf.Lerp(0.02f, 1f, ease);
            }
            InkGoldUI.SyncCursorState();

            if (Time.frameCount > openedFrame)
            {
                if (Input.GetKeyDown(KeyCode.G))
                {
                    Close();
                    return;
                }

                // 壁画模式支持 A/D 或 ←/→ 连贯翻阅六联长卷，R 重听旁白
                if (currentEntry.Kind == LoreKind.Mural)
                {
                    if ((Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) && !string.IsNullOrEmpty(currentEntry.PrevId))
                    {
                        var prev = LoreLibrary.Get(currentEntry.PrevId);
                        if (prev != null) Open(prev);
                        return;
                    }
                    if ((Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) && !string.IsNullOrEmpty(currentEntry.NextId))
                    {
                        var next = LoreLibrary.Get(currentEntry.NextId);
                        if (next != null) Open(next);
                        return;
                    }
                    if (Input.GetKeyDown(KeyCode.R) && !string.IsNullOrEmpty(currentEntry.AudioPath))
                    {
                        PlayVoice(currentEntry.AudioPath);
                    }
                }
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (currentEntry == null) return;
            GUI.depth = -40;

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
            float alpha = Mathf.Lerp(0.02f, 1f, ease);

            if (currentEntry.Kind == LoreKind.Mural)
            {
                DrawMuralView(ease, alpha);
                return;
            }

            bool isScroll = currentEntry.Kind == LoreKind.Scroll;
            InkGoldUI.DrawModalBackdrop(0.74f * alpha);

            float sw = Screen.width;
            float sh = Screen.height;

            Texture2D art = GetLoreTexture(currentEntry.Id);
            Rect artRect;

            if (art != null)
            {
                float maxW = sw * (isScroll ? 0.84f : 0.72f);
                float maxH = sh * (string.IsNullOrEmpty(rewardNotice) ? 0.80f : 0.75f);
                float aspect = (float)art.width / Mathf.Max(1, art.height);

                float drawW = maxW;
                float drawH = drawW / aspect;
                if (drawH > maxH)
                {
                    drawH = maxH;
                    drawW = drawH * aspect;
                }

                float animW = isScroll ? drawW * Mathf.Lerp(0.86f, 1f, ease) : drawW * Mathf.Lerp(0.96f, 1f, ease);
                float animH = isScroll ? drawH : drawH * Mathf.Lerp(0.96f, 1f, ease);
                float centerY = sh * (string.IsNullOrEmpty(rewardNotice) ? 0.485f : 0.465f);
                artRect = new Rect((sw - animW) * 0.5f, centerY - animH * 0.5f, animW, animH);

                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(artRect, art, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            else
            {
                float fw = Mathf.Min(sw - 80f, 700f);
                float fh = Mathf.Min(sh - 100f, 500f);
                artRect = new Rect((sw - fw) * 0.5f, (sh - fh) * 0.5f, fw, fh);
                InkGoldUI.DrawKunlunCard(artRect, 0.96f * alpha, selected: false, goldAccent: true);
                InkGoldUI.DrawCinnabarSeal(new Rect(artRect.x + 28f, artRect.y + 28f, 28f, 28f), isScroll ? "卷" : "碑", alpha);
                InkGoldUI.DrawText(new Rect(artRect.x + 66f, artRect.y + 22f, artRect.width - 132f, 44f),
                    currentEntry.Title, BrushFont, 34, InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
                InkGoldUI.DrawFadeHairline(new Rect(artRect.x + 48f, artRect.y + 76f, artRect.width - 96f, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.56f * alpha));
                InkGoldUI.DrawWrappedText(new Rect(artRect.x + 52f, artRect.y + 96f, artRect.width - 104f, artRect.height - 132f),
                    currentEntry.Body, InkGoldUI.ScrollFont, 19, InkGoldUI.JadeWhite, TextAnchor.UpperLeft, alpha);
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && !artRect.Contains(Event.current.mousePosition) && Time.frameCount > openedFrame)
            {
                Close();
                Event.current.Use();
                return;
            }

            float cueY = Mathf.Min(sh - 44f, artRect.yMax + 14f);
            if (!string.IsNullOrEmpty(rewardNotice))
            {
                InkGoldUI.DrawText(new Rect(0f, cueY, sw, 26f), rewardNotice,
                    InkGoldUI.ScrollFont, Mathf.Clamp(Mathf.RoundToInt(sh * 0.024f), 15, 19),
                    new Color(0.84f, 0.71f, 0.44f, 0.94f), TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
                cueY += 28f;
            }

            string cueText = isScroll ? "G / ESC   合 卷" : "G / ESC   收 览";
            Color cueColor = isScroll
                ? new Color(0.60f, 0.54f, 0.44f, 0.90f)
                : new Color(0.58f, 0.60f, 0.56f, 0.90f);
            InkGoldUI.DrawText(new Rect(0f, Mathf.Min(sh - 34f, cueY + 2f), sw, 24f),
                cueText, InkGoldUI.ScrollFont, Mathf.Clamp(Mathf.RoundToInt(sh * 0.022f), 14, 18),
                cueColor, TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
        }

        void DrawMuralView(float ease, float alpha)
        {
            InkGoldUI.DrawModalBackdrop(0.84f * alpha);

            float sw = Screen.width;
            float sh = Screen.height;
            bool compact = sh < 680f;

            Texture2D art = GetLoreTexture(currentEntry.Id);
            float maxW = sw * 0.68f;
            float maxH = sh * (compact ? 0.54f : 0.58f);
            float aspect = art != null ? (float)art.width / Mathf.Max(1, art.height) : (16f / 9f);

            float drawW = maxW;
            float drawH = drawW / aspect;
            if (drawH > maxH)
            {
                drawH = maxH;
                drawW = drawH * aspect;
            }

            float animW = drawW * Mathf.Lerp(0.96f, 1f, ease);
            float animH = drawH * Mathf.Lerp(0.96f, 1f, ease);
            float artY = sh * 0.075f;
            Rect artRect = new Rect((sw - animW) * 0.5f, artY, animW, animH);

            // 暗青铜极细石框 + 壁画高清特写
            Rect frameRect = new Rect(artRect.x - 4f, artRect.y - 4f, artRect.width + 8f, artRect.height + 8f);
            InkGoldUI.DrawTinted(frameRect, Texture2D.whiteTexture, new Color(0.03f, 0.03f, 0.04f, 0.92f * alpha));
            if (art != null)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(artRect, art, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            // 极细暗金青铜边线
            Color edge = new Color(0.54f, 0.48f, 0.36f, 0.55f * alpha);
            InkGoldUI.DrawTinted(new Rect(frameRect.x, frameRect.y, frameRect.width, 1.5f), Texture2D.whiteTexture, edge);
            InkGoldUI.DrawTinted(new Rect(frameRect.x, frameRect.yMax - 1.5f, frameRect.width, 1.5f), Texture2D.whiteTexture, edge);
            InkGoldUI.DrawTinted(new Rect(frameRect.x, frameRect.y, 1.5f, frameRect.height), Texture2D.whiteTexture, edge);
            InkGoldUI.DrawTinted(new Rect(frameRect.xMax - 1.5f, frameRect.y, 1.5f, frameRect.height), Texture2D.whiteTexture, edge);

            // 左右翻页微弱点击箭头（兼顾鼠标与 A/D 键盘）
            float arrowW = 48f;
            float arrowH = 64f;
            Rect leftArrow = new Rect(artRect.x - arrowW - 18f, artRect.y + (artRect.height - arrowH) * 0.5f, arrowW, arrowH);
            Rect rightArrow = new Rect(artRect.xMax + 18f, artRect.y + (artRect.height - arrowH) * 0.5f, arrowW, arrowH);
            if (!string.IsNullOrEmpty(currentEntry.PrevId))
            {
                bool hov = leftArrow.Contains(Event.current.mousePosition);
                InkGoldUI.DrawText(leftArrow, "‹", InkGoldUI.ScrollFont, 44,
                    hov ? InkGoldUI.GoldBright : new Color(0.65f, 0.60f, 0.50f, 0.78f),
                    TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
                if (GUI.Button(leftArrow, GUIContent.none, GUIStyle.none))
                {
                    var prev = LoreLibrary.Get(currentEntry.PrevId);
                    if (prev != null) Open(prev);
                    return;
                }
            }
            if (!string.IsNullOrEmpty(currentEntry.NextId))
            {
                bool hov = rightArrow.Contains(Event.current.mousePosition);
                InkGoldUI.DrawText(rightArrow, "›", InkGoldUI.ScrollFont, 44,
                    hov ? InkGoldUI.GoldBright : new Color(0.65f, 0.60f, 0.50f, 0.78f),
                    TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
                if (GUI.Button(rightArrow, GUIContent.none, GUIStyle.none))
                {
                    var next = LoreLibrary.Get(currentEntry.NextId);
                    if (next != null) Open(next);
                    return;
                }
            }

            // 标题与副标题
            float textY = artRect.yMax + (compact ? 14f : 20f);
            InkGoldUI.DrawText(new Rect(0f, textY, sw, compact ? 34f : 42f), currentEntry.Title,
                BrushFont, compact ? 30 : 38, new Color(0.90f, 0.82f, 0.62f, 1f),
                TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);

            textY += compact ? 34f : 42f;
            InkGoldUI.DrawText(new Rect(0f, textY, sw, 22f), currentEntry.Subtitle,
                InkGoldUI.ScrollFont, compact ? 14 : 16, new Color(0.62f, 0.64f, 0.60f, 0.92f),
                TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);

            // 解说正文（与旁白朗读同步）
            textY += compact ? 26f : 32f;
            float bodyW = Mathf.Min(sw * 0.64f, 780f);
            Rect bodyRect = new Rect((sw - bodyW) * 0.5f, textY, bodyW, sh - textY - 46f);
            InkGoldUI.DrawWrappedText(bodyRect, currentEntry.Body, InkGoldUI.ScrollFont,
                compact ? 18 : 21, new Color(0.92f, 0.89f, 0.82f, 0.96f), TextAnchor.UpperCenter, alpha);

            // 底部极克制操作与旁白提示
            bool speaking = voiceSource != null && voiceSource.isPlaying;
            string cue = speaking
                ? "A / D 切换六景   ·   R 重听旁白   ·   G / ESC 收览"
                : "A / D 切换六景   ·   R 朗诵旁白   ·   G / ESC 收览";
            InkGoldUI.DrawText(new Rect(0f, sh - 34f, sw, 24f), cue,
                InkGoldUI.ScrollFont, compact ? 14 : 16, new Color(0.60f, 0.56f, 0.48f, 0.88f),
                TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
        }

        /// <summary>
        /// 靠近石碑 / 生死簿 / 壁画时的克制古风交互提示条。
        /// </summary>
        public static void DrawInteractPrompt(string keyLabel, string actionText)
        {
            if (IsOpen || InkGoldUI.IsAnyModalOpen) return;
            float sw = Screen.width;
            float sh = Screen.height;
            float barW = Mathf.Clamp(180f + actionText.Length * 15f, 240f, 440f);
            float barH = 38f;
            Rect bar = new Rect((sw - barW) * 0.5f, sh * 0.77f, barW, barH);

            InkGoldUI.DrawInkBrushBack(new Rect(bar.x - 24f, bar.y - 4f, bar.width + 48f, bar.height + 8f),
                new Color(0.018f, 0.030f, 0.036f, 0.86f));
            InkGoldUI.DrawFadeHairline(new Rect(bar.x, bar.y, bar.width, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.52f));
            InkGoldUI.DrawFadeHairline(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.42f));

            string full = $"[ {keyLabel} ]   {actionText}";
            InkGoldUI.DrawText(bar, full, InkGoldUI.ScrollFont, 19,
                new Color(0.86f, 0.81f, 0.70f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        }
    }
}
