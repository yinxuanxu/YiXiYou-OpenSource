using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Settings;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Combat
{
    public enum DamagePopupKind
    {
        Normal = 0,
        Heavy = 1,
        CritOrStagger = 2,
        SeeThroughOrFinisher = 3,
        Deflect = 4,
        PlayerHeal = 5
    }

    /// <summary>
    /// 《忆西游》3A 全 UGUI 战场态势与反馈导演（零 OnGUI、全预分配对象池零每帧 GC）：
    /// 1. 不可格挡/重招「危」朱砂篆印与时序收缩金环（绑定敌怪头顶，出屏自动贴边指引，直连 MythEnemyBase.AttackTelegraphed）；
    /// 2. 极简宋版金墨世界空间伤害/暴击/识破/回血飘字（24 槽预分配池，可在系统设置随时开关）；
    /// 3. 受击来向朱砂弧形指示器（4 槽预分配程序化羽化扇弧，精准指向视野外侧后方偷袭方位，并联动 XInput 受击震动）。
    /// </summary>
    public sealed class CombatTelemetryHUD : MonoBehaviour
    {
        public static CombatTelemetryHUD Instance { get; private set; }

        const int DamagePoolSize = 24;
        const int TelegraphPoolSize = 4;
        const int DamageArcPoolSize = 4;

        struct DamagePopupSlot
        {
            public bool active;
            public RectTransform rt;
            public Text text;
            public Vector3 worldPos;
            public Vector3 velocity;
            public float elapsed;
            public float duration;
            public float baseScale;
            public Color baseColor;
        }

        struct TelegraphSealSlot
        {
            public bool active;
            public MythEnemyBase source;
            public bool perilous;
            public float elapsed;
            public float duration;
            public RectTransform root;
            public CanvasGroup group;
            public Image ringImg;
            public Image backingImg;
            public Text glyphTxt;
        }

        struct DamageArcSlot
        {
            public bool active;
            public RectTransform pivotRt;
            public RawImage arcImg;
            public Vector3 attackerWorldPos;
            public float elapsed;
            public float duration;
            public float intensity;
        }

        Canvas hudCanvas;
        CanvasGroup hudGroup;
        RectTransform hudCanvasRt;
        Camera cachedCam;
        float nextCamScanAt;

        Damageable cachedPlayerHealth;
        Transform cachedPlayerTf;
        float nextPlayerScanAt;

        readonly DamagePopupSlot[] damagePool = new DamagePopupSlot[DamagePoolSize];
        readonly TelegraphSealSlot[] telegraphPool = new TelegraphSealSlot[TelegraphPoolSize];
        readonly DamageArcSlot[] damageArcPool = new DamageArcSlot[DamageArcPoolSize];

        static Texture2D cachedArcTex;
        static Texture2D cachedRingTex;
        static Sprite cachedRingSprite;
        static DamagePopupKind? pendingOverrideKind;
        static int pendingOverrideFrame = -1;
        int damageCursor;
        int arcCursor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            pendingOverrideKind = null;
            pendingOverrideFrame = -1;
            if (cachedArcTex != null) { Destroy(cachedArcTex); cachedArcTex = null; }
            if (cachedRingSprite != null) { Destroy(cachedRingSprite); cachedRingSprite = null; }
            if (cachedRingTex != null) { Destroy(cachedRingTex); cachedRingTex = null; }
        }

        public static CombatTelemetryHUD EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CombatTelemetryHUD>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CombatTelemetryHUD>();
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
            if (!Application.isBatchMode) EnsureUgui();
        }

        void OnEnable()
        {
            Instance = this;
            MythEnemyBase.AttackTelegraphed += HandleEnemyTelegraphed;
        }

        void OnDisable()
        {
            MythEnemyBase.AttackTelegraphed -= HandleEnemyTelegraphed;
            UnbindPlayerHealth();
        }

        void OnDestroy()
        {
            MythEnemyBase.AttackTelegraphed -= HandleEnemyTelegraphed;
            UnbindPlayerHealth();
            if (Instance == this) Instance = null;
        }

        public static void SetNextDamageKindOverride(DamagePopupKind kind)
        {
            pendingOverrideKind = kind;
            pendingOverrideFrame = Time.frameCount;
        }

        public static void SpawnDamageNumber(Vector3 worldPos, float amount, DamagePopupKind kind)
        {
            if (Application.isBatchMode || amount < 1f) return;
            if (pendingOverrideKind.HasValue)
            {
                if (pendingOverrideFrame == Time.frameCount && kind != DamagePopupKind.PlayerHeal)
                    kind = pendingOverrideKind.Value;
                pendingOverrideKind = null;
                pendingOverrideFrame = -1;
            }
            if (!GameSettingsManager.ShowFloatingDamageNumbers && kind != DamagePopupKind.PlayerHeal) return;
            EnsureExists().PushDamagePopup(worldPos, Mathf.RoundToInt(amount), kind);
        }

        public static void SpawnHealNumber(Vector3 worldPos, float amount)
        {
            if (Application.isBatchMode || amount < 1f) return;
            if (!GameSettingsManager.ShowFloatingDamageNumbers) return;
            EnsureExists().PushDamagePopup(worldPos, Mathf.RoundToInt(amount), DamagePopupKind.PlayerHeal);
        }

        public static void NotifyIncomingHitDirection(Vector3 attackerWorldPos, bool heavy)
        {
            if (Application.isBatchMode) return;
            EnsureExists().PushDamageArc(attackerWorldPos, heavy ? 1.0f : 0.72f);
        }

        void HandleEnemyTelegraphed(MythEnemyBase enemy, bool perilous, float durationSec)
        {
            if (Application.isBatchMode || enemy == null) return;
            EnsureUgui();
            if (hudCanvas == null) return;

            int slotIdx = -1;
            for (int i = 0; i < TelegraphPoolSize; i++)
            {
                if (telegraphPool[i].active && telegraphPool[i].source == enemy)
                {
                    slotIdx = i;
                    break;
                }
                if (!telegraphPool[i].active && slotIdx < 0)
                    slotIdx = i;
            }
            if (slotIdx < 0) slotIdx = 0;

            ref var s = ref telegraphPool[slotIdx];
            s.active = true;
            s.source = enemy;
            s.perilous = perilous;
            s.elapsed = 0f;
            s.duration = Mathf.Clamp(durationSec, 0.35f, 2.2f);
            if (s.glyphTxt != null)
            {
                s.glyphTxt.text = perilous ? "危" : "闪";
                s.glyphTxt.color = perilous
                    ? new Color(1.0f, 0.24f, 0.16f, 1f)
                    : new Color(1.0f, 0.86f, 0.42f, 1f);
            }
            if (s.backingImg != null)
            {
                s.backingImg.color = perilous
                    ? new Color(0.18f, 0.02f, 0.015f, 0.82f)
                    : new Color(0.05f, 0.04f, 0.02f, 0.68f);
            }
            if (s.ringImg != null)
            {
                s.ringImg.color = perilous
                    ? new Color(1.0f, 0.30f, 0.18f, 0.94f)
                    : new Color(0.98f, 0.84f, 0.40f, 0.84f);
            }
            if (s.root != null) s.root.gameObject.SetActive(true);
        }

        void PushDamagePopup(Vector3 worldPos, int value, DamagePopupKind kind)
        {
            EnsureUgui();
            if (hudCanvas == null) return;

            int idx = damageCursor % DamagePoolSize;
            damageCursor++;
            ref var s = ref damagePool[idx];

            s.active = true;
            s.elapsed = 0f;
            float jitterX = ((idx * 37 % 11) - 5) * 0.09f;
            float jitterZ = ((idx * 19 % 9) - 4) * 0.08f;
            s.worldPos = worldPos + new Vector3(jitterX, 0.25f, jitterZ);
            s.velocity = new Vector3(jitterX * 0.9f, kind == DamagePopupKind.SeeThroughOrFinisher ? 2.45f : 1.75f, jitterZ * 0.9f);

            string label;
            Color col;
            float scale;
            float dur;

            switch (kind)
            {
                case DamagePopupKind.SeeThroughOrFinisher:
                    label = value.ToString() + " 破";
                    col = new Color(1.0f, 0.38f, 0.16f, 1f);
                    scale = 1.48f;
                    dur = 1.05f;
                    break;
                case DamagePopupKind.CritOrStagger:
                    label = value.ToString() + " 暴";
                    col = new Color(1.0f, 0.82f, 0.24f, 1f);
                    scale = 1.32f;
                    dur = 0.92f;
                    break;
                case DamagePopupKind.Heavy:
                    label = value.ToString();
                    col = Ui3ACanvasFactory.GoldBright;
                    scale = 1.18f;
                    dur = 0.84f;
                    break;
                case DamagePopupKind.Deflect:
                    label = value.ToString() + " 弹";
                    col = new Color(1.0f, 0.88f, 0.44f, 1f);
                    scale = 1.24f;
                    dur = 0.88f;
                    break;
                case DamagePopupKind.PlayerHeal:
                    label = "+" + value.ToString();
                    col = new Color(0.56f, 0.94f, 0.66f, 1f);
                    scale = 1.12f;
                    dur = 0.95f;
                    break;
                default:
                    label = value.ToString();
                    col = Ui3ACanvasFactory.SoftWhite;
                    scale = 0.96f;
                    dur = 0.72f;
                    break;
            }

            s.baseScale = scale;
            s.baseColor = col;
            s.duration = dur;
            if (s.text != null)
            {
                s.text.text = label;
                s.text.color = col;
            }
            if (s.rt != null)
            {
                s.rt.gameObject.SetActive(true);
                s.rt.localScale = Vector3.one * (scale * 1.25f);
            }
        }

        void PushDamageArc(Vector3 attackerWorldPos, float intensity)
        {
            EnsureUgui();
            if (hudCanvas == null) return;

            int idx = arcCursor % DamageArcPoolSize;
            arcCursor++;
            ref var a = ref damageArcPool[idx];
            a.active = true;
            a.attackerWorldPos = attackerWorldPos;
            a.elapsed = 0f;
            a.duration = 0.72f;
            a.intensity = Mathf.Clamp01(intensity);
            if (a.pivotRt != null) a.pivotRt.gameObject.SetActive(true);
        }

        void EnsureUgui()
        {
            if (hudCanvas != null) return;
            EnsureProceduralTextures();

            hudCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_CombatTelemetryCanvas",
                Ui3ACanvasFactory.SortHudBase + 15, interactive: false, out hudGroup);
            hudCanvasRt = hudCanvas.GetComponent<RectTransform>();

            // 1. 预分配 4 槽受击来向朱砂弧
            for (int i = 0; i < DamageArcPoolSize; i++)
            {
                var pivot = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "DamageArcPivot_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(360f, 360f));
                var raw = Ui3ACanvasFactory.CreateRawImage(pivot, "Arc",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(180f, 46f), cachedArcTex, new Color(0.95f, 0.22f, 0.14f, 0f));
                pivot.gameObject.SetActive(false);
                damageArcPool[i] = new DamageArcSlot
                {
                    pivotRt = pivot,
                    arcImg = raw
                };
            }

            // 2. 预分配 4 槽「危 / 闪」头顶篆印与收缩时序环
            for (int i = 0; i < TelegraphPoolSize; i++)
            {
                var root = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "TelegraphSeal_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(74f, 74f));
                var grp = root.gameObject.AddComponent<CanvasGroup>();
                var ring = Ui3ACanvasFactory.CreateImage(root, "TimingRing",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(22f, 22f), new Color(1f, 0.30f, 0.18f, 0.9f), cachedRingSprite);
                var back = Ui3ACanvasFactory.CreateImage(root, "SealBack",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(54f, 54f), new Color(0.18f, 0.02f, 0.015f, 0.82f));
                Ui3ACanvasFactory.CreateBorderFrame(back.transform, new Color(1f, 0.34f, 0.18f, 0.82f), 1.5f);
                var txt = Ui3ACanvasFactory.CreateText(back.transform, "Glyph",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, "危",
                    InkGoldUI.BrushFont, 38, new Color(1f, 0.24f, 0.16f, 1f), TextAnchor.MiddleCenter);
                root.gameObject.SetActive(false);
                telegraphPool[i] = new TelegraphSealSlot
                {
                    root = root,
                    group = grp,
                    ringImg = ring,
                    backingImg = back,
                    glyphTxt = txt
                };
            }

            // 3. 预分配 24 槽极简宋版金墨飘字
            for (int i = 0; i < DamagePoolSize; i++)
            {
                var txt = Ui3ACanvasFactory.CreateText(hudCanvas.transform, "DmgNum_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(180f, 40f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 26, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: true);
                txt.gameObject.SetActive(false);
                damagePool[i] = new DamagePopupSlot
                {
                    rt = txt.rectTransform,
                    text = txt
                };
            }
        }

        static void EnsureProceduralTextures()
        {
            if (cachedArcTex == null)
            {
                const int w = 128;
                const int h = 48;
                cachedArcTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1)) * 2f - 1f;
                    float v = y / (float)(h - 1);
                    // 拱形弯月受击弧（顶边饱满，两侧自然尖锐羽化消散）
                    float archY = 0.78f - u * u * 0.58f;
                    float dist = Mathf.Abs(v - archY);
                    float thickness = Mathf.Lerp(0.18f, 0.04f, Mathf.Abs(u));
                    float band = Mathf.Exp(-Mathf.Pow(dist / Mathf.Max(0.02f, thickness), 2f));
                    float tipFade = Mathf.Clamp01((1f - Mathf.Abs(u)) / 0.25f);
                    float a = Mathf.Clamp01(band * tipFade);
                    px[y * w + x] = new Color(1f, 0.96f, 0.92f, a);
                }
                cachedArcTex.SetPixels(px);
                cachedArcTex.Apply(false, true);
            }

            if (cachedRingTex == null)
            {
                const int sz = 96;
                cachedRingTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.075f, 2f));
                    px[y * sz + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(ring));
                }
                cachedRingTex.SetPixels(px);
                cachedRingTex.Apply(false, true);
                cachedRingSprite = Sprite.Create(cachedRingTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
            }
        }

        void ResolvePlayerBinding()
        {
            if (cachedPlayerHealth != null && cachedPlayerTf != null) return;
            if (Time.unscaledTime < nextPlayerScanAt) return;
            nextPlayerScanAt = Time.unscaledTime + 1.0f;

            var tc = FindObjectOfType<TravelController>();
            if (tc == null) return;
            cachedPlayerTf = tc.transform;
            var dmg = tc.GetComponent<Damageable>();
            if (dmg != null && dmg != cachedPlayerHealth)
            {
                UnbindPlayerHealth();
                cachedPlayerHealth = dmg;
                cachedPlayerHealth.Damaged += HandlePlayerDamaged;
            }
        }

        void UnbindPlayerHealth()
        {
            if (cachedPlayerHealth != null)
            {
                cachedPlayerHealth.Damaged -= HandlePlayerDamaged;
                cachedPlayerHealth = null;
            }
        }

        void HandlePlayerDamaged(DamageInfo info)
        {
            if (info.amount <= 0.5f) return;
            GamepadHapticsDirector.PulsePlayerDamaged(info.heavy || info.amount >= 28f);

            if (info.source != null)
                PushDamageArc(info.source.transform.position, info.heavy ? 1.0f : 0.78f);
            else if (info.knockback.sqrMagnitude > 0.01f && cachedPlayerTf != null)
                PushDamageArc(cachedPlayerTf.position - info.knockback.normalized * 4f, info.heavy ? 0.95f : 0.72f);
        }

        void LateUpdate()
        {
            if (Application.isBatchMode || hudCanvas == null) return;
            ResolvePlayerBinding();

            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen;
            if (hudCanvas.enabled == hide) hudCanvas.enabled = !hide;
            if (hide) return;

            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
            {
                if (Time.unscaledTime >= nextCamScanAt)
                {
                    nextCamScanAt = Time.unscaledTime + 0.5f;
                    cachedCam = Camera.main;
                }
            }
            if (cachedCam == null) return;

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector2 cSize = hudCanvasRt.sizeDelta;

            TickTelegraphSeals(udt, cSize);
            TickDamageNumbers(udt, cSize);
            TickDamageArcs(udt);
        }

        void TickTelegraphSeals(float udt, Vector2 cSize)
        {
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float halfW = cSize.x * 0.44f;
            float halfH = cSize.y * 0.42f;

            for (int i = 0; i < TelegraphPoolSize; i++)
            {
                ref var s = ref telegraphPool[i];
                if (!s.active) continue;

                s.elapsed += udt;
                if (s.source == null || s.source.IsDead || s.source.IsStaggered || s.elapsed >= s.duration)
                {
                    s.active = false;
                    s.source = null;
                    if (s.root != null) s.root.gameObject.SetActive(false);
                    continue;
                }

                float norm = Mathf.Clamp01(s.elapsed / Mathf.Max(0.05f, s.duration));
                Vector3 anchor = s.source.transform.position + Vector3.up * Mathf.Clamp(s.source.healthBarHeight * 0.78f, 1.75f, 3.8f);
                Vector3 sp = cachedCam.WorldToScreenPoint(anchor);

                float cx, cy;
                if (sp.z > 0.1f)
                {
                    cx = (sp.x / sw - 0.5f) * cSize.x;
                    cy = (sp.y / sh - 0.5f) * cSize.y;
                }
                else
                {
                    // 敌人在镜头背后时贴边缘指示，确保绝不漏防
                    cx = -(sp.x / sw - 0.5f) * cSize.x;
                    cy = -halfH * 0.85f;
                }

                s.root.anchoredPosition = new Vector2(Mathf.Clamp(cx, -halfW, halfW), Mathf.Clamp(cy, -halfH, halfH));

                // 初现弹跳 + 尾段淡出 + 外环向篆印高速收缩指示精确格挡/识破时刻
                float pop = norm < 0.16f ? Mathf.Lerp(1.55f, 1.0f, norm / 0.16f) : (1.0f + Mathf.Sin(norm * Mathf.PI) * 0.08f);
                float baseScale = s.perilous ? 1.08f : 0.74f;
                s.root.localScale = Vector3.one * (pop * baseScale);
                if (s.group != null)
                {
                    float fadeIn = Mathf.Clamp01(norm / 0.10f);
                    float fadeOut = Mathf.Clamp01((1f - norm) / 0.18f);
                    s.group.alpha = fadeIn * fadeOut;
                }
                if (s.ringImg != null)
                {
                    float ringScale = Mathf.Lerp(2.05f, 0.82f, norm);
                    s.ringImg.rectTransform.localScale = Vector3.one * ringScale;
                }
            }
        }

        void TickDamageNumbers(float udt, Vector2 cSize)
        {
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);

            for (int i = 0; i < DamagePoolSize; i++)
            {
                ref var s = ref damagePool[i];
                if (!s.active) continue;

                s.elapsed += udt;
                if (s.elapsed >= s.duration)
                {
                    s.active = false;
                    if (s.rt != null) s.rt.gameObject.SetActive(false);
                    continue;
                }

                s.worldPos += s.velocity * udt;
                s.velocity.y -= 2.4f * udt;

                Vector3 sp = cachedCam.WorldToScreenPoint(s.worldPos);
                if (sp.z <= 0.1f)
                {
                    if (s.rt != null) s.rt.localScale = Vector3.zero;
                    continue;
                }

                float norm = Mathf.Clamp01(s.elapsed / Mathf.Max(0.05f, s.duration));
                s.rt.anchoredPosition = new Vector2(
                    (sp.x / sw - 0.5f) * cSize.x,
                    (sp.y / sh - 0.5f) * cSize.y);

                float punch = norm < 0.14f
                    ? Mathf.Lerp(1.38f, 1.0f, norm / 0.14f)
                    : Mathf.Lerp(1.0f, 0.88f, (norm - 0.14f) / 0.86f);
                s.rt.localScale = Vector3.one * (s.baseScale * punch);

                float alpha = norm < 0.65f ? 1f : Mathf.Clamp01((1f - norm) / 0.35f);
                Color c = s.baseColor;
                c.a = alpha;
                s.text.color = c;
            }
        }

        void TickDamageArcs(float udt)
        {
            Vector3 refPos = cachedPlayerTf != null ? cachedPlayerTf.position : cachedCam.transform.position;
            Vector3 camFwd = cachedCam.transform.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude < 0.001f) camFwd = Vector3.forward;
            camFwd.Normalize();

            for (int i = 0; i < DamageArcPoolSize; i++)
            {
                ref var a = ref damageArcPool[i];
                if (!a.active) continue;

                a.elapsed += udt;
                if (a.elapsed >= a.duration)
                {
                    a.active = false;
                    if (a.pivotRt != null) a.pivotRt.gameObject.SetActive(false);
                    continue;
                }

                Vector3 toAttacker = a.attackerWorldPos - refPos;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.001f)
                {
                    float signedAngle = Vector3.SignedAngle(camFwd, toAttacker.normalized, Vector3.up);
                    // UI Z 轴逆时针为正，世界右侧(+angle)对应 UI 顺时针(-angle)
                    a.pivotRt.localRotation = Quaternion.Euler(0f, 0f, -signedAngle);
                }

                float norm = Mathf.Clamp01(a.elapsed / Mathf.Max(0.05f, a.duration));
                float alpha = norm < 0.12f ? (norm / 0.12f) : Mathf.Pow(1f - (norm - 0.12f) / 0.88f, 1.35f);
                a.arcImg.color = new Color(0.96f, 0.22f, 0.14f, alpha * a.intensity * 0.88f);
            }
        }
    }
}
