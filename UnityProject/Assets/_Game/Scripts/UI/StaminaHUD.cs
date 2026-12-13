using UnityEngine;
using Zaomeng.Systems.Flight;

namespace Zaomeng
{
    /// <summary>
    /// 体力条 HUD（IMGUI）：仿原神 / 鸣潮——**贴人物右侧的圆弧**，不是屏幕底部的横条。
    /// 尺寸按"角色在屏幕上的高度"取比例，所以换分辨率、拉近拉远都不会忽大忽小；
    /// 弧高只到躯干，不压脸。满体力淡出，消耗/恢复时淡入，低体力变琥珀、力竭变红。
    /// </summary>
    public class StaminaHUD : MonoBehaviour
    {
        public TravelController travel;
        public Camera cam;

        [Header("按角色屏幕高度取比例（0.26 ≈ 原神手感）")]
        [Tooltip("圆弧半径 / 角色屏幕高度")]
        public float radiusOfChar = 0.26f;
        [Tooltip("圆弧线条粗细 / 角色屏幕高度")]
        public float thicknessOfChar = 0.022f;
        [Tooltip("圆心相对角色中线的右移 / 角色屏幕高度")]
        public float offsetOfChar = 0.10f;
        [Tooltip("圆心高度（0=脚底 1=头顶，0.45 约在腰腹）")]
        public float centerHeightOfChar = 0.45f;
        [Tooltip("角色实际身高（米），用于投影计算")]
        public float charHeightMeters = 1.72f;

        [Header("形状")]
        [Tooltip("圆弧张开的总角度（度）")]
        public float arcSpan = 110f;
        [Tooltip("半径/粗细的像素上下限，防止极端镜头下过小过大")]
        public float minRadiusPx = 16f;
        public float maxRadiusPx = 140f;

        [Header("配色")]
        public Color fillColor = new Color(0.96f, 0.87f, 0.56f, 1f);
        public Color lowColor = new Color(0.95f, 0.56f, 0.20f, 1f);
        public Color emptyColor = new Color(0.86f, 0.26f, 0.22f, 1f);
        public Color grooveColor = new Color(0.18f, 0.14f, 0.12f, 0.65f);
        public Color tickColor = new Color(0.90f, 0.76f, 0.46f, 0.95f);

        Font font;
        GUIStyle hintStyle;
        GUIStyle warnStyle;
        Texture2D white;
        float alpha;
        float shownAt;
        float nextResolveAt;

        void Awake()
        {
            white = Texture2D.whiteTexture;
            shownAt = Time.time;
        }

        void OnDestroy()
        {
            travel = null;
            cam = null;
        }

        void Update()
        {
            if (travel == null)
            {
                if (Time.unscaledTime < nextResolveAt) return;
                nextResolveAt = Time.unscaledTime + 0.6f;
                travel = FindObjectOfType<TravelController>();
                if (travel == null) return;
            }

            bool wantShow = travel.Stamina01 < 0.995f || travel.IsSprinting;
            alpha = Mathf.MoveTowards(alpha, wantShow ? 1f : 0f,
                Time.unscaledDeltaTime * (wantShow ? 7f : 1.8f));
        }

        void EnsureStyles()
        {
            if (hintStyle != null) return;
            try { font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "微软雅黑", "SimHei", "Noto Sans CJK SC", "Arial" }, 18); }
            catch { font = null; }
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            hintStyle = new GUIStyle(GUI.skin.label);
            hintStyle.font = font;
            hintStyle.alignment = TextAnchor.MiddleCenter;
            hintStyle.normal.textColor = new Color(0.92f, 0.88f, 0.78f);

