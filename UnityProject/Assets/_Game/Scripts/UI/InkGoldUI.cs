using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// B2 东方暗金水墨 UI 公共渲染与资源缓存库（IMGUI 零额外场景引用）。
    /// 全部贴图从 Resources/UI/B2/ 按需加载并缓存；字体按 楷体 / 微软雅黑 优雅回退。
    /// </summary>
    public static class InkGoldUI
    {
        public static readonly Color GoldBright = new Color(0.90f, 0.81f, 0.61f, 1f);
        public static readonly Color GoldSoft = new Color(0.78f, 0.68f, 0.47f, 1f);
        public static readonly Color Ivory = new Color(0.91f, 0.89f, 0.84f, 1f);
        public static readonly Color InkMuted = new Color(0.58f, 0.56f, 0.52f, 1f);
        public static readonly Color ManaBlue = new Color(0.46f, 0.72f, 0.86f, 1f);
        public static readonly Color DangerRed = new Color(0.76f, 0.28f, 0.22f, 1f);
        public static readonly Color InkDark = new Color(0.04f, 0.038f, 0.036f, 0.94f);

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static Font kaiFont;
        static Font scrollFont;
        static Font brushFont;
        static Texture2D ribbon;
        static Texture2D fadeLine;
        static Texture2D ringNormal;
        static Texture2D ringUlt;
        static Texture2D gradBarTex;
        public static readonly Color Copper = new Color(0.66f, 0.56f, 0.39f, 0.38f);
        public static readonly Color Cinnabar = new Color(0.74f, 0.34f, 0.25f, 0.94f);
        // 昆仑青墨 + 玉白 + 哑金细线扩展色板（用于交互、对话、任务志、舆图等新系统，与黑暗沉风拉开气质）
        public static readonly Color KunlunCyan = new Color(0.50f, 0.74f, 0.71f, 1f);
        public static readonly Color KunlunCyanSoft = new Color(0.42f, 0.62f, 0.61f, 0.72f);
        public static readonly Color KunlunCyanBorder = new Color(0.46f, 0.66f, 0.64f, 0.44f);
        public static readonly Color JadeWhite = new Color(0.93f, 0.95f, 0.93f, 1f);
        public static readonly Color InkTealDark = new Color(0.032f, 0.044f, 0.049f, 0.94f);
        public static readonly Color InkTealPanel = new Color(0.042f, 0.056f, 0.062f, 0.88f);
        public static Font BrushFont
        {
            get
            {
                if (!brushFont) brushFont = Resources.Load<Font>("UI/Fonts/ZhiMangXing-Regular");
                return brushFont ? brushFont : ScrollFont;
            }
        }

        public static float FitScale => Mathf.Clamp(Mathf.Min(Screen.width / 1440f, Screen.height / 840f), 0.50f, 1.5f);

        public static void Fill(Rect rect, Color color) => DrawTinted(rect, Texture2D.whiteTexture, color);
        public static void Hairline(Rect rect) => Fill(rect, Copper);

        public static void DrawFadeHairline(Rect rect, Color color)
        {
            if (!fadeLine)
            {
                fadeLine = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 128; i++)
                {
                    float u = i / 127f;
                    float a = Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f);
                    a = Mathf.Pow(a, 0.75f);
                    fadeLine.SetPixel(i, 0, new Color(1f, 1f, 1f, a));
                }
                fadeLine.Apply(false, true);
            }
            DrawTinted(rect, fadeLine, color);
        }

        public static void DrawInkScreen()
        {
            DrawPrepScreen();
        }

        static Texture2D prepPaper;
        static Texture2D studyWash;
        static Texture2D prepLandscape;
        static Texture2D sanctumCharBg;
        static Texture2D sanctumBagBg;
        static Texture2D sanctumScrollBg;
        static bool sanctumLoaded;
        public static readonly Color PrepText = new Color(0.91f, 0.89f, 0.84f, 1f);
        public static readonly Color PrepMuted = new Color(0.62f, 0.60f, 0.56f, 1f);

        static void EnsureSanctumBackdrops()
        {
            if (sanctumLoaded) return;
            sanctumLoaded = true;
            sanctumCharBg = Resources.Load<Texture2D>("UI/Sanctum/bg_character_sanctum");
            sanctumBagBg = Resources.Load<Texture2D>("UI/Sanctum/bg_bag_enso");
            sanctumScrollBg = Resources.Load<Texture2D>("UI/Sanctum/bg_scroll_mist");
        }

        public static void DrawCharacterSanctumBackdrop()
        {
            EnsureSanctumBackdrops();
            if (sanctumCharBg != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), sanctumCharBg, ScaleMode.ScaleAndCrop, false);
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.015f, 0.025f, 0.030f, 0.14f));
            }
            else
            {
                DrawPrepScreen();
            }
        }

        public static void DrawBagEnsoBackdrop()
        {
            EnsureSanctumBackdrops();
            if (sanctumBagBg != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), sanctumBagBg, ScaleMode.ScaleAndCrop, false);
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.012f, 0.020f, 0.025f, 0.12f));
            }
            else
            {
                DrawPrepScreen();
            }
        }

        public static void DrawPrepScreen()
        {
            EnsureSanctumBackdrops();
            if (sanctumScrollBg != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), sanctumScrollBg, ScaleMode.ScaleAndCrop, false);
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.012f, 0.020f, 0.024f, 0.16f));
                return;
            }
            if (!prepPaper) prepPaper = BuildPrepPaper(false);
            DrawTex(new Rect(0, 0, Screen.width, Screen.height), prepPaper, 0.96f);
        }

        /// <summary>
        /// 宋版「乌丝栏」极细无重框器物槽（零黄色斜涂！选中态为干净 1px 温润古金细框 + 极淡墨光微亮）。
        /// </summary>
        public static void DrawUisilanSlot(Rect r, bool selected, bool hovered, bool occupied, Color rarityCol)
        {
            float bgAlpha = selected ? 0.46f : (hovered ? 0.38f : 0.28f);
            Fill(r, new Color(0.022f, 0.034f, 0.040f, bgAlpha));

            if (selected)
            {
                // 极克制的温润古金内晕（绝不用刺眼大黄涂抹）
                Fill(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.075f));
                Color edge = new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.88f);
                Fill(new Rect(r.x, r.y, r.width, 1f), edge);
                Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), edge);
                Fill(new Rect(r.x, r.y, 1f, r.height), edge);
                Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), edge);
                DrawBronzeCornerTicks(r, 5f, new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.92f));
            }
            else
            {
                // 乌丝栏上下略明、左右极细的古籍界格质感
                Color topBot = hovered
                    ? new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.56f)
                    : new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.32f);
                Color side = hovered
                    ? new Color(KunlunCyanBorder.r, KunlunCyanBorder.g, KunlunCyanBorder.b, 0.42f)
                    : new Color(KunlunCyanBorder.r, KunlunCyanBorder.g, KunlunCyanBorder.b, 0.22f);
                Fill(new Rect(r.x, r.y, r.width, 1f), topBot);
                Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), topBot);
                Fill(new Rect(r.x, r.y, 1f, r.height), side);
                Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), side);
            }

            // 已占有器物底部 1.5px 品质包浆细线（仙品青玉 / 神珍古金）
            if (occupied)
            {
                Fill(new Rect(r.x + 8f, r.yMax - 2.5f, r.width - 16f, 1.5f),
                    new Color(rarityCol.r, rarityCol.g, rarityCol.b, selected ? 0.92f : 0.62f));
            }
        }

        public static void DrawCharacterStudy(Rect rect)
        {
            if (!prepLandscape) prepLandscape = Resources.Load<Texture2D>("UI/Character/ink_mountain_study");
            if (prepLandscape)
            {
                var previous = GUI.color;
                GUI.color = new Color(0.62f, 0.64f, 0.66f, 0.72f);
                GUI.DrawTexture(rect, prepLandscape, ScaleMode.ScaleAndCrop, true);
                GUI.color = previous;
                Fill(rect, new Color(0.03f, 0.032f, 0.038f, 0.35f));
            }
            else
            {
                if (!studyWash) studyWash = BuildPrepPaper(true);
                DrawTex(rect, studyWash);
            }
            Hairline(new Rect(rect.x, rect.y, rect.width, 1));
            Hairline(new Rect(rect.x, rect.yMax - 1, rect.width, 1));
        }

        static Texture2D BuildPrepPaper(bool study)
        {
            const int width = 512, height = 320;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = study ? "Character ink wash" : "Deep Xuan Paper",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = x / (width - 1f), v = y / (height - 1f);
                float macro = Mathf.PerlinNoise(2.6f * u + 11f, 2.8f * v + 7f);
                float mid = Mathf.PerlinNoise(8.5f * u + 3f, 9.2f * v + 19f);
                float fiber = Mathf.PerlinNoise(u * 68f + 5f, v * 28f + 13f) - 0.5f;
                float vig = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.48f));
                float centerGlow = Mathf.Clamp01(1f - vig * 1.15f);

                if (study)
                {
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.52f - vig) * 3.2f));
                    float tone = 0.055f + 0.045f * macro + 0.020f * mid;
                    colors[y * width + x] = new Color(tone * 0.95f, tone * 0.98f, tone * 1.04f, edge * 0.85f);
                }
                else
                {
                    // 宋代暗青墨古绢宣纸底衬（深青墨底 + 细纤维肌理 + 极淡远山墨影，绝非死黑网页块）
                    float tone = 0.032f + 0.026f * centerGlow + 0.016f * (macro - 0.5f) + 0.009f * (mid - 0.5f) + 0.007f * fiber;
                    float ridge = 0.14f + 0.14f * Mathf.PerlinNoise(u * 3.8f + 4.2f, 1.3f) + 0.05f * Mathf.PerlinNoise(u * 9.5f + 1.1f, 2.7f);
                    float mountainMask = Mathf.Clamp01((ridge - v) * 9f) * 0.022f;
                    tone = Mathf.Clamp(tone - mountainMask * 0.45f, 0.018f, 0.095f);
                    colors[y * width + x] = new Color(tone * 0.82f, tone * 1.04f, tone * 1.08f, 0.98f);
                }
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            return texture;
        }

        public static void PrepPlate(Rect rect, float shade = 0.32f)
        {
            // 昆仑青墨微透器物底板 + 极细古铜折角
            Fill(rect, new Color(0.022f, 0.034f, 0.040f, Mathf.Clamp01(shade * 0.85f)));
            DrawBronzeCornerTicks(rect, 7f, new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.42f));
        }

        public static bool DrawPrepButton(Rect rect, string label, int size, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect, hover ? new Color(0.14f, 0.16f, 0.15f, 0.78f) : new Color(0.030f, 0.044f, 0.050f, 0.72f));
            if (hover)
            {
                DrawInkBrushBack(rect, new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.22f));
                Fill(new Rect(rect.x, rect.y + 4, 2, rect.height - 8), Cinnabar);
            }
            Color edge = hover ? new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.78f) : new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.42f);
            Fill(new Rect(rect.x, rect.y, rect.width, 1), edge);
            Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), edge);
            Fill(new Rect(rect.x, rect.y, 1, rect.height), edge);
            Fill(new Rect(rect.xMax - 1, rect.y, 1, rect.height), edge);
            DrawBronzeCornerTicks(rect, 6f, new Color(GoldBright.r, GoldBright.g, GoldBright.b, hover ? 0.85f : 0.45f));
            DrawText(rect, label, ScrollFont, size, !enabled ? PrepMuted : (hover ? GoldBright : JadeWhite));
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public static void PrepSection(Rect rect, string label, float s)
        {
            Fill(new Rect(rect.x, rect.y + 6 * s, 2.5f, rect.height - 12 * s), Cinnabar);
            DrawText(new Rect(rect.x + 12 * s, rect.y, rect.width - 12 * s, rect.height),
                label, ScrollFont, Mathf.RoundToInt(17 * s), GoldBright, TextAnchor.MiddleLeft);
            DrawFadeHairline(new Rect(rect.x, rect.yMax, rect.width, 1), new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.48f));
        }

        public static void DrawInkRibbon(Rect rect)
        {
            if (!ribbon)
            {
                ribbon = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < ribbon.width; i++)
                {
                    float u = i / (ribbon.width - 1f);
                    float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.22f);
                    edge = edge * edge * (3f - 2f * edge);
                    ribbon.SetPixel(i, 0, new Color(1f, 1f, 1f, edge));
                }
                ribbon.Apply(false, true);
            }
            DrawTinted(rect, ribbon, new Color(0.048f, 0.044f, 0.040f, 0.94f));
            DrawFadeHairline(new Rect(rect.x + rect.width * 0.12f, rect.y, rect.width * 0.76f, 1f), new Color(0.72f, 0.62f, 0.42f, 0.52f));
            DrawFadeHairline(new Rect(rect.x + rect.width * 0.12f, rect.yMax - 1f, rect.width * 0.76f, 1f), new Color(0.72f, 0.62f, 0.42f, 0.52f));
        }

        public static void DrawInkTab(Rect rect, string label, bool selected, bool enabled = true)
        {
            float s = FitScale;
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Color col = !enabled ? new Color(0.64f, 0.66f, 0.65f, 0.72f)
                : (selected ? GoldBright : (hover ? JadeWhite : new Color(0.76f, 0.75f, 0.71f, 0.86f)));
            DrawText(rect, label, ScrollFont, Mathf.RoundToInt(22f * s), col, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            if (selected)
            {
                float lineW = rect.width * 0.58f;
                DrawFadeHairline(new Rect(rect.x + (rect.width - lineW) * 0.5f, rect.yMax - 2f, lineW, 1.5f), GoldBright);
            }
        }

        public enum PrepPage { Character, Inventory, Skills, Talisman }

        /// <summary>
        /// 战备养成组顶部无框极简居中页签：人物 | 行囊 | 神通 | 法宝，并配右上灵蕴与 ESC 返回提示。
        /// </summary>
        public static void DrawPrepTabs(Rect rect, PrepPage page)
        {
            float s = FitScale;
            float tabW = 92f * s;
            float gap = 22f * s;
            float totalW = tabW * 4f + gap * 3f;
            float startX = (Screen.width - totalW) * 0.5f;

            var character = new Rect(startX, rect.y, tabW, rect.height);
            var bag = new Rect(character.xMax + gap, rect.y, tabW, rect.height);
            var skills = new Rect(bag.xMax + gap, rect.y, tabW, rect.height);
            var talisman = new Rect(skills.xMax + gap, rect.y, tabW, rect.height);

            DrawInkTab(character, "人物", page == PrepPage.Character);
            DrawInkTab(bag, "行囊", page == PrepPage.Inventory);
            DrawInkTab(skills, "神通", page == PrepPage.Skills);
            DrawInkTab(talisman, "法宝", page == PrepPage.Talisman, true);

            // 右上灵蕴与 ESC 返回
            Progress.EnsureLoaded();
            DrawText(new Rect(rect.xMax - 240f * s, rect.y, 150f * s, rect.height),
                $"灵蕴  {Progress.Essence}", ScrollFont, Mathf.RoundToInt(14.5f * s), GoldSoft, TextAnchor.MiddleRight);
            DrawText(new Rect(rect.xMax - 82f * s, rect.y, 82f * s, rect.height),
                "[ESC] 返回", SansFont, Mathf.RoundToInt(12.5f * s), PrepMuted, TextAnchor.MiddleRight);

            DrawFadeHairline(new Rect(rect.x, rect.yMax + 4f * s, rect.width, 1f),
                new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.34f));

            // 支持鼠标点击或 Q / E 顺滑切换全部 4 个战备页签
            if (page != PrepPage.Character && GUI.Button(character, GUIContent.none, GUIStyle.none))
            {
                Zaomeng.Systems.Talisman.TalismanUI.Instance?.Close();
                Object.FindObjectOfType<InventoryUI>()?.OpenCharacter();
            }
            if (page != PrepPage.Inventory && GUI.Button(bag, GUIContent.none, GUIStyle.none))
            {
                Zaomeng.Systems.Talisman.TalismanUI.Instance?.Close();
                Object.FindObjectOfType<InventoryUI>()?.Open();
            }
            if (page != PrepPage.Skills && GUI.Button(skills, GUIContent.none, GUIStyle.none))
            {
                Zaomeng.Systems.Talisman.TalismanUI.Instance?.Close();
                Object.FindObjectOfType<SkillHUD>()?.Open();
            }
            if (page != PrepPage.Talisman && GUI.Button(talisman, GUIContent.none, GUIStyle.none))
                Zaomeng.Systems.Talisman.TalismanUI.EnsureExists()?.Open();

            if (Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.Q)
                {
                    if (page == PrepPage.Inventory) Object.FindObjectOfType<InventoryUI>()?.OpenCharacter();
                    else if (page == PrepPage.Skills) Object.FindObjectOfType<InventoryUI>()?.Open();
                    else if (page == PrepPage.Talisman) { Zaomeng.Systems.Talisman.TalismanUI.Instance?.Close(); Object.FindObjectOfType<SkillHUD>()?.Open(); }
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.E)
                {
                    if (page == PrepPage.Character) Object.FindObjectOfType<InventoryUI>()?.Open();
                    else if (page == PrepPage.Inventory) Object.FindObjectOfType<SkillHUD>()?.Open();
                    else if (page == PrepPage.Skills) Zaomeng.Systems.Talisman.TalismanUI.EnsureExists()?.Open();
                    Event.current.Use();
                }
            }
        }

        /// <summary>抗锯齿深墨圆印技能底框（普通位单丝环，大招位双丝环）。</summary>
        public static void DrawInkRing(Rect rect, bool isUlt = false)
        {
            Texture2D target = isUlt ? ringUlt : ringNormal;
            if (!target)
            {
                const int sz = 128;
                target = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    float fillA = 1f - Mathf.SmoothStep(58.5f, 60.5f, d);
                    float grad = Mathf.Clamp01(1f - (d / 60f) * 0.35f);
                    Color col = new Color(0.035f * grad, 0.033f * grad, 0.038f * grad, 0.80f * fillA);

                    // 平滑抗锯齿外铜环
                    float outerRing = 1f - Mathf.SmoothStep(0.5f, 1.8f, Mathf.Abs(d - 60.2f));
                    Color ringCol = isUlt ? new Color(0.78f, 0.66f, 0.42f, 0.82f) : new Color(0.68f, 0.58f, 0.40f, 0.62f);
                    if (outerRing > 0.001f)
                        col = Color.Lerp(col, new Color(ringCol.r, ringCol.g, ringCol.b, Mathf.Max(col.a, ringCol.a)), outerRing);

                    if (isUlt)
                    {
                        float innerRing = 1f - Mathf.SmoothStep(0.3f, 1.3f, Mathf.Abs(d - 55.2f));
                        if (innerRing > 0.001f)
                            col = Color.Lerp(col, new Color(0.74f, 0.62f, 0.40f, 0.38f), innerRing * 0.65f);
                    }
                    pixels[y * sz + x] = col;
                }
                target.SetPixels(pixels);
                target.Apply(false, true);
                if (isUlt) ringUlt = target; else ringNormal = target;
            }
            DrawTex(rect, target);
        }

        /// <summary>写实极简墨玉细条（横向柔和渐变 + 1px 暗铜框 + 残影 + 末端微锋）。</summary>
        public static void DrawSleekBar(Rect r, float pct, float ghostPct, Color leftCol, Color rightCol, Color borderCol)
        {
            pct = Mathf.Clamp01(pct);
            ghostPct = Mathf.Clamp01(ghostPct);

            // 深墨底槽
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0.03f, 0.03f, 0.035f, 0.72f));
            // 1px 四边暗铜细框
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, 1f), borderCol);
            Fill(new Rect(r.x - 1f, r.yMax, r.width + 2f, 1f), borderCol);
            Fill(new Rect(r.x - 1f, r.y, 1f, r.height), borderCol);
            Fill(new Rect(r.xMax, r.y, 1f, r.height), borderCol);

            // 受击残影
            if (ghostPct > pct + 0.003f)
                Fill(new Rect(r.x, r.y, r.width * ghostPct, r.height), new Color(0.55f, 0.42f, 0.32f, 0.62f));

            // 柔和横向渐变填充
            if (pct > 0.002f)
            {
                if (!gradBarTex)
                {
                    gradBarTex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    for (int i = 0; i < 64; i++)
                    {
                        float t = i / 63f;
                        gradBarTex.SetPixel(i, 0, Color.Lerp(new Color(0.72f, 0.72f, 0.72f, 1f), Color.white, t));
                    }
                    gradBarTex.Apply(false, true);
                }
                float fillW = r.width * pct;
                Color mid = Color.Lerp(leftCol, rightCol, 0.65f);
                DrawTinted(new Rect(r.x, r.y, fillW, r.height), gradBarTex, mid);
                // 末端 2px 温润高光亮锋
                if (fillW > 4f && pct < 0.995f)
                    Fill(new Rect(r.x + fillW - 2f, r.y, 2f, r.height), new Color(0.95f, 0.90f, 0.78f, 0.85f));
            }
        }
        static Font sansFont;
        static GUIStyle scratchStyle;
        static float inputBlockUntil;
        static ThirdPersonCamera cachedTpCam;
        static bool pausedByUI;

        sealed class ExternalModalEntry
        {
            public string id;
            public System.Func<bool> isOpen;
            public System.Func<bool> pausesWorld;
            public System.Action closeAction;
            public int escPriority;
        }

        static readonly List<ExternalModalEntry> externalModals = new List<ExternalModalEntry>();

        /// <summary>
        /// 供扩展模块（对话 / 任务志 / 三界舆图等）向核心 UI 状态机注册模态状态与 Esc 关闭回调，避免循环依赖。
        /// </summary>
        public static void RegisterModal(string id, System.Func<bool> isOpen, System.Func<bool> pausesWorld, System.Action closeAction, int escPriority = 50)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = 0; i < externalModals.Count; i++)
            {
                if (externalModals[i].id == id)
                {
                    externalModals[i].isOpen = isOpen;
                    externalModals[i].pausesWorld = pausesWorld;
                    externalModals[i].closeAction = closeAction;
                    externalModals[i].escPriority = escPriority;
                    return;
                }
            }
            externalModals.Add(new ExternalModalEntry
            {
                id = id,
                isOpen = isOpen,
                pausesWorld = pausesWorld,
                closeAction = closeAction,
                escPriority = escPriority
            });
            externalModals.Sort((a, b) => b.escPriority.CompareTo(a.escPriority));
        }

        public static void UnregisterModal(string id)
        {
            for (int i = externalModals.Count - 1; i >= 0; i--)
                if (externalModals[i].id == id) externalModals.RemoveAt(i);
        }

        /// <summary>按优先级尝试关闭当前打开的扩展模态界面（供 GameFlow Esc 链调用）。</summary>
        public static bool TryCloseTopExternalModal()
        {
            for (int i = 0; i < externalModals.Count; i++)
            {
                var m = externalModals[i];
                if (m.isOpen != null && m.isOpen())
                {
                    m.closeAction?.Invoke();
                    return true;
                }
            }
            return false;
        }

        /// <summary>关闭除指定 ID 之外的扩展模态面板（互斥打开如 L 任务志 / M 大地图）。</summary>
        public static void CloseOtherExternalModals(string exceptId)
        {
            for (int i = 0; i < externalModals.Count; i++)
            {
                var m = externalModals[i];
                if (m.id == exceptId) continue;
                if (m.isOpen != null && m.isOpen())
                    m.closeAction?.Invoke();
            }
        }

        static bool IsAnyExternalModalOpen()
        {
            for (int i = 0; i < externalModals.Count; i++)
                if (externalModals[i].isOpen != null && externalModals[i].isOpen()) return true;
            return false;
        }

        static bool ShouldExternalModalPauseWorld()
        {
            for (int i = 0; i < externalModals.Count; i++)
            {
                var m = externalModals[i];
                if (m.isOpen != null && m.isOpen() && m.pausesWorld != null && m.pausesWorld())
                    return true;
            }
            return false;
        }

        /// <summary>任意模态界面（主菜单 / 暂停 / 胜利 / 技能装配 / 随身行囊 / 字卷碑文 / 游历指南 / 对话 / 任务志 / 舆图）是否打开。</summary>
        public static bool IsAnyModalOpen
        {
            get
            {
                return MainMenu.IsOpen
                    || GameFlow.IsModalOpen
                    || SkillHUD.IsPanelOpen
                    || InventoryUI.IsPanelOpen
                    || Alchemy.IsOpen
                    || LoreReaderUI.IsOpen
                    || GuideSystem.IsOpen
                    || IsAnyExternalModalOpen();
            }
        }

        /// <summary>任意需要冻结世界时间的模态界面是否打开。</summary>
        public static bool ShouldPauseWorld
        {
            get
            {
                return MainMenu.IsOpen
                    || GameFlow.IsPausedModal
                    || SkillHUD.IsPanelOpen
                    || InventoryUI.IsPanelOpen
                    || LoreReaderUI.IsOpen
                    || GuideSystem.IsOpen
                    || ShouldExternalModalPauseWorld();
            }
        }

        /// <summary>面板开启期间，或刚刚关闭后的 0.18 秒防误触保护窗口内屏蔽战斗与视角输入。</summary>
        public static bool IsInputBlocked
        {
            get { return IsAnyModalOpen || SkillLoadout.UIOpen || Time.timeScale <= 0.001f || Time.unscaledTime < inputBlockUntil; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void ResetModalStatics()
        {
            inputBlockUntil = 0f;
            cachedTpCam = null;
            pausedByUI = false;
            LoreReaderUI.ResetStatic();
        }

        /// <summary>根据当前弹窗状态统一同步 UIOpen、鼠标显隐、世界时间及第三人称视角锁。</summary>
        public static void SyncCursorState()
        {
            bool any = IsAnyModalOpen;
            SkillLoadout.UIOpen = any;

            bool pauseWorld = ShouldPauseWorld;
            if (pauseWorld)
            {
                pausedByUI = true;
                if (Time.timeScale != 0f) Time.timeScale = 0f;
            }
            else if (pausedByUI)
            {
                pausedByUI = false;
                Time.timeScale = 1f;
            }

            if (cachedTpCam == null) cachedTpCam = Object.FindObjectOfType<ThirdPersonCamera>();

            if (any)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
                if (cachedTpCam != null) cachedTpCam.SetCursorLocked(false);
            }
            else
            {
                if (cachedTpCam != null) cachedTpCam.SetCursorLocked(true);
                else
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        /// <summary>某弹窗关闭时调用：同步光标状态，若已无弹窗则加短暂防点击穿透保护。</summary>
        public static void NotifyModalClosed(float blockDuration = 0.18f)
        {
            inputBlockUntil = Mathf.Max(inputBlockUntil, Time.unscaledTime + blockDuration);
            SyncCursorState();
        }

        public static Texture2D Tex(string name)
        {
            if (string.IsNullOrEmpty(name)) return Texture2D.whiteTexture;
            if (texCache.TryGetValue(name, out var cached) && cached != null) return cached;
            var loaded = Resources.Load<Texture2D>("UI/B2/" + name);
            if (loaded != null) texCache[name] = loaded;
            return loaded != null ? loaded : Texture2D.whiteTexture;
        }

        public static bool HasTex(string name)
        {
            return Resources.Load<Texture2D>("UI/B2/" + name) != null;
        }

        /// <summary>古风字卷 / 石碑铭文专用字体（优先使用项目内导入的霞鹜文楷，缺失时回退系统楷体）。</summary>
        public static Font ScrollFont
        {
            get
            {
                if (scrollFont != null) return scrollFont;
                scrollFont = Resources.Load<Font>("UI/Fonts/LXGWWenKai-Regular");
                if (scrollFont == null) scrollFont = KaiFont;
                return scrollFont;
            }
        }

        public static Font KaiFont
        {
            get
            {
                if (kaiFont != null) return kaiFont;
                kaiFont = Resources.Load<Font>("UI/Fonts/LXGWWenKai-Regular");
                if (kaiFont != null) return kaiFont;
                try
                {
                    kaiFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "KaiTi", "楷体", "STKaiti", "华文楷体", "Microsoft YaHei", "微软雅黑", "SimHei" }, 24);
                }
                catch { kaiFont = null; }
                if (kaiFont == null) kaiFont = SansFont;
                return kaiFont;
            }
        }

        public static Font SansFont
        {
            get
            {
                if (sansFont != null) return sansFont;
                try
                {
                    sansFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "SimHei", "Noto Sans CJK SC", "Arial" }, 20);
                }
                catch { sansFont = null; }
                if (sansFont == null) sansFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return sansFont;
            }
        }

        public static Texture2D SkillIconTex(SkillId id)
        {
            switch (id)
            {
                case SkillId.FlameDash: return Tex("icon_flamedash");
                case SkillId.EyeBeam: return Tex("icon_eyebeam");
                case SkillId.FlameStorm: return Tex("icon_flamestorm");
                case SkillId.SeventyTwo: return Tex("icon_seventytwo");
                case SkillId.FireDemonSlash: return Tex("icon_firedemon");
                case SkillId.CloudSomersault: return Tex("icon_cloud");
                default: return Tex("icon_empty");
            }
        }

        static Texture2D SanctumItemTex(string name, string legacyFallback)
        {
            string key = "sanctum_item_" + name;
            if (!texCache.TryGetValue(key, out Texture2D t))
            {
                t = Resources.Load<Texture2D>("UI/Sanctum/Items/" + name);
                texCache[key] = t;
            }
            return t != null ? t : Tex(legacyFallback);
        }

        public static Texture2D ItemIconTex(int itemId, ItemType fallbackType = ItemType.Material)
        {
            int baseId = ItemDb.BaseId(itemId);
            if (baseId >= 301 && baseId <= 309)
                return SanctumItemTex("item_skybook_scroll", "item_charm_wood");

            switch (baseId)
            {
                // 丹药与灵果
                case 1:
                case 2:
                case Alchemy.Pill:
                case 204:
                    return SanctumItemTex("item_elixir_bottle", "item_pill_hp");

                // 兵器（凡品赤木→盘龙乌铁→玄金云龙→炽焰赤金→镇岳八棱铜棍→神珍如意金箍棒）
                case 11: return SanctumItemTex("item_starter_staff", "item_staff_iron");
                case 12: return SanctumItemTex("item_dragon_staff", "item_staff_dragon");
                case 521: return SanctumItemTex("item_obsidian_staff", "item_staff_dragon");
                case 506: return SanctumItemTex("item_flame_staff", "item_staff_dragon");
                case 511: return SanctumItemTex("item_bronze_staff", "item_staff_iron");
                case 13: return SanctumItemTex("item_jingu_staff", "item_staff_dragon");

                // 身甲（赭黄云纹→昆仑玄铁→玄金云龙鳞甲→炽焰赤金羽鳞甲→镇岳玄铜山文重甲→神珍锁子黄金甲）
                case 21: return SanctumItemTex("item_starter_cloth", "item_armor_cloth");
                case 22: return SanctumItemTex("item_gold_armor", "item_armor_chain");
                case 523: return SanctumItemTex("item_obsidian_armor", "item_armor_chain");
                case 502: return SanctumItemTex("item_bifang_armor", "item_armor_chain");
                case 513: return SanctumItemTex("item_bronze_armor", "item_armor_chain");
                case 507: return SanctumItemTex("item_sovereign_armor", "item_armor_chain");

                // 头冠（素发巾→玄铁凤翅短翎冠→玄金凤翅中翎冠→赤金凤翅长翎冠→巨制古铜凤翅冠→神珍凤翅紫金冠）
                case 40: return SanctumItemTex("item_starter_band", "slot_sil_helm");
                case 41: return SanctumItemTex("item_iron_headband", "slot_sil_helm");
                case 522: return SanctumItemTex("item_obsidian_crown", "slot_sil_helm");
                case 501: return SanctumItemTex("item_flame_crown", "slot_sil_helm");
                case 512: return SanctumItemTex("item_bronze_helm", "slot_sil_helm");
                case 531: return SanctumItemTex("item_phoenix_crown", "slot_sil_helm");

                // 护腕（玄革护腕→铆钉玄铁臂铠→玄金龙纹臂铠→赤金雷火臂铠→镇岳怒狮铜臂铠→神珍龙筋鎏金腕）
                case 50: return SanctumItemTex("item_starter_wraps", "slot_sil_bracer");
                case 51: return SanctumItemTex("item_iron_bracer", "slot_sil_bracer");
                case 524: return SanctumItemTex("item_obsidian_bracer", "slot_sil_bracer");
                case 503: return SanctumItemTex("item_flame_bracer", "slot_sil_bracer");
                case 514: return SanctumItemTex("item_bronze_bracer", "slot_sil_bracer");
                case 532: return SanctumItemTex("item_dragon_bracer_gold", "slot_sil_bracer");

                // 战靴（玄革短靴→锻铁护胫战靴→玄金云龙战靴→赤金踏焰战靴→踏岳玄铜重靴→神珍藕丝步云履）
                case 60: return SanctumItemTex("item_starter_sandals", "slot_sil_boots");
                case 61: return SanctumItemTex("item_cliff_boots", "slot_sil_boots");
                case 525: return SanctumItemTex("item_obsidian_boots", "slot_sil_boots");
                case 504: return SanctumItemTex("item_flame_boots", "slot_sil_boots");
                case 515: return SanctumItemTex("item_bronze_boots", "slot_sil_boots");
                case 533: return SanctumItemTex("item_cloud_boots", "slot_sil_boots");

                // 珍玩与腰佩（青玉云璧→玄铁玉璧→玄金盘龙玉印→炽焰兽首印→镇岳断斧铜符→神珍东海定海珠）
                case 31:
                    return SanctumItemTex("item_starter_woodcharm", "item_charm_wood");
                case 32:
                case 205:
                    return SanctumItemTex("item_kunlun_jade", "item_charm_jade");
                case 526:
                    return SanctumItemTex("item_obsidian_seal", "item_charm_jade");
                case 505:
                    return SanctumItemTex("item_julingshen_seal", "item_charm_jade");
                case 516:
                    return SanctumItemTex("item_bronze_tally", "item_charm_jade");
                case 534:
                    return SanctumItemTex("item_sea_pearl", "item_charm_jade");

                // 灵光与灵材
                case 401:
                    return SanctumItemTex("item_spirit_light", "item_yaodan");
                case 91:
                case 201:
                case 202:
                case 203:
                case Alchemy.Herb:
                case Alchemy.Dew:
                    return SanctumItemTex("item_myth_ore", "item_yaodan");
            }
            switch (fallbackType)
            {
                case ItemType.Consumable: return SanctumItemTex("item_elixir_bottle", "item_pill_hp");
                case ItemType.Weapon: return SanctumItemTex("item_jingu_staff", "item_staff_iron");
                case ItemType.Armor: return SanctumItemTex("item_gold_armor", "item_armor_cloth");
                case ItemType.Charm: return SanctumItemTex("item_kunlun_jade", "item_charm_wood");
                case ItemType.Helm: return SanctumItemTex("item_phoenix_crown", "slot_sil_helm");
                case ItemType.Bracer: return SanctumItemTex("item_iron_bracer", "slot_sil_bracer");
                case ItemType.Boots: return SanctumItemTex("item_cloud_boots", "slot_sil_boots");
                case ItemType.Collectible:
                case ItemType.KeyItem: return SanctumItemTex("item_skybook_scroll", "item_charm_wood");
                default: return SanctumItemTex("item_myth_ore", "item_yaodan");
            }
        }

        public static Texture2D EquipSlotSilhouette(ItemType slotType)
        {
            switch (slotType)
            {
                case ItemType.Helm: return Tex("slot_sil_helm");
                case ItemType.Armor: return Tex("slot_sil_armor");
                case ItemType.Boots: return Tex("slot_sil_boots");
                case ItemType.Weapon: return Tex("slot_sil_weapon");
                case ItemType.Bracer: return Tex("slot_sil_bracer");
                case ItemType.Charm: return Tex("slot_sil_charm");
                default: return Tex("icon_empty");
            }
        }

        static GUIStyle Scratch(Font font, int size, TextAnchor align, FontStyle style = FontStyle.Normal)
        {
            if (scratchStyle == null)
            {
                scratchStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
            }
            scratchStyle.font = font != null ? font : SansFont;
            scratchStyle.fontSize = Mathf.Max(9, size);
            scratchStyle.alignment = align;
            scratchStyle.fontStyle = style;
            scratchStyle.wordWrap = false;
            return scratchStyle;
        }

        public static void DrawText(Rect r, string text, Font font, int size, Color color,
                                    TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal,
                                    bool outline = false, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0.01f) return;
            var st = Scratch(font, size, align, style);

            if (outline)
            {
                Color oc = new Color(0.04f, 0.03f, 0.03f, 0.92f * alpha);
                st.normal.textColor = oc;
                float d = Mathf.Max(1f, size * 0.06f);
                GUI.Label(new Rect(r.x - d, r.y, r.width, r.height), text, st);
                GUI.Label(new Rect(r.x + d, r.y, r.width, r.height), text, st);
                GUI.Label(new Rect(r.x, r.y - d, r.width, r.height), text, st);
                GUI.Label(new Rect(r.x, r.y + d, r.width, r.height), text, st);
            }
            else
            {
                st.normal.textColor = new Color(0.03f, 0.02f, 0.02f, 0.85f * alpha);
                float off = Mathf.Max(1f, size * 0.07f);
                GUI.Label(new Rect(r.x, r.y + off, r.width, r.height), text, st);
            }

            st.normal.textColor = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.Label(r, text, st);
        }

        public static void DrawWrappedText(Rect r, string text, Font font, int size, Color color,
                                           TextAnchor align = TextAnchor.MiddleLeft, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0.01f) return;
            var st = Scratch(font, size, align, FontStyle.Normal);
            st.wordWrap = true;
            st.normal.textColor = new Color(0.03f, 0.02f, 0.02f, 0.78f * alpha);
            GUI.Label(new Rect(r.x, r.y + 1.2f, r.width, r.height), text, st);
            st.normal.textColor = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.Label(r, text, st);
            st.wordWrap = false;
        }

        public static void DrawTex(Rect r, Texture2D tex, float alpha = 1f)
        {
            if (tex == null || alpha <= 0.01f) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        public static void DrawTinted(Rect r, Texture2D tex, Color tint)
        {
            if (tex == null || tint.a <= 0.01f) return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        public static void DrawClippedFill(Rect r, Texture2D tex, float pct, float alpha = 1f)
        {
            pct = Mathf.Clamp01(pct);
            if (tex == null || pct <= 0.002f || alpha <= 0.01f) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Rect dst = new Rect(r.x, r.y, r.width * pct, r.height);
            Rect src = new Rect(0f, 0f, pct, 1f);
            GUI.DrawTextureWithTexCoords(dst, tex, src, true);
            GUI.color = old;
        }

        public static void DrawClippedFillRange(Rect r, Texture2D tex, float uStart, float uEnd, float pct, float alpha = 1f)
        {
            pct = Mathf.Clamp01(pct);
            if (tex == null || pct <= 0.002f || alpha <= 0.01f) return;
            float u = Mathf.Lerp(uStart, uEnd, pct);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Rect dst = new Rect(r.x, r.y, r.width * u, r.height);
            Rect src = new Rect(0f, 0f, u, 1f);
            GUI.DrawTextureWithTexCoords(dst, tex, src, true);
            GUI.color = old;
        }

        /// <summary>
        /// 绘制刀锋斜切血/蓝/灵蕴槽：底层槽 → 残影缓冲 → 渐变填充 → 刀锋外框 → 末端光效。
        /// </summary>
        public static void DrawBladeBar(Rect r, Texture2D fillTex, float pct, float ghostPct,
                                        bool isGemTip = false, bool showFlare = true, float alpha = 1f)
        {
            pct = Mathf.Clamp01(pct);
            DrawTex(r, Tex("bar_blade_bg"), alpha);
            if (ghostPct > pct + 0.004f)
                DrawClippedFillRange(r, Tex("bar_blade_ghost"), 0.014f, 0.962f, Mathf.Clamp01(ghostPct), alpha);
            DrawClippedFillRange(r, fillTex, 0.014f, 0.962f, pct, alpha);
            DrawTex(r, Tex("bar_blade_frame"), alpha);

            if (pct > 0.015f && pct < 0.995f)
            {
                float u = Mathf.Lerp(0.018f, 0.954f, pct);
                float usableX = r.x + r.width * u;
                if (isGemTip)
                {
                    float gSz = r.height * 0.92f;
                    DrawTex(new Rect(usableX - gSz * 0.5f, r.y + (r.height - gSz) * 0.5f, gSz, gSz),
                            Tex("bar_blade_tip_gem"), alpha);
                }
                else if (showFlare)
                {
                    float fw = r.height * 0.80f;
                    DrawTex(new Rect(usableX - fw * 0.5f, r.y, fw, r.height), Tex("bar_blade_flare"), alpha);
                }
            }
        }

        public static void DrawModalBackdrop(float alpha = 0.68f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.02f, 0.02f, 0.03f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        static Texture2D inkBrushStrokeTex;
        static Texture2D featheredInkBandTex;
        static Texture2D topFeatheredInkBandTex;
        static Texture2D softHaloTex;
        static Texture2D fogWispTex;
        static Texture2D lacqueredBarTex;
        static Texture2D diamondTipTex;

        public static Texture2D SoftHaloTexture { get { EnsureCraftTextures(); return softHaloTex; } }
        public static Texture2D FogWispTexture { get { EnsureCraftTextures(); return fogWispTex; } }
        public static Texture2D FeatheredInkBandTexture { get { EnsureCraftTextures(); return featheredInkBandTex; } }
        public static Texture2D TopFeatheredInkBandTexture { get { EnsureCraftTextures(); return topFeatheredInkBandTex; } }

        static float SmoothStepEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void EnsureCraftTextures()
        {
            if (inkBrushStrokeTex == null)
            {
                const int w = 256, h = 48;
                inkBrushStrokeTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y / (h - 1f)) * 2f - 1f;
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (w - 1f);
                        float horiz = SmoothStepEdge(0.0f, 0.24f, u) * (1f - SmoothStepEdge(0.76f, 1.0f, u));
                        float n1 = Mathf.PerlinNoise(u * 14f + 2.3f, y * 0.22f + 5.1f);
                        float n2 = Mathf.PerlinNoise(u * 38f + 9.7f, y * 0.45f + 1.4f);
                        float edgeNoise = (n1 * 0.65f + n2 * 0.35f) * 0.26f;
                        float vert = 1f - SmoothStepEdge(0.54f - edgeNoise, 0.98f, Mathf.Abs(v));
                        float dryBrush = Mathf.Lerp(0.78f, 1.0f, n1);
                        px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(horiz * vert * dryBrush));
                    }
                }
                inkBrushStrokeTex.SetPixels(px);
                inkBrushStrokeTex.Apply(false, true);
            }

            if (featheredInkBandTex == null)
            {
                const int w = 8, h = 256;
                featheredInkBandTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    // Texture2D y=0 是底边（最实），y=h-1 是顶边（完全羽化透明）
                    float v = y / (h - 1f);
                    float a = 1f - SmoothStepEdge(0.56f, 1.0f, v);
                    a = Mathf.Pow(a, 0.85f);
                    for (int x = 0; x < w; x++)
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
                featheredInkBandTex.SetPixels(px);
                featheredInkBandTex.Apply(false, true);
            }

            if (topFeatheredInkBandTex == null)
            {
                const int w = 8, h = 256;
                topFeatheredInkBandTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    // Texture2D y=h-1 是顶边（最实），y=0 是底边（完全羽化透明）
                    float v = y / (h - 1f);
                    float a = SmoothStepEdge(0.0f, 0.52f, v);
                    a = Mathf.Pow(a, 0.85f);
                    for (int x = 0; x < w; x++)
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
                topFeatheredInkBandTex.SetPixels(px);
                topFeatheredInkBandTex.Apply(false, true);
            }

            if (softHaloTex == null)
            {
                const int sz = 128;
                softHaloTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                softHaloTex.SetPixels(px);
                softHaloTex.Apply(false, true);
            }

            if (fogWispTex == null)
            {
                const int sz = 128;
                fogWispTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float radial = 1f - SmoothStepEdge(0.15f, 0.98f, r);
                    float n = Mathf.PerlinNoise(x * 0.042f + 4.3f, y * 0.042f + 8.1f) * 0.65f
                            + Mathf.PerlinNoise(x * 0.095f + 12.2f, y * 0.095f + 2.7f) * 0.35f;
                    float a = Mathf.Clamp01(radial * Mathf.Lerp(0.55f, 1.35f, n));
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                fogWispTex.SetPixels(px);
                fogWispTex.Apply(false, true);
            }

            if (lacqueredBarTex == null)
            {
                const int w = 128, h = 24;
                lacqueredBarTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);
                    // 上缘微高光 + 下缘沉暗的漆器金属纵渐变
                    float sheen = Mathf.Lerp(0.68f, 1.12f, Mathf.Pow(v, 0.65f));
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (w - 1f);
                        float brush = 0.94f + 0.06f * Mathf.PerlinNoise(u * 18f, v * 4f);
                        float tipGlow = 1f + SmoothStepEdge(0.84f, 1.0f, u) * 0.16f;
                        float c = Mathf.Clamp01(sheen * brush * tipGlow);
                        px[y * w + x] = new Color(c, c, c, 1f);
                    }
                }
                lacqueredBarTex.SetPixels(px);
                lacqueredBarTex.Apply(false, true);
            }

            if (diamondTipTex == null)
            {
                const int sz = 32;
                diamondTipTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float d = (Mathf.Abs(x - half) + Mathf.Abs(y - half)) / half;
                    float a = 1f - SmoothStepEdge(0.82f, 1.0f, d);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                diamondTipTex.SetPixels(px);
                diamondTipTex.Apply(false, true);
            }
        }

        /// <summary>绘制水平水墨飞白笔触底衬（用于 Boss 名号、阶段标、选中行高亮）。</summary>
        public static void DrawInkBrushBack(Rect r, Color tint)
        {
            EnsureCraftTextures();
            DrawTinted(r, inkBrushStrokeTex, tint);
        }

        /// <summary>绘制极细 1px 古铜中式内折角装饰（克制器物感）。</summary>
        public static void DrawBronzeCornerTicks(Rect r, float len, Color col)
        {
            float l = Mathf.Min(len, Mathf.Min(r.width, r.height) * 0.35f);
            const float pad = 3f;
            float x0 = r.x + pad, y0 = r.y + pad, x1 = r.xMax - pad, y1 = r.yMax - pad;
            // 左上
            Fill(new Rect(x0, y0, l, 1f), col);
            Fill(new Rect(x0, y0, 1f, l), col);
            // 右上
            Fill(new Rect(x1 - l, y0, l, 1f), col);
            Fill(new Rect(x1 - 1f, y0, 1f, l), col);
            // 左下
            Fill(new Rect(x0, y1 - 1f, l, 1f), col);
            Fill(new Rect(x0, y1 - l, 1f, l), col);
            // 右下
            Fill(new Rect(x1 - l, y1 - 1f, l, 1f), col);
            Fill(new Rect(x1 - 1f, y1 - l, 1f, l), col);
        }

        /// <summary>绘制一枚精致克制的传统朱砂小方印（如「官」「圣」「昆」）。</summary>
        public static void DrawCinnabarSeal(Rect r, string glyph, float alpha = 0.92f)
        {
            Color bg = new Color(0.56f, 0.17f, 0.13f, 0.88f * alpha);
            Color bd = new Color(0.84f, 0.42f, 0.34f, 0.78f * alpha);
            Fill(r, bg);
            Fill(new Rect(r.x + 1.5f, r.y + 1.5f, r.width - 3f, 1f), bd);
            Fill(new Rect(r.x + 1.5f, r.yMax - 2.5f, r.width - 3f, 1f), bd);
            Fill(new Rect(r.x + 1.5f, r.y + 1.5f, 1f, r.height - 3f), bd);
            Fill(new Rect(r.xMax - 2.5f, r.y + 1.5f, 1f, r.height - 3f), bd);
            DrawText(r, glyph, ScrollFont, Mathf.RoundToInt(r.height * 0.56f),
                new Color(0.96f, 0.90f, 0.82f, alpha), TextAnchor.MiddleCenter, FontStyle.Bold, false, alpha);
        }

        /// <summary>绘制昆仑青墨玉金卡片（深青墨底 + 1px 细框 + 古铜内折角 + 可选选中飞白金晕与朱砂左竖印）。</summary>
        public static void DrawKunlunCard(Rect r, float alpha = 0.94f, bool selected = false, bool goldAccent = false)
        {
            Fill(r, new Color(0.028f, 0.044f, 0.050f, 0.92f * alpha));
            if (selected)
            {
                DrawInkBrushBack(r, new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.24f * alpha));
                Fill(new Rect(r.x, r.y + 3f, 2.5f, r.height - 6f), new Color(Cinnabar.r, Cinnabar.g, Cinnabar.b, alpha));
            }
            Color edge = (goldAccent || selected)
                ? new Color(GoldSoft.r, GoldSoft.g, GoldSoft.b, 0.68f * alpha)
                : new Color(KunlunCyanBorder.r, KunlunCyanBorder.g, KunlunCyanBorder.b, 0.48f * alpha);
            Fill(new Rect(r.x, r.y, r.width, 1f), edge);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), edge);
            Fill(new Rect(r.x, r.y, 1f, r.height), edge);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), edge);
            DrawBronzeCornerTicks(r, 7f, new Color(GoldBright.r, GoldBright.g, GoldBright.b, (selected || goldAccent ? 0.72f : 0.36f) * alpha));
        }

        /// <summary>绘制漆金锻造 Boss 长血条（暗墨血槽 + 漆面朱砂渐变 + 锻金外框 + 两侧收尖菱饰）。</summary>
        public static void DrawForgedBossBar(Rect r, float pct, float alpha = 1f)
        {
            EnsureCraftTextures();
            pct = Mathf.Clamp01(pct);

            // 深墨内槽
            Fill(r, new Color(0.025f, 0.036f, 0.042f, 0.92f * alpha));

            // 漆器朱砂渐变血条
            if (pct > 0.002f)
            {
                Rect fillR = new Rect(r.x + 1.5f, r.y + 1.5f, (r.width - 3f) * pct, r.height - 3f);
                DrawTinted(fillR, lacqueredBarTex, new Color(0.66f, 0.17f, 0.14f, 0.96f * alpha));
                // 末端亮芒微线
                if (pct < 0.995f)
                    Fill(new Rect(fillR.xMax - 2f, fillR.y, 2f, fillR.height), new Color(0.98f, 0.78f, 0.56f, 0.85f * alpha));
            }

            // 锻金外框
            Color frame = new Color(0.76f, 0.65f, 0.46f, 0.85f * alpha);
            Fill(new Rect(r.x, r.y, r.width, 1.5f), frame);
            Fill(new Rect(r.x, r.yMax - 1.5f, r.width, 1.5f), frame);
            Fill(new Rect(r.x, r.y, 1.5f, r.height), frame);
            Fill(new Rect(r.xMax - 1.5f, r.y, 1.5f, r.height), frame);

            // 两侧精致古铜菱形收尖饰端
            float dSz = r.height * 1.15f;
            DrawTinted(new Rect(r.x - dSz * 0.72f, r.center.y - dSz * 0.5f, dSz, dSz), diamondTipTex, frame);
            DrawTinted(new Rect(r.xMax - dSz * 0.28f, r.center.y - dSz * 0.5f, dSz, dSz), diamondTipTex, frame);
            float innerSz = dSz * 0.45f;
            DrawTinted(new Rect(r.x - dSz * 0.22f - innerSz * 0.5f, r.center.y - innerSz * 0.5f, innerSz, innerSz), diamondTipTex, new Color(Cinnabar.r, Cinnabar.g, Cinnabar.b, alpha));
            DrawTinted(new Rect(r.xMax + dSz * 0.22f - innerSz * 0.5f, r.center.y - innerSz * 0.5f, innerSz, innerSz), diamondTipTex, new Color(Cinnabar.r, Cinnabar.g, Cinnabar.b, alpha));
        }

        /// <summary>绘制昆仑青墨玉金面板边框（青黛暗底 + 1px 青玉/旧金细框 + 古铜内折角）。</summary>
        public static void DrawKunlunFrame(Rect r, float alpha = 1f, bool goldAccent = false)
        {
            DrawKunlunCard(r, alpha, selected: false, goldAccent: goldAccent);
        }

        public static void DrawModalFrame(Rect r, float alpha = 1f)
        {
            Fill(r, new Color(.052f,.047f,.043f,.9f * alpha));
            Hairline(new Rect(r.x,r.y,r.width,1));
        }

        public static bool DrawStyledButton(Rect r, string label, int fontSize, bool enabled = true, bool highlight = false)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            if (hover || highlight) Fill(r, new Color(.24f,.17f,.12f,.28f));
            if (highlight) Fill(new Rect(r.x,r.y + 3,2,r.height - 6), Cinnabar);
            Hairline(new Rect(r.x,r.yMax - 1,r.width,1));

            Color tc = !enabled ? InkMuted : (hover ? Color.white : GoldBright);
            DrawText(r, label, KaiFont, fontSize, tc, TextAnchor.MiddleCenter, FontStyle.Bold, false, enabled ? 1f : 0.72f);

            // 使用不可见标准按钮触发点击判定，保持键盘/鼠标事件流一致
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        static readonly string[] DigitsUpper = { "零", "壹", "贰", "叁", "肆", "伍", "陆", "柒", "捌", "玖" };
        static readonly string[] DigitsLower = { "零", "一", "二", "三", "四", "五", "六", "七", "八", "九" };

        public static string ToChineseNumeral(int value, bool financial = true)
        {
            string[] d = financial ? DigitsUpper : DigitsLower;
            string ten = financial ? "拾" : "十";
            if (value <= 0) return d[0];
            if (value < 10) return d[value];
            if (value == 10) return ten;
            if (value < 20) return ten + d[value % 10];
            if (value < 100)
            {
                int tens = value / 10;
                int ones = value % 10;
                return d[tens] + ten + (ones > 0 ? d[ones] : "");
            }
            return value.ToString();
        }

        /// <summary>
        /// 轻量级扇形冷却与外圈圆弧贴图生成器（仅进度变化超过 1.5% 时更新像素）。
        /// </summary>
        public sealed class RadialOverlay
        {
            const int Size = 96;
            readonly Texture2D tex;
            readonly Color32[] pixels;
            float lastFrac = -1f;
            bool lastIsCooldown = true;

            public RadialOverlay()
            {
                tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                pixels = new Color32[Size * Size];
            }

            public Texture2D UpdateAndGet(float frac, bool isCooldown)
            {
                frac = Mathf.Clamp01(frac);
                if (Mathf.Abs(frac - lastFrac) >= 0.015f || isCooldown != lastIsCooldown)
                {
                    lastFrac = frac;
                    lastIsCooldown = isCooldown;
                    Rebuild(frac, isCooldown);
                }
                return tex;
            }

            void Rebuild(float frac, bool isCooldown)
            {
                float half = Size * 0.5f;
                float sweepAngle = frac * 360f;
                Color32 arcCol = isCooldown ? new Color32(255, 224, 128, 255) : new Color32(92, 198, 255, 240);
                Color32 sweepHand = new Color32(255, 232, 150, 225);

                for (int y = 0; y < Size; y++)
                {
                    float dy = y + 0.5f - half;
                    for (int x = 0; x < Size; x++)
                    {
                        float dx = x + 0.5f - half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy) / half;
                        int idx = (Size - 1 - y) * Size + x; // GUI Y-down vs Texture2D Y-up

                        if (r > 0.99f)
                        {
                            pixels[idx] = new Color32(0, 0, 0, 0);
                            continue;
                        }

                        // 从正上方 (12点) 顺时针角度 0..360
                        float ang = Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg;
                        if (ang < 0f) ang += 360f;

                        // 外圈进度亮弧 (r in 0.87..0.97)
                        if (r >= 0.87f && r <= 0.97f)
                        {
                            bool lit = isCooldown ? (ang >= sweepAngle) : (ang <= sweepAngle);
                            pixels[idx] = lit ? arcCol : new Color32(20, 16, 18, 120);
                            continue;
                        }

                        if (r >= 0.84f)
                        {
                            pixels[idx] = new Color32(0, 0, 0, 0);
                            continue;
                        }

                        // 内部扇形暗影遮罩
                        if (isCooldown)
                        {
                            if (Mathf.Abs(ang - sweepAngle) < 4.5f && sweepAngle > 1f && sweepAngle < 359f)
                                pixels[idx] = sweepHand;
                            else if (ang <= sweepAngle)
                                pixels[idx] = new Color32(8, 10, 14, 188);
                            else
                                pixels[idx] = new Color32(10, 14, 18, 118);
                        }
                        else
                        {
                            // 法力不足时的轻量暗化遮罩
                            pixels[idx] = new Color32(12, 16, 24, 138);
                        }
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
            }
        }
    }
}
