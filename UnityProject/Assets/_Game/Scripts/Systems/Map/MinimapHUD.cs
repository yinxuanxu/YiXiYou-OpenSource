using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Map
{
    /// <summary>
    /// 右上角 V3.1 极简东方银丝星宿罗盘 HUD（100% 统一 UGUI + 0-GC 标记池）：
    /// - 1px 极细银白圆环 + 轻透墨雾底盘 + 36 格极细星刻度 + 朱砂正北微针；
    /// - 预池化 24 枚 UGUI 标记节点，零每帧分配；支持跨层上下微标（▲/▼）；
    /// - 右侧极简 1px 银线九重海拔竖尺（九 → 一），当前重朱砂竖标点亮；
    /// - 保留 UseLegacyOnGuiFallback 回退。
    /// </summary>
    public sealed class MinimapHUD : MonoBehaviour
    {
        [Header("小地图参数")]
        public float worldScanRadius = 55f;
        public float crossLayerThresholdY = 4.5f;

        const int MaxBlips = 24;
        const float DiscSize = 140f;
        const float DiscRadius = 59f;

        static Texture2D compassDiscTex;
        static Sprite compassDiscSprite;
        static Texture2D playerArrowTex;
        static Sprite playerArrowSprite;

        readonly List<MapMarkerInfo> nearbyMarkers = new List<MapMarkerInfo>(32);
        static readonly string[] TierGlyphs = { "一", "二", "三", "四", "五", "六", "七", "八", "九" };

        Canvas hudCanvas;
        CanvasGroup hudGroup;
        RectTransform arrowRt;
        RectTransform[] blipRoots;
        Image[] blipDots;
        Text[] blipElevTexts;

        Image[] rulerTicks;
        Image[] rulerActiveBars;
        Text[] rulerTexts;
        Text zoneTitleText;
        Text hintText;

        Camera cachedCam;
        float nextCamResolveAt;
        int lastTierOrder = -1;
        bool lastUnderworld;
        int lastElevMeters = int.MinValue;
        string lastZoneName;
        float currentAlpha;

        struct BlipCache
        {
            public bool active;
            public string elev;
        }
        BlipCache[] blipCaches;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            compassDiscTex = null;
            compassDiscSprite = null;
            playerArrowTex = null;
            playerArrowSprite = null;
        }

        void Awake()
        {
            EnsureUguiBuilt();
        }

        void OnDestroy()
        {
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
        }

        void EnsureUguiBuilt()
        {
            if (hudCanvas != null) return;
            EnsureProceduralTextures();

            hudCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_MinimapCanvas",
                Ui3ACanvasFactory.SortHudBase + 6, false, out hudGroup);
            hudGroup.alpha = 0f;

            // 右上角主锚容器（避开屏幕极角，与左上任务追踪平衡呼应）+ 亮景极柔径向暗晕
            var root = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "MinimapRoot",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-34f, -38f), new Vector2(204f, 196f));
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(root, "MinimapReadabilityHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-4f, -6f), new Vector2(310f, 286f), maxAlpha: 0.38f);

            // 1. 圆形极简银丝星盘
            var discRt = Ui3ACanvasFactory.CreateRect(root, "CompassDisc",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, 0f), new Vector2(DiscSize, DiscSize));
            var discImg = discRt.gameObject.AddComponent<Image>();
            discImg.sprite = compassDiscSprite;
            discImg.color = Color.white;
            discImg.raycastTarget = false;

            // 正北朱砂小针
            Ui3ACanvasFactory.CreateImage(discRt, "NorthNeedle",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -2f), new Vector2(2f, 9f), Ui3ACanvasFactory.CinnabarAccent);

            // 2. 预池化标记点（0-GC）
            blipRoots = new RectTransform[MaxBlips];
            blipDots = new Image[MaxBlips];
            blipElevTexts = new Text[MaxBlips];
            blipCaches = new BlipCache[MaxBlips];

            for (int i = 0; i < MaxBlips; i++)
            {
                var br = Ui3ACanvasFactory.CreateRect(discRt, "Blip_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(18f, 18f));
                var dot = Ui3ACanvasFactory.CreateImage(br, "Dot",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(6f, 6f), Ui3ACanvasFactory.PureWhite);
                var elevTxt = Ui3ACanvasFactory.CreateText(br, "Elev",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(5f, 0f), new Vector2(14f, 14f), "", Ui3ACanvasFactory.SansMediumFont, 10,
                    Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
                br.gameObject.SetActive(false);

                blipRoots[i] = br;
                blipDots[i] = dot;
                blipElevTexts[i] = elevTxt;
            }

            // 3. 中心玩家朝向净白箭头
            arrowRt = Ui3ACanvasFactory.CreateRect(discRt, "PlayerArrow",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(16f, 16f));
            var arrowImg = arrowRt.gameObject.AddComponent<Image>();
            arrowImg.sprite = playerArrowSprite;
            arrowImg.color = Ui3ACanvasFactory.PureWhite;
            arrowImg.raycastTarget = false;

            // 4. 右侧九重海拔极简竖尺（九 → 一）
            var rulerRt = Ui3ACanvasFactory.CreateRect(root, "AltitudeRuler",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -2f), new Vector2(30f, DiscSize - 4f));
            Ui3ACanvasFactory.CreateHairline(rulerRt, "Spine",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(1f, -8f), Ui3ACanvasFactory.HairlineSoft);

            rulerTicks = new Image[9];
            rulerActiveBars = new Image[9];
            rulerTexts = new Text[9];
            float step = (DiscSize - 4f) / 9f;

            for (int i = 0; i < 9; i++)
            {
                int tierNum = 9 - i;
                float cy = -(i + 0.5f) * step;

                rulerTicks[i] = Ui3ACanvasFactory.CreateImage(rulerRt, "Tick_" + tierNum,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(4f, cy), new Vector2(4f, 1f), Ui3ACanvasFactory.HairlineSoft);

                rulerActiveBars[i] = Ui3ACanvasFactory.CreateImage(rulerRt, "ActiveBar_" + tierNum,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    new Vector2(0f, cy), new Vector2(2.5f, step - 3f), Ui3ACanvasFactory.CinnabarAccent);
                rulerActiveBars[i].gameObject.SetActive(false);

                rulerTexts[i] = Ui3ACanvasFactory.CreateText(rulerRt, "Tier_" + tierNum,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, cy), new Vector2(-10f, step), TierGlyphs[tierNum - 1],
                    Ui3ACanvasFactory.SerifBoldFont, 11, Ui3ACanvasFactory.DimGrey,
                    TextAnchor.MiddleCenter, addShadow: true);
            }

            // 5. 底部地名、海拔与极简键位提示
            zoneTitleText = Ui3ACanvasFactory.CreateText(root, "ZoneTitle",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -DiscSize - 10f), new Vector2(260f, 22f), "",
                Ui3ACanvasFactory.SerifBoldFont, 15, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleRight, addShadow: true);

            hintText = Ui3ACanvasFactory.CreateText(root, "MapHint",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -DiscSize - 33f), new Vector2(260f, 18f),
                "[ M ] 三界舆图   ·   [ L ] 任务志",
                Ui3ACanvasFactory.SansMediumFont, 11, Ui3ACanvasFactory.StoneGrey,
                TextAnchor.MiddleRight, addShadow: true);
        }

        void LateUpdate()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (hudGroup != null) hudGroup.alpha = 0f;
                return;
            }

            EnsureUguiBuilt();

            var player = WorldMapRegistry.GetPlayer();
            bool visible = player != null && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen;
            float targetA = visible ? 1f : 0f;
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetA, Time.unscaledDeltaTime * (visible ? 6.5f : 9f));
            hudGroup.alpha = currentAlpha;
            if (currentAlpha <= 0.01f || player == null) return;

            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
            {
                float now = Time.unscaledTime;
                if (now >= nextCamResolveAt)
                {
                    nextCamResolveAt = now + 0.5f;
                    cachedCam = Camera.main;
                }
            }

            float camYaw = cachedCam != null ? cachedCam.transform.eulerAngles.y : player.eulerAngles.y;

            // 玩家相对相机朝向箭头（UGUI Z 轴逆时针为正，故取负）
            float relYaw = player.eulerAngles.y - camYaw;
            arrowRt.localRotation = Quaternion.Euler(0f, 0f, -relYaw);

            // 更新周边标记池（0-GC）
            WorldMapRegistry.CollectNearbyWorldMarkers(player.position, worldScanRadius, nearbyMarkers);
            float rad = camYaw * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float invRadius = 1f / Mathf.Max(1f, worldScanRadius);

            int used = 0;
            for (int i = 0; i < nearbyMarkers.Count && used < MaxBlips; i++)
            {
                var m = nearbyMarkers[i];
                if (!m.hasWorldPosition) continue;

                Vector3 delta = m.worldPosition - player.position;
                float fx = delta.x;
                float fz = delta.z;
                float sqr = fx * fx + fz * fz;
                float dist = Mathf.Sqrt(sqr);
                float normDist = Mathf.Min(1f, dist * invRadius);

                float rx = fx * cos - fz * sin;
                float rz = fx * sin + fz * cos;
                float dirX = 0f, dirY = 1f;
                if (sqr > 0.001f)
                {
                    float inv = 1f / dist;
                    dirX = rx * inv;
                    dirY = rz * inv;
                }

                var br = blipRoots[used];
                if (!blipCaches[used].active)
                {
                    br.gameObject.SetActive(true);
                    blipCaches[used].active = true;
                }

                br.anchoredPosition = new Vector2(dirX * normDist * DiscRadius, dirY * normDist * DiscRadius);

                var dot = blipDots[used];
                bool isDiamond = m.kind == MapMarkerKind.Waypoint || m.kind == MapMarkerKind.MainQuest;
                float sz = isDiamond ? 7f : 5.5f;
                dot.rectTransform.sizeDelta = new Vector2(sz, sz);
                dot.rectTransform.localRotation = isDiamond ? Quaternion.Euler(0f, 0f, 45f) : Quaternion.identity;
                dot.color = ResolveBlipColor(m);

                string elevGlyph = Mathf.Abs(delta.y) >= crossLayerThresholdY ? (delta.y > 0f ? "▲" : "▼") : string.Empty;
                if (blipCaches[used].elev != elevGlyph)
                {
                    blipCaches[used].elev = elevGlyph;
                    blipElevTexts[used].text = elevGlyph;
                }
                blipElevTexts[used].color = dot.color;
                used++;
            }

            for (int i = used; i < MaxBlips; i++)
            {
                if (blipCaches[i].active)
                {
                    blipRoots[i].gameObject.SetActive(false);
                    blipCaches[i].active = false;
                }
            }

            // 更新九重海拔竖尺与地名（仅变化时刷新文本，0-GC）
            var curTier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int activeOrder = curTier != null ? Mathf.Clamp(curTier.activeOrder, 1, 9) : 1;
            string realmId = WorldMapRegistry.GetCurrentRealmId();
            bool inUnderworld = realmId == "Underworld";

            if (activeOrder != lastTierOrder || inUnderworld != lastUnderworld)
            {
                lastTierOrder = activeOrder;
                lastUnderworld = inUnderworld;
                for (int i = 0; i < 9; i++)
                {
                    int tierNum = 9 - i;
                    bool act = !inUnderworld && tierNum == activeOrder;
                    rulerTicks[i].rectTransform.sizeDelta = new Vector2(act ? 7f : 3.5f, 1f);
                    rulerTicks[i].color = act ? Ui3ACanvasFactory.CinnabarAccent : Ui3ACanvasFactory.HairlineSoft;
                    rulerActiveBars[i].gameObject.SetActive(act);
                    rulerTexts[i].fontSize = act ? 13 : 11;
                    rulerTexts[i].color = act ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                }
            }

            int elevMeters = Mathf.RoundToInt(WorldMapRegistry.GetCurrentElevationMeters());
            string zoneTitle = inUnderworld
                ? "幽冥地府 · 十八狱"
                : (curTier != null ? curTier.displayName : "九重天 · 昆仑古道");

            if (elevMeters != lastElevMeters || zoneTitle != lastZoneName)
            {
                lastElevMeters = elevMeters;
                lastZoneName = zoneTitle;
                zoneTitleText.text = $"{zoneTitle}   {elevMeters}m";
            }
        }

        static Color ResolveBlipColor(MapMarkerInfo m)
        {
            switch (m.kind)
            {
                case MapMarkerKind.Waypoint:
                    return m.unlocked ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.DimGrey;
                case MapMarkerKind.MainQuest:
                    return Ui3ACanvasFactory.CinnabarAccent;
                case MapMarkerKind.SideQuest:
                case MapMarkerKind.Watchtower:
                    return Ui3ACanvasFactory.KunlunCyan;
                case MapMarkerKind.Npc:
                    return Ui3ACanvasFactory.PureWhite;
                default:
                    return Ui3ACanvasFactory.SoftWhite;
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            var player = WorldMapRegistry.GetPlayer();
            if (player == null) return;

            GUI.depth = 7;
            float s = InkGoldUI.FitScale;
            EnsureProceduralTextures();
            float discSize = 140f * s;
            float rightMargin = 22f * s;
            float topY = 86f * s;
            Rect discRect = new Rect(Screen.width - rightMargin - 34f * s - discSize, topY, discSize, discSize);
            InkGoldUI.DrawTex(discRect, compassDiscTex, 0.94f);
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void EnsureProceduralTextures()
        {
            if (compassDiscTex == null)
            {
                // V3.1 极简东方 384x384 银丝星宿罗盘：轻透墨雾底 + 1px 建筑银丝双环 + 36 格极细银灰星刻度
                const int sz = 384;
                compassDiscTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                Color silverBright = new Color(0.95f, 0.94f, 0.92f, 0.68f);
                Color silverSoft = new Color(0.84f, 0.85f, 0.86f, 0.34f);

                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / half;

                    if (r > 1f)
                    {
                        pixels[y * sz + x] = Color.clear;
                        continue;
                    }

                    // 轻透哑墨径向底盘（清透不厚重，彻底告别旧蓝绿大黑饼）
                    float edgeMask = 1f - SmoothEdge(0.965f, 0.996f, r);
                    float baseAlpha = Mathf.Lerp(0.46f, 0.28f, r) * edgeMask;
                    Color col = new Color(0.045f, 0.052f, 0.062f, baseAlpha);

                    // 内层极细单星轨环（r = 0.54）
                    float innerOrbit = (1f - SmoothEdge(0.0015f, 0.0065f, Mathf.Abs(r - 0.54f))) * 0.28f;
                    if (innerOrbit > 0.001f)
                        col = Color.Lerp(col, silverSoft, innerOrbit);

                    // 36 格极细银灰刻度 + 四向细芒
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang < 0f) ang += Mathf.PI * 2f;
                    float deg = ang * Mathf.Rad2Deg;

                    if (r >= 0.78f && r <= 0.95f)
                    {
                        float mod90 = Mathf.Min(deg % 90f, 90f - (deg % 90f));
                        float cardinalW = 0.62f / Mathf.Max(0.4f, r);
                        float cardinal = 1f - SmoothEdge(cardinalW * 0.35f, cardinalW, mod90);
                        if (cardinal > 0.01f)
                            col = Color.Lerp(col, silverBright, cardinal * 0.76f);

                        if (r >= 0.88f)
                        {
                            float mod10 = Mathf.Min(deg % 10f, 10f - (deg % 10f));
                            float tickW = 0.42f / Mathf.Max(0.5f, r);
                            float tick = 1f - SmoothEdge(tickW * 0.35f, tickW, mod10);
                            if (tick > 0.01f)
                                col = Color.Lerp(col, silverSoft, tick * 0.60f);
                        }
                    }

                    // 外圈 1px 清晰银丝环（r = 0.972）
                    float outerRim = 1f - SmoothEdge(0.002f, 0.009f, Mathf.Abs(r - 0.972f));
                    if (outerRim > 0.001f)
                        col = Color.Lerp(col, silverBright, outerRim * 0.82f);

                    pixels[y * sz + x] = col;
                }

                compassDiscTex.SetPixels(pixels);
                compassDiscTex.Apply(false, true);
                compassDiscSprite = Sprite.Create(compassDiscTex, new Rect(0f, 0f, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            }

            if (playerArrowTex == null)
            {
                const int sz = 32;
                playerArrowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[sz * sz];
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x + 0.5f) / sz * 2f - 1f;
                    float v = (y + 0.5f) / sz * 2f - 1f;
                    bool inside = v <= 0.85f && v >= -0.65f && Mathf.Abs(u) <= (0.85f - v) * 0.45f;
                    if (inside && v < -0.25f && Mathf.Abs(u) < (-0.25f - v) * 0.85f) inside = false;
                    pixels[y * sz + x] = inside ? Color.white : Color.clear;
                }
                playerArrowTex.SetPixels(pixels);
                playerArrowTex.Apply(false, true);
                playerArrowSprite = Sprite.Create(playerArrowTex, new Rect(0f, 0f, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