            warnStyle = new GUIStyle(hintStyle);
            warnStyle.fontStyle = FontStyle.Bold;
        }

        void OnGUI()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (InkGoldUI.IsAnyModalOpen) return;
            if (travel == null) return;
            EnsureStyles();

            if (alpha > 0.01f)
            {
                if (cam == null) cam = Camera.main;
                if (cam != null) DrawArcNearCharacter();
            }

            float scale = Mathf.Max(0.6f, Screen.height / 1080f);
            float t = Time.time - shownAt;
            if (t < 12f)
                DrawHints(scale, Mathf.Clamp01((12f - t) / 2f));
        }

        void DrawArcNearCharacter()
        {
            // 用头顶/脚底投影出角色在屏幕上的高度，所有尺寸都按它取比例
            Vector3 basePos = travel.transform.position;
            Vector3 sFeet = cam.WorldToScreenPoint(basePos + Vector3.up * 0.05f);
            Vector3 sHead = cam.WorldToScreenPoint(basePos + Vector3.up * charHeightMeters);
            if (sFeet.z <= 0.05f || sHead.z <= 0.05f) return;

            float charPx = Mathf.Abs(sHead.y - sFeet.y);
            if (charPx < 4f) return;

            float radius = Mathf.Clamp(charPx * radiusOfChar, minRadiusPx, maxRadiusPx);
            float thick = Mathf.Clamp(charPx * thicknessOfChar, 1.5f, 10f);
            float offset = charPx * offsetOfChar;

            Vector3 chestWorld = basePos + Vector3.up * (charHeightMeters * centerHeightOfChar);
            Vector3 sChest = cam.WorldToScreenPoint(chestWorld);

            Vector2 center = new Vector2(sChest.x + offset, Screen.height - sChest.y);

            float half = arcSpan * 0.5f;
            float start = -half;
            float end = half;
            float st = Mathf.Clamp01(travel.Stamina01);

            // 底槽（暗色，保证亮背景也看得清）
            DrawArc(center, radius, thick + 2f, start, end,
                    new Color(0.05f, 0.04f, 0.04f, 0.42f * alpha), 40);

            // 已消耗部分
            if (st < 0.999f)
            {
                float usedEnd = Mathf.Lerp(start, end, 1f - st);
                DrawArc(center, radius, thick, start, usedEnd,
                        new Color(grooveColor.r, grooveColor.g, grooveColor.b, grooveColor.a * alpha), 36);
            }

            // 剩余体力
            Color fill = fillColor;
            if (travel.SprintExhausted) fill = emptyColor;
            else if (st < 0.25f) fill = lowColor;
            fill.a *= alpha;

            float litEnd = Mathf.Lerp(start, end, st);
            DrawArc(center, radius, thick, start, litEnd, fill, 36);

            // 端点圆头
            DrawArc(center, radius, thick * 1.5f, litEnd - 1.6f, litEnd + 1.6f,
                    new Color(fill.r, fill.g, fill.b, fill.a * 0.95f), 4);

            // 刻度短线（每 25% 一条，仿原神）
            Color tc = tickColor;
            for (int i = 0; i <= 4; i++)
            {
                float a = Mathf.Lerp(start, end, i / 4f);
                float a2 = Mathf.Min(end, a + 0.5f);
                float k = (i <= Mathf.RoundToInt(st * 4f)) ? 1f : 0.45f;
                DrawArc(center, radius + thick * 0.85f, Mathf.Max(1.2f, thick * 0.42f), a, a2,
                        new Color(tc.r, tc.g, tc.b, tc.a * alpha * k), 2);
            }

            // 力竭提示
            if (travel.SprintExhausted)
            {
                warnStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(thick * 3.4f, 11f, 22f));
                warnStyle.normal.textColor = new Color(0.95f, 0.45f, 0.35f, alpha);
                GUI.Label(new Rect(center.x + radius * 0.45f, center.y - radius - thick * 5f,
                                   radius * 2f, thick * 4f), "力竭", warnStyle);
            }
        }

        /// <summary>
        /// 用一串小方块沿圆周摆出圆弧（IMGUI 没有原生弧线绘制）。
        /// 直接算坐标、不旋转 GUI 矩阵，所以不会被旋转累积影响。
        /// </summary>
        void DrawArc(Vector2 center, float radius, float thickness,
                     float startDeg, float endDeg, Color color, int steps)
        {
            if (radius <= 0.5f || thickness <= 0.05f) return;
            float span = endDeg - startDeg;
            if (span <= 0.01f) return;

            // 弧长决定采样密度，短线也不至于出现锯齿间隙
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(span) / 3f) * 2, 2, Mathf.Max(2, steps * 2));
            float stepDeg = span / n;

            Color old = GUI.color;
            GUI.color = color;

            float half = thickness * 0.5f;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Deg2Rad * (startDeg + stepDeg * i);
                float x = center.x + radius * Mathf.Cos(a);
                float y = center.y + radius * Mathf.Sin(a);
                GUI.DrawTexture(new Rect(x - half, y - half, thickness, thickness), white);
            }

            GUI.color = old;
        }

        void DrawHints(float scale, float a)
        {
            if (a <= 0.01f) return;
            var cloud = CloudSomersaultController.Instance;
            if (cloud != null && cloud.IsFlying) return;

            float s = InkGoldUI.FitScale;
            float w = Mathf.Min(Screen.width * 0.72f, 700f * s);
            float h = 28f * s;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 34f * s;
            Rect r = new Rect(x, y, w, h);

            InkGoldUI.DrawInkBrushBack(new Rect(r.x - 24f * s, r.y - 2f * s, r.width + 48f * s, r.height + 4f * s),
                new Color(0.018f, 0.028f, 0.034f, 0.72f * a));
            InkGoldUI.DrawFadeHairline(new Rect(r.x, r.y, r.width, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f * a));

            InkGoldUI.DrawText(r,
                               "左键 普攻  ·  G 交互  ·  C 筋斗云  ·  M 山河图  ·  L 任务志  ·  V 技能  ·  B 行囊",
                               InkGoldUI.SansFont, Mathf.RoundToInt(12.5f * s),
                               InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, false, a * 0.88f);
        }
    }
}
