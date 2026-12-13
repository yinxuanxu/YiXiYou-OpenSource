using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.VFX3A;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Combat
{
    public enum StaffStanceType
    {
        Smash = 0,  // 劈棍势：奔跑蓄势重劈 + 切手「破棍式 / 斩棍式」识破
        Pillar = 1, // 立棍势：撑杆升空避地面横扫 + 切手「风云转」+ 「江海翻」大范围横扫重砸
        Thrust = 2  // 戳棍势：马步端棍超长穿刺「凤穿花」+ 切手「退寸 / 进尺」后撤识破破空长刺
    }

    /// <summary>
    /// 《忆西游》原创 3A 核心动作体系 ——「如意斗意 · 三棍法（劈棍 / 立棍 / 戳棍）+ 大小随心」（双轨动作自动协同，零返工）：
    /// 1. 连续流墨「如意棒篆气尺」（0..300，呈 微澜 → 惊涛 → 破霄 三境渐进，无圆豆设计）；
    /// 2. 双轨动作自动优先级（[DefaultExecutionOrder(120)] 严格晚于 WukongNativeVisual[100]）：
    ///    - 优先轨（未来 V4 黑金猴哥）：检测到 Animator 配有 ChargedSmash / IsChargingRuyi 参数且无旧原生替身时，自动切走 V4 动捕；
    ///    - 原生轨（当前 Wukong_Tier2）：直连 TravelCombat.PlayRuyiSizeShiftStrike，在原生突刺 / 旋扫 / 重砸的精确触击帧触发伤害、破防与 3A 特效；
    /// 3. 金箍棒「大小随心」双模同步实体伸缩：同时缩放待机态与攻击态全部 JinGuBang / Staff 武器挂点，销毁/禁用时严格无损归位。
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class StaffFocusStanceSystem : MonoBehaviour
    {
        public const int MaxFocusOrbs = 3;
        public const float FocusPerOrb = 100f;
        public const float MaxFocus = MaxFocusOrbs * FocusPerOrb;

        public static StaffFocusStanceSystem Instance { get; private set; }
        public static event Action<int> ChargedFocusStrikeReleased;
        public static event Action<Vector3> PerfectDodgeTriggered;
        public static event Action<Vector3> SeeThroughCounterTriggered;
        public static event Action<StaffStanceType> StanceChanged;

        public float FocusValue => focusValue;
        public float SpiritPercent => Mathf.Clamp01(focusValue / MaxFocus);
        /// <summary>当前如意斗意境界（0=潜息, 1=微澜, 2=惊涛, 3=破霄）。</summary>
        public int FocusOrbs => Mathf.Clamp(Mathf.FloorToInt(focusValue / FocusPerOrb), 0, MaxFocusOrbs);
        public float PartialOrb01 => FocusOrbs >= MaxFocusOrbs ? 1f : Mathf.Clamp01((focusValue % FocusPerOrb) / FocusPerOrb);
        public StaffStanceType CurrentStance => currentStance;
        public bool IsCharging => chargingHeavy;
        public bool IsStaffSpinning => isStaffSpinning;
        public bool IsPillarPerching => isPillarPerching || pillarSpinTimer > 0f;
        public float PillarPerchHeight => pillarPerchHeight;
        public float PillarSpinAngleDeg => pillarSpinAngleDeg;
        public bool IsThrustCharging => chargingHeavy && currentStance == StaffStanceType.Thrust;
        public float ThrustLunge01 => Mathf.Clamp01(thrustLungeTimer / 0.34f);
        public bool IsMovementRootedByStance => isPillarPerching || pillarSpinTimer > 0f || (chargingHeavy && currentStance == StaffStanceType.Thrust);
        public bool IsSeeThroughActive => Time.time < seeThroughWindowUntil || Time.time < seeThroughHyperArmorUntil;
        public float SeeThroughRecoil01 => Mathf.Clamp01(seeThroughRecoilTimer / 0.34f);
        public int ChargeTier => currentChargeTier;
        public float ChargeProgress01 => Mathf.Clamp01(chargeHeldSec / 1.45f);
        public float LastCombatActivityTime => lastCombatActivityAt;

        struct StaffScaleEntry
        {
            public Transform transform;
            public Vector3 baseLocalScale;
        }

        static readonly int ShaderIdSpinSpeed = Shader.PropertyToID("_SpinSpeed");
        float focusValue;
        bool chargingHeavy;
        float chargeHeldSec;
        int currentChargeTier;
        float lastCombatActivityAt = -99f;
        float lastPerfectDodgeAt = -99f;
        float perfectDodgeFlashTimer;
        bool wasDashing;
        float hudFadeAlpha;

        // 金箍棒「大小随心」双模同步伸缩（同时覆盖 Wukong Native 与 Wukong Native Attack 两把金箍棒及未来 V4 武器）
        readonly List<StaffScaleEntry> staffEntries = new List<StaffScaleEntry>(4);
        float staffExpandHoldTimer;
        float staffTargetScaleMult = 1f;
        float staffCurrentScaleMult = 1f;
        float nextStaffSearchAt;

        Motor3D motor;
        Damageable playerHealth;
        ManaPool playerMana;
        Animator playerAnimator;
        PlayerStats playerStats;
        TravelCombat travelCombat;
        TravelController travelController;
        WukongNativeVisual nativeVisual;
        Func<DamageInfo, bool> prevHitInterceptor;
        bool hitInterceptorInstalled;
        static readonly Collider[] combatOverlapBuf = new Collider[24];

        // 真·三棍法（劈 / 立 / 戳）与轻击切手变招状态机
        StaffStanceType currentStance = StaffStanceType.Smash;
        int usedStancesMask;
        bool isPillarPerching;
        float pillarPerchHeight;
        float pillarSpinTimer;
        float pillarSpinAngleDeg;
        float pillarEvadeToastUntil = -99f;
        float thrustLungeTimer;
        float thrustFollowupUntil = -99f;
        float pillarFollowupUntil = -99f;
        float suppressDashDodgeUntil = -99f;
        float heavyPressBufferTimer;
        const float HeavyBufferDuration = 0.16f;
        float seeThroughWindowUntil = -99f;
        float seeThroughHyperArmorUntil = -99f;
        float seeThroughCooldownUntil = -99f;
        float skybreakerFollowupUntil = -99f;
        float seeThroughRecoilTimer;
        bool seeThroughTriggeredThisSwing;
        StaffStanceType seeThroughOriginStance = StaffStanceType.Smash;

        // 旋棍「棍花」挡箭与高速攒势状态
        bool isStaffSpinning;
        float staffSpinHitTickTimer;
        float staffSpinWhooshTimer;
        float staffSpinDeflectToastUntil = -99f;
        GameObject staffSpinVfxRoot;
        Transform staffSpinWheelTf;
        Transform staffSpinOuterRingTf;
        Material staffSpinAddMat;
        Material staffSpinSmokeMat;
        Material staffSpinMidMat;
        Material staffSpinSparksMat;
        ParticleSystem staffSpinSparksPs;
        static Texture2D cachedSpinVortexTex;
        Text dodgeBannerText;
        string currentBannerLabel = "识   破";
        bool hasAnimChargedTrigger;
        bool hasAnimFocusTierInt;
        bool hasAnimChargingBool;
        bool hasAnimPerfectDodgeTrigger;
        bool hasAnimParryTrigger;
        bool animParamsChecked;

        // 3A UGUI 「如意棒篆气尺」+「识破」水墨横幅节点缓存（零每帧 GC）
        Canvas rulerCanvas;
        CanvasGroup rulerGroup;
        RectTransform rulerPanelRt;
        Material rulerPaperMat;
        Material rulerGoldMat;
        Image rulerFillImg;
        Text rulerHeaderText;
        Text rulerScaleBadgeText;
        RectTransform rulerSealRt;
        Text rulerSealGlyph;
        readonly Image[] tierPips = new Image[3];
        readonly Image[] stancePillBgs = new Image[3];
        readonly Text[] stancePillTxts = new Text[3];
        CanvasGroup dodgeFlashGroup;
        Material dodgeFlashInkMat;
        float tierBloomTimer;
        int lastDisplayedRealm = -1;
        bool lastDisplayedCharging;
        int lastDisplayedChargeTier = -1;
        StaffStanceType lastDisplayedStance = (StaffStanceType)(-1);

        public bool HasUguiBuilt => rulerCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            ChargedFocusStrikeReleased = null;
            PerfectDodgeTriggered = null;
            SeeThroughCounterTriggered = null;
            StanceChanged = null;
            cachedSpinVortexTex = null;
        }

        void Awake()
        {
            Instance = this;
            motor = GetComponent<Motor3D>();
            playerHealth = GetComponent<Damageable>();
            playerMana = GetComponent<ManaPool>();
            playerStats = GetComponent<PlayerStats>();
            travelCombat = GetComponent<TravelCombat>();
            travelController = GetComponent<TravelController>();
            nativeVisual = GetComponent<WukongNativeVisual>();
            if (!Application.isBatchMode) EnsureRulerUgui();
        }

        void OnEnable()
        {
            Instance = this;
            IronBodyAbility.PerfectParryTriggered += HandleIronBodyParry;
            CombatEventBus.OnEnemyStaggered += HandleEnemyStaggered;
            InstallSeeThroughInterceptor();
        }

        void OnDisable()
        {
            IronBodyAbility.PerfectParryTriggered -= HandleIronBodyParry;
            CombatEventBus.OnEnemyStaggered -= HandleEnemyStaggered;
            UninstallSeeThroughInterceptor();
            StopStaffSpin(immediate: true);
            RestoreAllStaffScalesImmediately();
        }

        void OnDestroy()
        {
            UninstallSeeThroughInterceptor();
            StopStaffSpin(immediate: true);
            CleanupStaffSpinVfx();
            RestoreAllStaffScalesImmediately();
            Ui3ACanvasFactory.SafeDestroyMaterial(ref rulerPaperMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref rulerGoldMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref dodgeFlashInkMat);
            if (Instance == this) Instance = null;
        }

        void InstallSeeThroughInterceptor()
        {
            if (hitInterceptorInstalled || playerHealth == null) return;
            prevHitInterceptor = playerHealth.IncomingHitInterceptor;
            playerHealth.IncomingHitInterceptor = HandleIncomingSeeThroughHit;
            hitInterceptorInstalled = true;
        }

        void UninstallSeeThroughInterceptor()
        {
            if (!hitInterceptorInstalled || playerHealth == null) return;
            if (playerHealth.IncomingHitInterceptor == (Func<DamageInfo, bool>)HandleIncomingSeeThroughHit)
                playerHealth.IncomingHitInterceptor = prevHitInterceptor;
            prevHitInterceptor = null;
            hitInterceptorInstalled = false;
        }

        bool HandleIncomingSeeThroughHit(DamageInfo info)
        {
            // 在切手「破棍式 / 退寸」识破窗内接住敌方攻击 → 瞬间完整免疫此次伤害并引爆识破反制！
            if (Time.time < seeThroughWindowUntil)
            {
                if (!seeThroughTriggeredThisSwing)
                    TriggerSeeThroughSuccess(info.source != null ? info.source.transform : null, info.hitPoint);
                return true;
            }
            if (Time.time < seeThroughHyperArmorUntil)
                return true;

            // 立棍撑杆凌空踞顶（高度 >= 0.95m）或「风云转」腾空期间 → 自动避开地面横扫与低位震地波！
            if ((isPillarPerching || pillarSpinTimer > 0f) && pillarPerchHeight >= 0.95f)
            {
                bool isLowSweep = info.hitPoint.y <= transform.position.y + 1.55f;
                if (isLowSweep)
                {
                    AddFocus(20f, silent: true);
                    Vfx.RingBurst(transform.position + Vector3.up * 0.25f, 0.2f, 2.2f, new Color(1f, 0.86f, 0.36f, 0.72f), 0.24f, true);
                    GamepadHapticsDirector.PulsePerfectDodge();
                    NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.34f, 1.52f);
                    if (Time.time >= pillarEvadeToastUntil)
                    {
                        pillarEvadeToastUntil = Time.time + 1.15f;
                        ShowCenterCombatBanner("立 棍 · 避 扫", new Color(0.98f, 0.84f, 0.36f, 0.92f), 0.90f);
                    }
                    return true;
                }
                // 高空远程/重击把猴哥从立棍上击落
                ExitPillarPerchImmediately();
            }

            // 棍花高速旋棍期间若被流弹或远程伤害擦中，额外做一层保底弹飞减免
            if (isStaffSpinning && info.source != null && Vector3.Distance(transform.position, info.source.transform.position) > 3.6f)
            {
                AddFocus(22f, silent: true);
                Vfx.HitSpark(transform.position + Vector3.up * 1.15f + transform.forward * 0.7f, new Color(1f, 0.85f, 0.32f, 1f), 8, 4.6f);
                GamepadHapticsDirector.PulseDeflect();
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RockSolid_Clang", 0.42f, 1.32f);
                return true;
            }
            return prevHitInterceptor != null && prevHitInterceptor(info);
        }

        void EnsureRulerUgui()
        {
            if (rulerCanvas != null) return;
            rulerCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_RuyiRulerCanvas",
                Ui3ACanvasFactory.SortHudBase + 12, interactive: false, out _);

            // V3.1 极简无黑框「如意棒篆气尺」（精准居中对齐右下四神通+法宝正上方 y=224，留足 20px 呼吸距 + 0.38 亮景柔晕）
            rulerPanelRt = Ui3ACanvasFactory.CreateRect(rulerCanvas.transform, "RuyiQiRuler",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-56f, 224f), new Vector2(410f, 68f));
            rulerGroup = rulerPanelRt.gameObject.AddComponent<CanvasGroup>();
            rulerGroup.alpha = 0f;
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(rulerPanelRt, "RulerReadabilityHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(510f, 128f), maxAlpha: 0.38f);

            rulerSealRt = Ui3ACanvasFactory.CreateV3TinySeal(rulerPanelRt, "RealmSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -2f), 22f, "息", out rulerSealGlyph);

            rulerHeaderText = Ui3ACanvasFactory.CreateText(rulerPanelRt, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, 0f), new Vector2(-108f, 24f), "如意斗意 · 潜息", Ui3ACanvasFactory.SerifBoldFont, 18,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            rulerScaleBadgeText = Ui3ACanvasFactory.CreateText(rulerPanelRt, "ScaleBadge",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(78f, 24f), "1.00×", Ui3ACanvasFactory.SansMediumFont, 17,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight);

            // 超细 3.5px 净白蓄势轨道 + 3 枚菱形档位刻度点
            var barTrack = Ui3ACanvasFactory.CreateRect(rulerPanelRt, "RulerTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(0f, 4f));
            Ui3ACanvasFactory.CreateImage(barTrack, "TrackBg",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(1f, 1f, 1f, 0.22f));

            rulerFillImg = Ui3ACanvasFactory.CreateImage(barTrack, "GoldFill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Ui3ACanvasFactory.PureWhite, Ui3ACanvasFactory.WhiteSprite, null);
            rulerFillImg.type = Image.Type.Filled;
            rulerFillImg.fillMethod = Image.FillMethod.Horizontal;
            rulerFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            rulerFillImg.fillAmount = 0f;

            float[] pipAnchors = { 0.333f, 0.667f, 0.99f };
            for (int i = 0; i < 3; i++)
            {
                tierPips[i] = Ui3ACanvasFactory.CreateImage(barTrack, "TierPip_" + i,
                    new Vector2(pipAnchors[i], 0.5f), new Vector2(pipAnchors[i], 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(8f, 8f), new Color(1f, 1f, 1f, 0.55f));
                tierPips[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            Ui3ACanvasFactory.CreateText(rulerPanelRt, "TierScaleLabels",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(108f, 2f), new Vector2(-108f, 18f),
                "1.32×             1.82×             2.40×", Ui3ACanvasFactory.SansMediumFont, 12,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight, addShadow: true);

            // 极简三棍势朱砂小印（劈 / 立 / 戳，间距拉宽 6px：26→32px，与右侧倍率文字零重叠）
            string[] stanceGlyphs = { "劈", "立", "戳" };
            for (int i = 0; i < 3; i++)
            {
                var bg = Ui3ACanvasFactory.CreateImage(rulerPanelRt, "StancePill_" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(i * 32f, 0f), new Vector2(26f, 22f), new Color(0.05f, 0.065f, 0.085f, 0.84f));
                Ui3ACanvasFactory.CreateBorderFrame(bg.transform, new Color(0.92f, 0.78f, 0.46f, 0.56f), 1f);
                var txt = Ui3ACanvasFactory.CreateText(bg.transform, "G",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, stanceGlyphs[i],
                    Ui3ACanvasFactory.SerifBoldFont, 13, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: true);
                stancePillBgs[i] = bg;
                stancePillTxts[i] = txt;
            }

            // 完美闪避「识破」水墨金字横幅
            var dodgeRt = Ui3ACanvasFactory.CreateRect(rulerCanvas.transform, "PerfectDodgeBanner",
                new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(280f, 76f));
            dodgeFlashGroup = dodgeRt.gameObject.AddComponent<CanvasGroup>();
            dodgeFlashGroup.alpha = 0f;
            dodgeFlashInkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.018f, 0.026f, 0.032f, 0.78f),
                new Color(0.98f, 0.84f, 0.42f, 0.90f), 1f);
            Ui3ACanvasFactory.CreateImage(dodgeRt, "InkSplash",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.BrushEdgeSprite, dodgeFlashInkMat);
            dodgeBannerText = Ui3ACanvasFactory.CreateText(dodgeRt, "ShiPoTxt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "识   破", InkGoldUI.BrushFont, 44, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);
        }

        /// <summary>供普攻命中或其他战斗事件注入如意斗意。</summary>
        public void AddFocus(float amount, bool silent = false)
        {
            if (amount <= 0f) return;
            float chargeBonus = 1f + SpellTalentCatalog.Rank(SpellTalentId.RuyiCharge) * 0.22f;
            int prevRealm = FocusOrbs;
            focusValue = Mathf.Clamp(focusValue + amount * chargeBonus, 0f, MaxFocus);
            lastCombatActivityAt = Time.time;
            HudImmersionCoordinator.NotifyCombatActivity();

            if (!silent && FocusOrbs > prevRealm)
            {
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.32f, 1.16f + FocusOrbs * 0.08f);
            }
        }

        public void NotifyCombatActivity()
        {
            lastCombatActivityAt = Time.time;
        }

        /// <summary>供 F7 调试台一键充盈如意斗意至「破霄」满境，测试大小随心擎天如意击。</summary>
        public void DebugGrantFullFocus()
        {
            focusValue = MaxFocus;
            lastCombatActivityAt = Time.time;
            Toast.Show("如意斗意已满（破霄境）· 长按鼠标右键可施展「擎天如意击」！", 2.2f);
        }

        /// <summary>供 F7 调试台一键演示识破子弹时间与暗墨留影。</summary>
        public void DebugTriggerPerfectDodge()
        {
            TriggerPerfectDodge(transform.position);
        }

        void HandleIronBodyParry(Vector3 parryPos)
        {
            AddFocus(100f);
            lastCombatActivityAt = Time.time;
        }

        void HandleEnemyStaggered(string monsterId, Vector3 pos, string reason)
        {
            AddFocus(45f, silent: true);
            lastCombatActivityAt = Time.time;
        }

        void CacheAnimatorParamsIfNeeded()
        {
            if (animParamsChecked && hasAnimChargedTrigger) return;
            if (travelCombat == null) travelCombat = GetComponent<TravelCombat>();
            if (nativeVisual == null) nativeVisual = GetComponent<WukongNativeVisual>();
            // 优先扫描已激活子物体里带 ChargedSmash 参数的 V4 Animator（防止热插拔前先缓存到旧基线 Animator 导致误回落 Track 2！）
            Animator picked = null;
            var anims = GetComponentsInChildren<Animator>(false);
            for (int a = 0; a < anims.Length; a++)
            {
                var cand = anims[a];
                if (cand == null || cand.runtimeAnimatorController == null) continue;
                if (picked == null) picked = cand;
                var cps = cand.parameters;
                for (int pi = 0; pi < cps.Length; pi++)
                {
                    if (cps[pi].name == "ChargedSmash" && cps[pi].type == AnimatorControllerParameterType.Trigger)
                    {
                        picked = cand;
                        break;
                    }
                }
                if (picked == cand && cand != anims[0]) break;
            }
            playerAnimator = picked ?? GetComponentInChildren<Animator>();
            if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;
            animParamsChecked = true;
            hasAnimChargedTrigger = false;
            hasAnimFocusTierInt = false;
            hasAnimChargingBool = false;
            hasAnimPerfectDodgeTrigger = false;
            hasAnimParryTrigger = false;
            var ps = playerAnimator.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name == "ChargedSmash" && ps[i].type == AnimatorControllerParameterType.Trigger)
                    hasAnimChargedTrigger = true;
                else if (ps[i].name == "FocusTier" && ps[i].type == AnimatorControllerParameterType.Int)
                    hasAnimFocusTierInt = true;
                else if (ps[i].name == "IsChargingRuyi" && ps[i].type == AnimatorControllerParameterType.Bool)
                    hasAnimChargingBool = true;
                else if (ps[i].name == "PerfectDodge" && ps[i].type == AnimatorControllerParameterType.Trigger)
                    hasAnimPerfectDodgeTrigger = true;
                else if (ps[i].name == "ParryTrigger" && ps[i].type == AnimatorControllerParameterType.Trigger)
                    hasAnimParryTrigger = true;
            }
        }

        void RefreshStaffTransformsIfNeeded()
        {
            // 剔除已销毁节点
            for (int i = staffEntries.Count - 1; i >= 0; i--)
                if (staffEntries[i].transform == null) staffEntries.RemoveAt(i);

            if (staffEntries.Count >= 2 || Time.unscaledTime < nextStaffSearchAt) return;
            nextStaffSearchAt = Time.unscaledTime + 1.2f;

            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr == transform) continue;
                string lower = tr.name.ToLowerInvariant();
                bool isStaffName = lower == "jingubang" || lower.Contains("jingubang")
                                || lower.Contains("staff") || lower.Contains("cudgel")
                                || lower.Contains("ruyi") || lower.Contains("weapon");
                if (!isStaffName) continue;
                if (tr.GetComponentInChildren<Renderer>(true) == null) continue;

                // 避免同时收录父节点与子 Shaft 造成重复叠乘缩放
                bool duplicateOrChild = false;
                for (int k = 0; k < staffEntries.Count; k++)
                {
                    var existing = staffEntries[k].transform;
                    if (existing == tr || tr.IsChildOf(existing) || existing.IsChildOf(tr))
                    {
                        duplicateOrChild = true;
                        break;
                    }
                }
                if (duplicateOrChild) continue;

                staffEntries.Add(new StaffScaleEntry
                {
                    transform = tr,
                    baseLocalScale = tr.localScale
                });
            }
        }

        void RestoreAllStaffScalesImmediately()
        {
            staffExpandHoldTimer = 0f;
            staffTargetScaleMult = 1f;
            staffCurrentScaleMult = 1f;
            for (int i = 0; i < staffEntries.Count; i++)
            {
                if (staffEntries[i].transform != null)
                    staffEntries[i].transform.localScale = staffEntries[i].baseLocalScale;
            }
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (perfectDodgeFlashTimer > 0f)
                perfectDodgeFlashTimer = Mathf.Max(0f, perfectDodgeFlashTimer - udt);
            if (seeThroughRecoilTimer > 0f)
                seeThroughRecoilTimer = Mathf.Max(0f, seeThroughRecoilTimer - udt);
            if (thrustLungeTimer > 0f)
                thrustLungeTimer = Mathf.Max(0f, thrustLungeTimer - Time.deltaTime);
            if (pillarSpinTimer > 0f)
            {
                pillarSpinTimer = Mathf.Max(0f, pillarSpinTimer - Time.deltaTime);
                pillarSpinAngleDeg = (pillarSpinAngleDeg + 1080f * Time.deltaTime) % 360f;
            }

            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
            {
                chargingHeavy = false;
                chargeHeldSec = 0f;
                heavyPressBufferTimer = 0f;
                ExitPillarPerchImmediately();
                StopStaffSpin(immediate: true);
                if (hasAnimChargingBool && playerAnimator != null) playerAnimator.SetBool("IsChargingRuyi", false);
                return;
            }

            if (CloudSomersaultController.Instance != null && CloudSomersaultController.Instance.IsFlying)
            {
                chargingHeavy = false;
                chargeHeldSec = 0f;
                heavyPressBufferTimer = 0f;
                ExitPillarPerchImmediately();
                StopStaffSpin(immediate: true);
                if (hasAnimChargingBool && playerAnimator != null) playerAnimator.SetBool("IsChargingRuyi", false);
                return;
            }

            CacheAnimatorParamsIfNeeded();
            TickStanceSwitchInput();
            TickPerfectDodgeDetection();
            TickExecutionFinisherInput();
            TickStaffSpinInput();
            if (!isStaffSpinning)
                TickChargedHeavyStance();
            else
            {
                chargingHeavy = false;
                chargeHeldSec = 0f;
                ExitPillarPerchImmediately();
            }

            // 平滑更新立棍凌空高度（撑杆蓄力 1.55→2.15→2.70m，风云转 1.15m，落地干脆归零）
            float targetPerchH = 0f;
            if (isPillarPerching)
                targetPerchH = currentChargeTier >= 3 ? 2.70f : (currentChargeTier == 2 ? 2.15f : 1.55f);
            else if (pillarSpinTimer > 0f)
                targetPerchH = 1.15f;
            float perchSpd = targetPerchH > pillarPerchHeight ? 11.5f : 16.0f;
            pillarPerchHeight = Mathf.Lerp(pillarPerchHeight, targetPerchH, 1f - Mathf.Exp(-perchSpd * Time.deltaTime));
            if (targetPerchH <= 0.001f && pillarPerchHeight < 0.015f)
                pillarPerchHeight = 0f;

            if (hasAnimChargingBool && playerAnimator != null)
                playerAnimator.SetBool("IsChargingRuyi", chargingHeavy);

            bool inCombat = (Time.time - lastCombatActivityAt) < 4.5f || chargingHeavy || isStaffSpinning || isPillarPerching || focusValue > 20f;
            hudFadeAlpha = Mathf.MoveTowards(hudFadeAlpha, inCombat ? 1f : 0f, udt * (inCombat ? 5.5f : 1.4f));
            if (tierBloomTimer > 0f) tierBloomTimer = Mathf.Max(0f, tierBloomTimer - udt);
            UpdateRulerUgui();
        }

        void UpdateRulerUgui()
        {
            if (rulerCanvas == null) return;
            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen;
            if (rulerCanvas.enabled == hide) rulerCanvas.enabled = !hide;
            if (hide) return;

            float syncedAlpha = Mathf.Max(hudFadeAlpha,
                HudImmersionCoordinator.GetCombatHudAlpha(playerHealth, null, chargingHeavy || FocusOrbs > 0) * (FocusOrbs > 0 || chargingHeavy ? 1f : 0.65f));
            if (rulerGroup != null) rulerGroup.alpha = syncedAlpha;

            int realm = FocusOrbs;
            int activeTier = chargingHeavy ? Mathf.Max(1, currentChargeTier) : realm;
            if (rulerFillImg != null) rulerFillImg.fillAmount = SpiritPercent;

            float chargeIntensity = chargingHeavy
                ? Mathf.Clamp01(0.45f + activeTier * 0.20f)
                : (realm >= 3 ? 0.85f : realm * 0.25f);
            Ui3ACanvasFactory.SetGoldCharge(rulerGoldMat, chargeIntensity);
            if (rulerGoldMat != null)
            {
                Color tint = activeTier >= 3
                    ? new Color(1.0f, 0.82f, 0.28f, 1f)
                    : (activeTier == 2 ? new Color(0.92f, 0.72f, 0.30f, 1f) : new Color(0.56f, 0.78f, 0.74f, 1f));
                rulerGoldMat.color = tint;
            }

            // 点亮档位刻度与蓄力微震
            for (int i = 0; i < 3; i++)
            {
                if (tierPips[i] == null) continue;
                bool lit = activeTier > i;
                tierPips[i].color = lit ? new Color(1.0f, 0.90f, 0.48f, 1f) : new Color(0.65f, 0.62f, 0.54f, 0.36f);
            }

            if (rulerPanelRt != null)
            {
                float shakeAmp = chargingHeavy ? (1.2f + activeTier * 1.1f) : (tierBloomTimer > 0f ? tierBloomTimer * 5f : 0f);
                if (shakeAmp > 0.05f)
                {
                    float sx = Mathf.Sin(Time.unscaledTime * 54f) * shakeAmp;
                    float sy = Mathf.Cos(Time.unscaledTime * 61f) * shakeAmp * 0.7f;
                    rulerPanelRt.anchoredPosition = new Vector2(-56f + sx, 224f + sy);
                }
                else
                {
                    rulerPanelRt.anchoredPosition = new Vector2(-56f, 224f);
                }
            }

            if (rulerSealRt != null)
            {
                float sealScale = 1f + Mathf.Clamp01(tierBloomTimer * 2.4f) * 0.28f;
                rulerSealRt.localScale = new Vector3(sealScale, sealScale, 1f);
            }

            if (realm != lastDisplayedRealm || chargingHeavy != lastDisplayedCharging || currentChargeTier != lastDisplayedChargeTier || currentStance != lastDisplayedStance)
            {
                if (activeTier > Mathf.Max(lastDisplayedRealm, lastDisplayedChargeTier))
                    tierBloomTimer = 0.36f;
                lastDisplayedRealm = realm;
                lastDisplayedCharging = chargingHeavy;
                lastDisplayedChargeTier = currentChargeTier;
                lastDisplayedStance = currentStance;

                string stanceName = GetStanceName(currentStance);
                if (rulerHeaderText != null)
                {
                    rulerHeaderText.text = chargingHeavy
                        ? (stanceName + "蓄势 · " + GetRealmName(activeTier))
                        : (stanceName + " · " + GetRealmName(realm));
                }
                if (rulerScaleBadgeText != null)
                {
                    rulerScaleBadgeText.text = activeTier >= 3 ? "2.40×" : (activeTier == 2 ? "1.82×" : (activeTier == 1 ? "1.32×" : "1.00×"));
                }
                if (rulerSealGlyph != null)
                {
                    rulerSealGlyph.text = activeTier >= 3 ? "霄" : (activeTier == 2 ? "涛" : (activeTier == 1 ? "澜" : GetStanceShortGlyph(currentStance)));
                }
                for (int i = 0; i < 3; i++)
                {
                    bool active = (int)currentStance == i;
                    if (stancePillBgs[i] != null)
                        stancePillBgs[i].color = active ? new Color(0.76f, 0.20f, 0.12f, 0.96f) : new Color(0.05f, 0.07f, 0.09f, 0.72f);
                    if (stancePillTxts[i] != null)
                        stancePillTxts[i].color = active ? Ui3ACanvasFactory.GoldBright : new Color(0.82f, 0.80f, 0.74f, 0.88f);
                }
            }

            if (dodgeFlashGroup != null)
            {
                if (perfectDodgeFlashTimer > 0.02f)
                {
                    float a = Mathf.Clamp01(perfectDodgeFlashTimer / 0.45f) * Mathf.Clamp01((1.15f - perfectDodgeFlashTimer) / 0.12f);
                    dodgeFlashGroup.alpha = a;
                    Ui3ACanvasFactory.SetInkProgress(dodgeFlashInkMat, a);
                }
                else if (dodgeFlashGroup.alpha > 0.001f)
                {
                    dodgeFlashGroup.alpha = 0f;
                }
            }
        }

        void LateUpdate()
        {
            // 在 WukongNativeVisual.LateUpdate [100] 之后执行 [120]，同时对两套骨骼上的 JinGuBang 应用大小随心缩放
            float dt = Time.deltaTime > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
            TickStaffSizeShifting(dt);
        }

        void TickStaffSizeShifting(float dt)
        {
            RefreshStaffTransformsIfNeeded();
            if (staffEntries.Count == 0) return;

            float desiredTarget = 1f;
            var v4ScaleAd = Zaomeng.Player.WukongV4RuntimeAdapter.Instance;
            bool v4RuyiActive = v4ScaleAd != null && v4ScaleAd.IsUsingV4Hero && v4ScaleAd.IsInActiveRuyiStrike;

            if (v4RuyiActive)
            {
                // V16 绝不地面横撑 2.40x 爆出画面！地面撑杆 (nt <= 0.12) 保持 1.0x，
                // 随大圣腾空跃起 (nt = 0.12..0.32) 暴涨至 2.40x 擎天巨棍，砸地后 (0.72..0.88) 丝滑缩回！
                float rnt = v4ScaleAd.CurrentRuyiNormalizedTime;
                if (rnt <= 0.12f)
                    desiredTarget = 1f;
                else if (rnt < 0.32f)
                    desiredTarget = Mathf.Lerp(1f, staffTargetScaleMult, Mathf.SmoothStep(0f, 1f, (rnt - 0.12f) / 0.20f));
                else if (rnt <= 0.72f)
                    desiredTarget = staffTargetScaleMult;
                else if (rnt < 0.88f)
                    desiredTarget = Mathf.Lerp(staffTargetScaleMult, 1f, Mathf.SmoothStep(0f, 1f, (rnt - 0.72f) / 0.16f));
                else
                    desiredTarget = 1f;
                if (staffExpandHoldTimer > 0f)
                    staffExpandHoldTimer = Mathf.Max(0f, staffExpandHoldTimer - dt);
            }
            else if (staffExpandHoldTimer > 0f)
            {
                staffExpandHoldTimer = Mathf.Max(0f, staffExpandHoldTimer - dt);
                if (staffExpandHoldTimer <= 0f && !chargingHeavy)
                    staffTargetScaleMult = 1f;
                desiredTarget = staffTargetScaleMult;
            }
            else if (chargingHeavy)
            {
                bool isV4Hero = v4ScaleAd != null && v4ScaleAd.IsUsingV4Hero;
                float chargeBoost = isV4Hero
                    ? (currentChargeTier >= 3 ? 1.20f : (currentChargeTier == 2 ? 1.13f : 1.06f))
                    : (currentChargeTier >= 3 ? 2.15f : (currentChargeTier == 2 ? 1.62f : (currentChargeTier == 1 ? 1.24f : 1.08f)));
                staffTargetScaleMult = chargeBoost;
                desiredTarget = chargeBoost;
            }
            else
            {
                staffTargetScaleMult = 1f;
                desiredTarget = 1f;
            }

            float speed = desiredTarget > staffCurrentScaleMult ? 14.0f : 9.0f;
            staffCurrentScaleMult = Mathf.Lerp(staffCurrentScaleMult, desiredTarget, 1f - Mathf.Exp(-speed * dt));

            bool atRest = Mathf.Abs(staffCurrentScaleMult - 1f) < 0.004f && desiredTarget <= 1.001f;
            if (atRest) staffCurrentScaleMult = 1f;

            float girth = 1f + (staffCurrentScaleMult - 1f) * 0.42f;
            for (int i = 0; i < staffEntries.Count; i++)
            {
                var entry = staffEntries[i];
                if (entry.transform == null) continue;
                if (atRest)
                {
                    entry.transform.localScale = entry.baseLocalScale;
                }
                else
                {
                    entry.transform.localScale = new Vector3(
                        entry.baseLocalScale.x * girth,
                        entry.baseLocalScale.y * staffCurrentScaleMult,
                        entry.baseLocalScale.z * girth);
                }
            }
        }

        void TickExecutionFinisherInput()
        {
            bool execDown = Input.GetKeyDown(KeyCode.G)
                         || (!InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKeyDown(KeyCode.JoystickButton3));
            if (!execDown) return;
            var list = MythEnemyBase.ActiveEnemies;
            MythEnemyBase best = null;
            float bestDist = 4.8f;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.IsDead || !e.IsStaggered || (!e.IsBoss && !e.IsMiniBoss)) continue;
                float d = Vector3.Distance(transform.position, e.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }
            if (best == null) return;

            int execRank = SpellTalentCatalog.Rank(SpellTalentId.RuyiExecBonus);
            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * (1f + execRank * 0.20f);
            staffTargetScaleMult = 2.10f;
            staffExpandHoldTimer = 0.65f;

            // 双轨动作协同：优先驱动原生重砸动作，并在棒头砸落的精确冲击帧结算破甲处决！
            bool drivenByNative = travelCombat != null && !ShouldUseV4AnimatorTrack()
                && travelCombat.PlayRuyiSizeShiftStrike(3, () =>
                {
                    if (best != null && !best.IsDead && best.TryExecuteFinisher(gameObject, baseAtk))
                    {
                        AddFocus(100f);
                        if (execRank > 0 && playerHealth != null && playerHealth.IsAlive)
                            playerHealth.Heal(execRank * 25f);
                    }
                });

            if (!drivenByNative)
            {
                if (hasAnimChargedTrigger && playerAnimator != null)
                    playerAnimator.SetTrigger("ChargedSmash");
                if (best.TryExecuteFinisher(gameObject, baseAtk))
                {
                    AddFocus(100f);
                    if (execRank > 0 && playerHealth != null && playerHealth.IsAlive)
                        playerHealth.Heal(execRank * 25f);
                }
            }
        }

        bool ShouldUseV4AnimatorTrack()
        {
            // 若未来 V4 黑金猴哥启用了专属 ChargedSmash 动画参数且不再依赖旧 WukongNativeVisual，则自动切换 V4 轨
            bool hasNativeRig = nativeVisual != null && nativeVisual.isActiveAndEnabled && nativeVisual.HasHeavySmash;
            if (!hasNativeRig && !hasAnimChargedTrigger)
                CacheAnimatorParamsIfNeeded();
            return hasAnimChargedTrigger && !hasNativeRig;
        }

        void TickPerfectDodgeDetection()
        {
            if (motor == null) return;
            bool dashingNow = motor.IsDashing;
            if (dashingNow && !wasDashing && Time.time >= suppressDashDodgeUntil)
            {
                lastCombatActivityAt = Time.time;
                if (Time.time - lastPerfectDodgeAt >= 2.2f && IsThreateningEnemyClose(4.8f))
                    TriggerPerfectDodge(transform.position);
            }
            wasDashing = dashingNow;
        }

        // =========================================================================
        // 三棍势无缝切换（F1 劈棍 / F2 立棍 / F3 戳棍 / N 轮切 / 手柄十字键 ←↑→）
        // =========================================================================
        void TickStanceSwitchInput()
        {
            StaffStanceType? desired = null;
            if (Input.GetKeyDown(KeyCode.F1)) desired = StaffStanceType.Smash;
            else if (Input.GetKeyDown(KeyCode.F2)) desired = StaffStanceType.Pillar;
            else if (Input.GetKeyDown(KeyCode.F3)) desired = StaffStanceType.Thrust;
            else if (Input.GetKeyDown(KeyCode.N))
                desired = (StaffStanceType)(((int)currentStance + 1) % 3);
            else
            {
                int padChoice = InputPromptAdapter.GetGamepadStanceChoice();
                if (padChoice >= 0 && padChoice <= 2)
                    desired = (StaffStanceType)padChoice;
            }

            if (desired.HasValue)
                SetStance(desired.Value);
        }

        public void SetStance(StaffStanceType next)
        {
            if (currentStance == next) return;
            if (chargingHeavy)
            {
                chargingHeavy = false;
                chargeHeldSec = 0f;
                currentChargeTier = 0;
            }
            ExitPillarPerchImmediately();
            currentStance = next;
            lastCombatActivityAt = Time.time;
            tierBloomTimer = 0.28f;
            Sfx.UiTabTurn();
            GamepadHapticsDirector.PulseStanceSwitch();
            StanceChanged?.Invoke(next);

            string hint = next == StaffStanceType.Smash
                ? "切换【劈棍势】 · 奔跑蓄势重劈 / 切手「破棍识破」"
                : (next == StaffStanceType.Pillar
                    ? "切换【立棍势】 · 长按撑杆凌空避扫 / 切手「风云转 · 江海翻」"
                    : "切换【戳棍势】 · 破空超长穿刺「凤穿花」/ 切手「退寸 · 进尺」");
            Toast.Show(hint, 1.45f);
        }

        void ExitPillarPerchImmediately()
        {
            isPillarPerching = false;
            pillarSpinTimer = 0f;
        }

        void RecordStanceExecuted(StaffStanceType stanceUsed)
        {
            usedStancesMask |= (1 << (int)stanceUsed);
            if ((usedStancesMask & 7) == 7)
            {
                AchievementTracker.UnlockCombatMastery(
                    AchievementTracker.AchThreeStancesMaster,
                    "三势通神",
                    "于实战中融会贯通劈棍、立棍、戳棍三种棍势绝技",
                    80,
                    isGrand: false);
            }
        }

        bool IsThreateningEnemyClose(float maxDist)
        {
            Vector3 p = transform.position;
            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || !e.IsEngaged || e.IsStaggered) continue;
                if (Vector3.Distance(p, e.transform.position) <= maxDist)
                    return true;
            }
            int hitCount = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.9f, maxDist, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var e = col.GetComponentInParent<TravelEnemyAI>();
                if (e == null || e.Health == null || !e.Health.IsAlive) continue;
                return true;
            }
            return false;
        }

        /// <summary>检测周围 5.8m 内是否有敌方正处于攻击前摇 / 危字预警 / 冲锋扑击态（用于切手「识破 · 破棍式」即时判成）。</summary>
        bool TryFindTelegraphingAttacker(float maxDist, out Transform attackerTf, out Vector3 clashPoint)
        {
            attackerTf = null;
            clashPoint = transform.position + transform.forward * 1.4f + Vector3.up * 1.2f;
            Vector3 p = transform.position;
            float bestDist = maxDist;

            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || !e.IsEngaged || e.IsStaggered) continue;
                float d = Vector3.Distance(p, e.transform.position);
                if (d > bestDist) continue;
                if (e.IsTelegraphing || d <= 3.6f)
                {
                    bestDist = d;
                    attackerTf = e.transform;
                    clashPoint = Vector3.Lerp(p, e.transform.position, 0.55f) + Vector3.up * 1.25f;
                }
            }

            int hitCount = Physics.OverlapSphereNonAlloc(p + Vector3.up * 1.0f, maxDist, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var te = col.GetComponentInParent<TravelEnemyAI>();
                if (te != null && te.Health != null && te.Health.IsAlive)
                {
                    var st = te.Current;
                    bool menacing = st == TravelEnemyAI.State.Windup
                                 || st == TravelEnemyAI.State.AttackStrike
                                 || st == TravelEnemyAI.State.CastWindup
                                 || st == TravelEnemyAI.State.DiveCharge
                                 || st == TravelEnemyAI.State.DiveStrike;
                    if (menacing)
                    {
                        float d = Vector3.Distance(p, te.transform.position);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            attackerTf = te.transform;
                            clashPoint = Vector3.Lerp(p, te.transform.position, 0.55f) + Vector3.up * 1.2f;
                        }
                    }
                    continue;
                }
                var oldAi = col.GetComponentInParent<EnemyAI>();
                if (oldAi != null && oldAi.Health != null && oldAi.Health.IsAlive && oldAi.State == EnemyState.Windup)
                {
                    float d = Vector3.Distance(p, oldAi.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        attackerTf = oldAi.transform;
                        clashPoint = Vector3.Lerp(p, oldAi.transform.position, 0.55f) + Vector3.up * 1.2f;
                    }
                }
            }

            return attackerTf != null;
        }

        void ShowCenterCombatBanner(string label, Color edgeColor, float duration = 1.15f)
        {
            currentBannerLabel = label;
            perfectDodgeFlashTimer = duration;
            if (dodgeBannerText != null) dodgeBannerText.text = label;
            if (dodgeFlashInkMat != null) dodgeFlashInkMat.SetColor("_EdgeColor", edgeColor);
        }

        void TriggerPerfectDodge(Vector3 dodgeOrigin)
        {
            lastPerfectDodgeAt = Time.time;
            lastCombatActivityAt = Time.time;
            ShowCenterCombatBanner("识   破", new Color(0.98f, 0.84f, 0.42f, 0.90f), 1.15f);

            int dodgeRank = SpellTalentCatalog.Rank(SpellTalentId.RuyiDodge);
            AddFocus(85f + dodgeRank * 25f, silent: true);
            if (dodgeRank > 0 && playerMana != null)
                playerMana.Restore(dodgeRank * 10f);
            CombatFeelJuice.TriggerPerfectDodgeSlowmo();
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.52f, 1.38f);
            SpawnDarkInkPhantom(dodgeOrigin, transform.rotation);

            if (hasAnimPerfectDodgeTrigger && playerAnimator != null)
                playerAnimator.SetTrigger("PerfectDodge");

            PerfectDodgeTriggered?.Invoke(dodgeOrigin);
            Toast.Show("识破 · 缩地留影（如意斗意急涌）", 1.35f);
        }

        void SpawnDarkInkPhantom(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("VFX3A_PerfectDodgeInkPhantom");
            go.transform.position = pos;
            go.transform.rotation = rot;

            var anim = go.AddComponent<InkPhantomFade>();
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pm = ps.main;
            pm.loop = false;
            pm.playOnAwake = false;
            pm.duration = 0.55f;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.56f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 1.15f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            pm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.08f, 0.08f, 0.09f, 0.72f),
                new Color(0.72f, 0.58f, 0.28f, 0.36f));
            var pem = ps.emission; pem.enabled = false;
            var psh = ps.shape;
            psh.shapeType = ParticleSystemShapeType.Box;
            psh.scale = new Vector3(0.45f, 1.55f, 0.35f);
            psh.position = new Vector3(0f, 0.92f, 0f);
            var pcol = ps.colorOverLifetime;
            pcol.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.10f, 0.10f, 0.11f), 0f), new GradientColorKey(new Color(0.35f, 0.32f, 0.28f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            pcol.color = g;

            // V13 FIX (Companion Perfect-Dodge Bug): Use proper textured URP transparent particle material at Queue 3016 (NEVER untextured Queue 2000 square cards!)
            var pr = go.GetComponent<ParticleSystemRenderer>();
            var m = RuntimeMaterials.CreateUrpParticleMaterial(Color.white, additive: false, tex: Vfx3AEffectsRuntime.GetOrBuildLuminousCumulusTexture());
            m.renderQueue = 3016;
            pr.sharedMaterial = m;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.matToDestroy = m;
            ps.Emit(18);
            Destroy(go, 0.85f);
        }

        void TickChargedHeavyStance()
        {
            bool heavyDown = Input.GetMouseButtonDown(1) || InputPromptAdapter.GetGamepadHeavyDown();
            bool heavyHeld = Input.GetMouseButton(1) || InputPromptAdapter.GetGamepadHeavyHeld();
            bool heavyUp = Input.GetMouseButtonUp(1) || InputPromptAdapter.GetGamepadHeavyUp();

            if (heavyDown) heavyPressBufferTimer = HeavyBufferDuration;
            else if (heavyPressBufferTimer > 0f) heavyPressBufferTimer = Mathf.Max(0f, heavyPressBufferTimer - Time.unscaledDeltaTime);

            bool dodgeBusy = travelController != null && (travelController.IsDodging || travelController.IsVaulting);

            if (heavyPressBufferTimer > 0f && !dodgeBusy && !chargingHeavy)
            {
                // 优先 1：切手识破 / 变招派生二段窗（斩棍式 / 江海翻 / 进尺穿心）
                if (Time.time < skybreakerFollowupUntil && focusValue >= 65f)
                {
                    heavyPressBufferTimer = 0f;
                    skybreakerFollowupUntil = -99f;
                    BeginSkybreakerFollowupStrike();
                    return;
                }
                if (Time.time < pillarFollowupUntil && focusValue >= 55f)
                {
                    heavyPressBufferTimer = 0f;
                    pillarFollowupUntil = -99f;
                    BeginPillarSweepSlamStrike(Mathf.Max(2, FocusOrbs));
                    return;
                }
                if (Time.time < thrustFollowupUntil && focusValue >= 55f)
                {
                    heavyPressBufferTimer = 0f;
                    thrustFollowupUntil = -99f;
                    BeginThrustPiercingStrike(Mathf.Max(2, FocusOrbs), isJinChiFollowup: true);
                    return;
                }

                // 优先 2：普攻轻击连段中（或收招 0.45s 内）点按右键 → 三棍法各自专属切手变招！
                if (travelCombat != null && travelCombat.IsInLightComboWindow && Time.time >= seeThroughCooldownUntil)
                {
                    heavyPressBufferTimer = 0f;
                    if (currentStance == StaffStanceType.Pillar)
                        BeginPillarGaleSpinVariedCombo();
                    else if (currentStance == StaffStanceType.Thrust)
                        BeginThrustTacticalRetreatVariedCombo();
                    else
                        BeginResoluteCounterflowStrike();
                    return;
                }

                // 优先 3：原地/奔跑长按右键蓄势（劈棍奔跑蓄力 / 立棍撑杆升空 / 戳棍马步端棍）
                if (heavyHeld)
                {
                    heavyPressBufferTimer = 0f;
                    chargingHeavy = true;
                    chargeHeldSec = 0f;
                    currentChargeTier = FocusOrbs > 0 ? 1 : 0;
                    lastCombatActivityAt = Time.time;

                    if (currentStance == StaffStanceType.Pillar && (motor == null || motor.IsGrounded))
                    {
                        isPillarPerching = true;
                        NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_StaffSizeShift_Grow", 0.56f, 1.12f);
                        Vfx.RingBurst(transform.position + Vector3.up * 0.15f, 0.25f, 2.0f, new Color(1f, 0.85f, 0.36f, 0.65f), 0.24f, true);
                    }
                }
            }

            if (chargingHeavy && heavyHeld)
            {
                chargeHeldSec += Time.deltaTime;
                if (chargeHeldSec >= 0.22f)
                    AddFocus(45f * Time.deltaTime, silent: true);

                // 立棍撑杆踞顶需持续消耗少量耐力；耐力耗尽则自动释放当前段数
                if (isPillarPerching && travelController != null && !travelController.TryConsumeStamina(13f * Time.deltaTime))
                {
                    int forcedTier = Mathf.Max(1, currentChargeTier);
                    chargingHeavy = false;
                    chargeHeldSec = 0f;
                    currentChargeTier = 0;
                    isPillarPerching = false;
                    BeginPillarSweepSlamStrike(forcedTier);
                    return;
                }

                // 蓄力分级触觉共振（低频随蓄力段数渐强）
                float rumbleLow = 0.08f + currentChargeTier * 0.09f;
                float rumbleHigh = currentStance == StaffStanceType.Thrust ? (0.14f + currentChargeTier * 0.08f) : (0.06f + currentChargeTier * 0.05f);
                GamepadHapticsDirector.SetContinuousHold(rumbleLow, rumbleHigh, 0.08f);

                bool swiftT1 = SpellTalentCatalog.Has(SpellTalentId.RuyiSwiftRelease);
                float t1Thresh = swiftT1 ? 0.20f : 0.30f;
                int timeTier = chargeHeldSec >= 1.35f ? 3 : (chargeHeldSec >= 0.78f ? 2 : (chargeHeldSec >= t1Thresh ? 1 : 0));
                int nextTier = Mathf.Max(timeTier, Mathf.Min(FocusOrbs, timeTier > 0 ? FocusOrbs : (chargeHeldSec >= (swiftT1 ? 0.18f : 0.26f) ? 1 : 0)));
                if (nextTier > currentChargeTier)
                {
                    currentChargeTier = nextTier;
                    GamepadHapticsDirector.Pulse(0.24f + nextTier * 0.12f, 0.36f + nextTier * 0.10f, 0.08f);
                    var audio = NineHeavenAudioDirector.EnsureExists();
                    audio.PlayOneShot("VFX3A/Audio/SFX3A_StaffSizeShift_Grow", 0.48f + nextTier * 0.12f, 0.92f + nextTier * 0.10f);
                    audio.PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.24f + nextTier * 0.06f, 0.96f + nextTier * 0.12f);
                }
            }

            if (chargingHeavy && (heavyUp || !heavyHeld))
            {
                int releaseTier = currentChargeTier;
                float held = chargeHeldSec;
                bool wasPillar = isPillarPerching || currentStance == StaffStanceType.Pillar;
                chargingHeavy = false;
                chargeHeldSec = 0f;
                currentChargeTier = 0;
                isPillarPerching = false;

                float minReleaseHold = SpellTalentCatalog.Has(SpellTalentId.RuyiSwiftRelease) ? 0.18f : 0.28f;
                if (held >= minReleaseHold && releaseTier >= 1)
                {
                    if (wasPillar)
                        BeginPillarSweepSlamStrike(releaseTier);
                    else if (currentStance == StaffStanceType.Thrust)
                        BeginThrustPiercingStrike(releaseTier, isJinChiFollowup: false);
                    else
                        BeginRuyiSizeShiftStrike(releaseTier);
                }
            }
        }

        /// <summary>
        /// 《黑神话》式核心切手技「破棍式 · 识破」：
        /// 在轻击连段中按右键立刻变招，开启 0.38s 霸体识破窗；若敌方正处于前摇/扑击态或在窗内命中，立刻触发金红火花霸体识破反劈！
        /// </summary>
        void BeginResoluteCounterflowStrike()
        {
            seeThroughOriginStance = StaffStanceType.Smash;
            RecordStanceExecuted(StaffStanceType.Smash);
            lastCombatActivityAt = Time.time;
            seeThroughCooldownUntil = Time.time + 0.55f;
            seeThroughTriggeredThisSwing = false;

            bool hasEnoughFocus = focusValue >= 35f;
            bool instantRead = TryFindTelegraphingAttacker(5.8f, out Transform attackerTf, out Vector3 clashPoint);

            if (hasEnoughFocus)
                focusValue = Mathf.Max(0f, focusValue - Mathf.Min(75f, focusValue));

            // 只要有 >=35 斗意，或已经精准撞上敌方攻击前摇，就开启 0.38s 识破免伤判定窗
            if (hasEnoughFocus || instantRead)
                seeThroughWindowUntil = Time.time + 0.38f;

            bool resoluteSuccess = instantRead && (hasEnoughFocus || Time.time - lastPerfectDodgeAt > 1.2f);
            if (resoluteSuccess)
                TriggerSeeThroughSuccess(attackerTf, clashPoint);

            staffTargetScaleMult = resoluteSuccess ? 1.78f : 1.36f;
            staffExpandHoldTimer = resoluteSuccess ? 0.62f : 0.42f;

            bool played = travelCombat != null && travelCombat.PlaySeeThroughCounterStrike(resoluteSuccess, isSecondStage: false, () =>
            {
                ApplySeeThroughImpactPayload(seeThroughTriggeredThisSwing || resoluteSuccess, isSecondStage: false);
            });
            if (!played)
                ApplySeeThroughImpactPayload(seeThroughTriggeredThisSwing || resoluteSuccess, isSecondStage: false);
        }

        void TriggerSeeThroughSuccess(Transform attackerTf, Vector3 clashPoint)
        {
            if (seeThroughTriggeredThisSwing) return;
            seeThroughTriggeredThisSwing = true;
            bool isRetreatSeeThrough = seeThroughOriginStance == StaffStanceType.Thrust;
            seeThroughHyperArmorUntil = Time.time + 0.46f;
            if (isRetreatSeeThrough) thrustFollowupUntil = Time.time + 1.15f;
            else skybreakerFollowupUntil = Time.time + 1.05f;
            lastCombatActivityAt = Time.time;

            // 识破爆燃回报：瞬回 +115 斗意（直升一段）+ 14 法力 + 霸体免伤 + 电影顿帧子弹时间 + 双马达金鸣震动
            AddFocus(115f, silent: true);
            if (playerMana != null) playerMana.Restore(14f);

            ShowCenterCombatBanner(isRetreatSeeThrough ? "退 寸 · 识 破" : "识 破 · 破 棍", new Color(1.0f, 0.36f, 0.14f, 0.96f), 1.25f);
            CombatFeelJuice.TriggerPerfectDodgeSlowmo();
            GamepadHapticsDirector.PulseSeeThrough();
            Vfx.HitSpark(clashPoint, new Color(1.0f, 0.38f, 0.14f, 1f), 18, 7.2f);
            Vfx3AEffectsRuntime.SpawnStaffImpact3A(clashPoint, transform.forward, 2);
            SpawnDarkInkPhantom(transform.position, transform.rotation);

            var audio = NineHeavenAudioDirector.EnsureExists();
            if (!Sfx.PlayCombat3ACue(Sfx.C3aSeeThroughParry, 0.86f))
            {
                audio.PlayOneShot("VFX3A/Audio/SFX3A_RockSolid_Clang", 0.88f, 1.18f);
                audio.PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.56f, 1.46f);
            }
            WukongVoiceController.PlayCombat3AShout("v16_seethrough", "parry_counter", 3);

            // 若识破的是正在攻击的 MythEnemyBase，额外削减其架势并短硬直
            if (attackerTf != null)
            {
                var myth = attackerTf.GetComponentInParent<MythEnemyBase>();
                if (myth != null && !myth.IsDead)
                    myth.AddPostureDamage(30f, "破棍识破 · 震退破势");
            }

            // 3A 识破红金震冲演出：触发 V4 原装 ParryTrigger + 红金残影重影 + 破空震环 + 肩背震冲惯性
            seeThroughRecoilTimer = 0.34f;
            Vfx.SpawnActiveAfterimage(transform, new Color(1.0f, 0.34f, 0.10f, 0.86f), 0.34f);
            Vfx.RingBurst(clashPoint, 0.25f, 3.6f, new Color(1.0f, 0.42f, 0.14f, 0.78f), 0.28f, true);
            if (hasAnimParryTrigger && playerAnimator != null)
                playerAnimator.SetTrigger("ParryTrigger");
            else if (hasAnimPerfectDodgeTrigger && playerAnimator != null)
                playerAnimator.SetTrigger("PerfectDodge");
            PerfectDodgeTriggered?.Invoke(clashPoint);
            SeeThroughCounterTriggered?.Invoke(clashPoint);
            AchievementTracker.UnlockCombatMastery(AchievementTracker.AchSeeThroughMaster, "破棍识破", "轻击切手完美识破敌击并霸体反劈", 60);
            Toast.Show(isRetreatSeeThrough
                ? "退寸识破！（疾撤避锋 · 再按右键派生【进尺 · 破空穿心】）"
                : "识破 · 破棍式！（霸体破势 · 再按右键派生【斩棍式】）", 1.55f);
        }

        // =========================================================================
        // 立棍势专属招式：切手「风云转」+ 蓄势/派生「江海翻 · 360° 立棍横扫重砸」
        // =========================================================================
        void BeginPillarGaleSpinVariedCombo()
        {
            RecordStanceExecuted(StaffStanceType.Pillar);
            lastCombatActivityAt = Time.time;
            seeThroughCooldownUntil = Time.time + 0.58f;
            pillarSpinTimer = 0.42f;
            pillarSpinAngleDeg = 0f;
            pillarFollowupUntil = Time.time + 1.05f;
            if (focusValue >= 35f) focusValue = Mathf.Max(0f, focusValue - 55f);

            ShowCenterCombatBanner("立 棍 · 风 云 转", new Color(0.98f, 0.80f, 0.30f, 0.94f), 1.05f);
            Vfx.RingBurst(transform.position + Vector3.up * 0.9f, 0.4f, 4.4f, new Color(1.0f, 0.84f, 0.34f, 0.82f), 0.32f, true);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_StaffSizeShift_Grow", 0.68f, 1.18f);
            Sfx.StaffSwing(3);
            GamepadHapticsDirector.PulseHeavyHit();

            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float dmg = baseAtk * 1.52f;
            if (FieryEyesAbility.Instance != null) dmg *= FieryEyesAbility.Instance.ActiveDamageBonusMultiplier;
            ApplyRadialPillarHits(transform.position, 4.4f, dmg, 32f, knockbackSpeed: 11f, "立棍风云转 · 扫退破势");
            Toast.Show("立棍 · 风云转！（凌空避扫 · 再按右键派生【江海翻】）", 1.45f);
        }

        void BeginPillarSweepSlamStrike(int realm)
        {
            RecordStanceExecuted(StaffStanceType.Pillar);
            int spend = Mathf.Clamp(realm, 1, MaxFocusOrbs);
            if (FocusOrbs >= spend) focusValue = Mathf.Max(0f, focusValue - spend * FocusPerOrb);
            else focusValue = Mathf.Max(0f, focusValue - 65f);

            lastCombatActivityAt = Time.time;
            staffTargetScaleMult = realm >= 3 ? 2.55f : (realm == 2 ? 1.95f : 1.42f);
            staffExpandHoldTimer = realm >= 3 ? 0.92f : 0.62f;

            ShowCenterCombatBanner(realm >= 3 ? "江 海 翻 · 擎 天 砸" : "立 棍 · 江 海 翻", new Color(1.0f, 0.80f, 0.26f, 0.95f), 1.15f);
            if (playerAnimator != null)
            {
                if (hasAnimFocusTierInt) playerAnimator.SetInteger("FocusTier", realm);
                if (hasAnimChargedTrigger) playerAnimator.SetTrigger("ChargedSmash");
            }

            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float dmgMult = realm >= 3 ? 3.05f : (realm == 2 ? 2.20f : 1.48f);
            if (FieryEyesAbility.Instance != null) dmgMult *= FieryEyesAbility.Instance.ActiveDamageBonusMultiplier;
            float dmg = baseAtk * dmgMult;
            float radius = realm >= 3 ? 7.4f : (realm == 2 ? 5.9f : 4.6f);
            float posture = realm >= 3 ? 82f : (realm == 2 ? 50f : 28f);

            Vector3 fwd = ResolveHeroPlanarForward();
            Vector3 slamCenter = transform.position + fwd * 1.4f;
            ApplyRadialPillarHits(slamCenter, radius, dmg, posture, 10f + realm * 4f, "江海翻 · 立棍横扫崩势");
            WukongVoiceController.PlayCombat3AShout("v16_pillar_slam", "ruyi_slam", 3);

            Vfx.RingBurst(slamCenter + Vector3.up * 0.25f, 0.6f, radius * 1.05f, new Color(1.0f, 0.82f, 0.30f, 0.88f), 0.36f, true);
            Vfx.HeavySmash(slamCenter, Vector3.up, 1.85f + realm * 0.65f);
            Vfx3AEffectsRuntime.SpawnCloudSlam3A(slamCenter);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RuyiFinisher_Slam", 0.90f, 0.92f);
            Sfx.HeavyHit();
            CombatFeelJuice.TriggerChargedHit(Vector3.down, realm);
            ChargedFocusStrikeReleased?.Invoke(realm);
            Toast.Show(realm >= 3 ? "立棍破霄 · 江海翻天！（超大周身横扫重砸）" : "立棍 · 江海翻！", 1.35f);
        }

        void ApplyRadialPillarHits(Vector3 center, float radius, float damage, float postureDmg, float knockbackSpeed, string staggerMsg)
        {
            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || e.Health == null || !e.Health.IsAlive) continue;
                Vector3 toE = e.transform.position - center;
                toE.y = 0f;
                if (toE.magnitude <= radius)
                {
                    Vector3 pushDir = toE.sqrMagnitude > 0.01f ? toE.normalized : transform.forward;
                    Vector3 hp = e.transform.position + Vector3.up * 1.15f;
                    e.Health.TakeDamage(new DamageInfo(damage, hp, pushDir * knockbackSpeed, gameObject, heavy: true));
                    e.AddPostureDamage(postureDmg, staggerMsg);
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, pushDir, 2);
                }
            }

            int ovCount = Physics.OverlapSphereNonAlloc(center + Vector3.up * 0.9f, radius, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < ovCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var te = col.GetComponentInParent<TravelEnemyAI>();
                if (te != null && te.Health != null && te.Health.IsAlive)
                {
                    Vector3 pushDir = (te.transform.position - center);
                    pushDir.y = 0f;
                    pushDir = pushDir.sqrMagnitude > 0.01f ? pushDir.normalized : transform.forward;
                    Vector3 hp = te.transform.position + Vector3.up * 1.1f;
                    te.Health.TakeDamage(new DamageInfo(damage, hp, pushDir * knockbackSpeed, gameObject, heavy: true));
                    CombatTelemetryHUD.SpawnDamageNumber(hp, damage, DamagePopupKind.Heavy);
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, pushDir, 2);
                }
            }
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(center, radius + 0.4f, transform.forward, gameObject);
        }

        // =========================================================================
        // 戳棍势专属招式：切手「退寸 · 识破」+ 蓄势/派生「凤穿花 / 进尺 · 超长破空穿刺」
        // =========================================================================
        void BeginThrustTacticalRetreatVariedCombo()
        {
            seeThroughOriginStance = StaffStanceType.Thrust;
            RecordStanceExecuted(StaffStanceType.Thrust);
            lastCombatActivityAt = Time.time;
            seeThroughCooldownUntil = Time.time + 0.52f;
            seeThroughTriggeredThisSwing = false;
            thrustFollowupUntil = Time.time + 1.15f;

            Vector3 fwd = ResolveHeroPlanarForward();
            suppressDashDodgeUntil = Time.time + 0.28f;
            if (motor != null) motor.StartDash(-fwd, 13.5f, 0.21f);
            Vfx.SpawnActiveAfterimage(transform, new Color(0.95f, 0.84f, 0.44f, 0.72f), 0.30f);
            Sfx.Dodge();
            GamepadHapticsDirector.PulseStanceSwitch();

            bool hasEnoughFocus = focusValue >= 30f;
            bool instantRead = TryFindTelegraphingAttacker(6.2f, out Transform attackerTf, out Vector3 clashPoint);
            if (hasEnoughFocus) focusValue = Mathf.Max(0f, focusValue - Mathf.Min(55f, focusValue));
            if (hasEnoughFocus || instantRead) seeThroughWindowUntil = Time.time + 0.36f;

            if (instantRead)
                TriggerSeeThroughSuccess(attackerTf, clashPoint);
            else
                Toast.Show("戳棍 · 退寸！（拉开身位 · 再按右键发动【进尺 · 破空穿心】）", 1.35f);
        }

        void BeginThrustPiercingStrike(int realm, bool isJinChiFollowup)
        {
            RecordStanceExecuted(StaffStanceType.Thrust);
            int spend = Mathf.Clamp(realm, 1, MaxFocusOrbs);
            if (isJinChiFollowup)
                focusValue = Mathf.Max(0f, focusValue - 65f);
            else if (FocusOrbs >= spend)
                focusValue = Mathf.Max(0f, focusValue - spend * FocusPerOrb);
            else
                focusValue = Mathf.Max(0f, focusValue - 65f);

            lastCombatActivityAt = Time.time;
            thrustLungeTimer = 0.34f;
            staffTargetScaleMult = isJinChiFollowup ? 2.75f : (realm >= 3 ? 3.05f : (realm == 2 ? 2.35f : 1.68f));
            staffExpandHoldTimer = 0.56f;

            Vector3 fwd = ResolveHeroPlanarForward();
            // 若锁定目标（含高空钦原），允许轻微三维仰角瞄准穿刺
            Vector3 aimDir = fwd;
            if (CombatLockOnDirector.Instance != null && CombatLockOnDirector.Instance.CurrentTarget != null)
            {
                Vector3 toLock = CombatLockOnDirector.Instance.CurrentAimWorldPoint - (transform.position + Vector3.up * 1.15f);
                if (toLock.sqrMagnitude > 0.04f) aimDir = toLock.normalized;
            }

            float reach = isJinChiFollowup ? 11.5f : (realm >= 3 ? 14.0f : (realm == 2 ? 10.5f : 7.5f));
            float corridorHalfW = realm >= 3 ? 1.55f : 1.30f;
            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float dmgMult = isJinChiFollowup ? 2.65f : (realm >= 3 ? 3.20f : (realm == 2 ? 2.28f : 1.55f));
            if (FieryEyesAbility.Instance != null) dmgMult *= FieryEyesAbility.Instance.ActiveDamageBonusMultiplier;
            float damage = baseAtk * dmgMult;
            float postureDmg = isJinChiFollowup ? 72f : (realm >= 3 ? 88f : (realm == 2 ? 56f : 34f));

            Vector3 origin = transform.position + Vector3.up * 1.15f;
            int ringCount = realm >= 3 ? 5 : (realm == 2 ? 4 : 3);
            for (int r = 1; r <= ringCount; r++)
            {
                float d = (reach * r) / (ringCount + 0.4f);
                Vfx.RingBurst(origin + aimDir * d, 0.14f, 1.35f + r * 0.22f, new Color(1.0f, 0.86f, 0.36f, 0.80f), 0.24f, true);
            }

            int hitCount = 0;
            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || e.Health == null || !e.Health.IsAlive) continue;
                Vector3 toE = (e.transform.position + Vector3.up * 1.1f) - origin;
                float proj = Vector3.Dot(toE, aimDir);
                if (proj < -0.5f || proj > reach) continue;
                Vector3 perp = toE - aimDir * proj;
                if (perp.magnitude <= corridorHalfW + 0.65f)
                {
                    Vector3 hp = e.transform.position + Vector3.up * 1.15f;
                    CombatTelemetryHUD.SetNextDamageKindOverride(DamagePopupKind.SeeThroughOrFinisher);
                    e.Health.TakeDamage(new DamageInfo(damage, hp, fwd * (12f + realm * 3f), gameObject, heavy: true));
                    e.AddPostureDamage(postureDmg, isJinChiFollowup ? "戳棍进尺 · 穿心崩势" : "凤穿花 · 破空长戳破势");
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, aimDir, 2);
                    hitCount++;
                }
            }

            Vector3 midPt = origin + aimDir * (reach * 0.5f);
            int ovCount = Physics.OverlapSphereNonAlloc(midPt, reach * 0.55f, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < ovCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var te = col.GetComponentInParent<TravelEnemyAI>();
                if (te == null || te.Health == null || !te.Health.IsAlive) continue;
                Vector3 toE = (te.transform.position + Vector3.up * 1.1f) - origin;
                float proj = Vector3.Dot(toE, aimDir);
                if (proj < -0.5f || proj > reach) continue;
                if ((toE - aimDir * proj).magnitude <= corridorHalfW + 0.65f)
                {
                    Vector3 hp = te.transform.position + Vector3.up * 1.1f;
                    te.Health.TakeDamage(new DamageInfo(damage, hp, fwd * 14f, gameObject, heavy: true));
                    CombatTelemetryHUD.SpawnDamageNumber(hp, damage, DamagePopupKind.SeeThroughOrFinisher);
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, aimDir, 2);
                    hitCount++;
                }
            }

            ShowCenterCombatBanner(isJinChiFollowup ? "进 尺 · 破 空" : "戳 棍 · 凤 穿 花", new Color(1.0f, 0.72f, 0.22f, 0.96f), 1.10f);
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(origin + aimDir * Mathf.Min(reach * 0.45f, 5.5f), Mathf.Min(reach * 0.5f, 5.5f), aimDir, gameObject);
            WukongVoiceController.PlayCombat3AShout("v16_thrust_lance", "effort_heavy", 6);
            Vfx.SpawnActiveAfterimage(transform, new Color(1.0f, 0.80f, 0.30f, 0.78f), 0.32f);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_StaffSizeShift_Grow", 0.84f, 1.24f);
            Sfx.HeavyHit();
            CombatFeelJuice.TriggerChargedHit(aimDir, isJinChiFollowup ? 3 : realm);
            ChargedFocusStrikeReleased?.Invoke(realm);
            if (hitCount > 0 || realm >= 2 || isJinChiFollowup)
                Toast.Show(isJinChiFollowup ? $"戳棍 · 进尺穿心！（穿透 {reach:0}m）" : $"戳棍 · 凤穿花！（破空长戳 {reach:0}m）", 1.35f);
        }

        Vector3 ResolveHeroPlanarForward()
        {
            Vector3 fwd = travelCombat != null && travelCombat.AttackFacing.sqrMagnitude > 0.01f
                ? travelCombat.AttackFacing
                : (travelController != null && travelController.visualPivot != null
                    ? Quaternion.Euler(0f, -travelController.modelYawOffset, 0f) * travelController.visualPivot.forward
                    : transform.forward);
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
        }

        static string GetStanceName(StaffStanceType s)
        {
            if (s == StaffStanceType.Pillar) return "立棍势";
            if (s == StaffStanceType.Thrust) return "戳棍势";
            return "劈棍势";
        }

        static string GetStanceShortGlyph(StaffStanceType s)
        {
            if (s == StaffStanceType.Pillar) return "立";
            if (s == StaffStanceType.Thrust) return "戳";
            return "劈";
        }

        void BeginSkybreakerFollowupStrike()
        {
            lastCombatActivityAt = Time.time;
            focusValue = Mathf.Max(0f, focusValue - 85f);
            seeThroughHyperArmorUntil = Time.time + 0.55f;
            seeThroughRecoilTimer = 0.34f;
            staffTargetScaleMult = 2.08f;
            staffExpandHoldTimer = 0.78f;

            ShowCenterCombatBanner("斩 棍 · 破 霄", new Color(1.0f, 0.78f, 0.22f, 0.96f), 1.15f);
            Vfx.SpawnActiveAfterimage(transform, new Color(1.0f, 0.78f, 0.22f, 0.85f), 0.38f);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_StaffSizeShift_Grow", 0.78f, 1.06f);
            if (playerAnimator != null)
            {
                if (hasAnimFocusTierInt) playerAnimator.SetInteger("FocusTier", 3);
                if (hasAnimChargedTrigger) playerAnimator.SetTrigger("ChargedSmash");
            }

            bool played = travelCombat != null && travelCombat.PlaySeeThroughCounterStrike(true, isSecondStage: true, () =>
            {
                ApplySeeThroughImpactPayload(true, isSecondStage: true);
            });
            if (!played)
                ApplySeeThroughImpactPayload(true, isSecondStage: true);
        }

        void ApplySeeThroughImpactPayload(bool resoluteSuccess, bool isSecondStage)
        {
            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float dmgMult = isSecondStage ? 2.55f : (resoluteSuccess ? 2.25f : 1.42f);
            float postureDmg = isSecondStage ? 62f : (resoluteSuccess ? 65f : 24f);
            float forwardReach = isSecondStage ? 3.2f : 2.3f;
            float hitRadius = isSecondStage ? 5.2f : (resoluteSuccess ? 4.2f : 3.2f);
            if (FieryEyesAbility.Instance != null)
                dmgMult *= FieryEyesAbility.Instance.ActiveDamageBonusMultiplier;
            float damage = baseAtk * dmgMult;

            Vector3 fwd = travelCombat != null && travelCombat.AttackFacing.sqrMagnitude > 0.01f
                ? travelCombat.AttackFacing : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 slamCenter = transform.position + fwd * forwardReach;

            int hitCount = 0;
            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || e.Health == null || !e.Health.IsAlive) continue;
                if (Vector3.Distance(slamCenter, e.transform.position) <= hitRadius)
                {
                    Vector3 hp = e.transform.position + Vector3.up * 1.2f;
                    if (resoluteSuccess || isSecondStage)
                        CombatTelemetryHUD.SetNextDamageKindOverride(DamagePopupKind.SeeThroughOrFinisher);
                    e.Health.TakeDamage(new DamageInfo(damage, hp, fwd * (isSecondStage ? 15f : 11f), gameObject, heavy: true));
                    e.AddPostureDamage(postureDmg, isSecondStage ? "斩棍式 · 破霄崩势" : (resoluteSuccess ? "识破 · 破棍震退" : "切手重击破势"));
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, fwd, (resoluteSuccess || isSecondStage) ? 2 : 1);
                    hitCount++;
                }
            }

            int ovCount = Physics.OverlapSphereNonAlloc(slamCenter + Vector3.up * 0.9f, hitRadius, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < ovCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var te = col.GetComponentInParent<TravelEnemyAI>();
                if (te != null && te.Health != null && te.Health.IsAlive)
                {
                    Vector3 hp = te.transform.position + Vector3.up * 1.15f;
                    te.Health.TakeDamage(new DamageInfo(damage, hp, fwd * (isSecondStage ? 14f : 10f), gameObject, heavy: true));
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, fwd, 2);
                    hitCount++;
                }
            }

            Vfx.HeavySmash(slamCenter, Vector3.up, isSecondStage ? 2.85f : (resoluteSuccess ? 2.25f : 1.55f));
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(slamCenter, hitRadius + 0.35f, fwd, gameObject);
            if (isSecondStage) Vfx3AEffectsRuntime.SpawnCloudSlam3A(slamCenter);
            if (!Sfx.PlayCombat3ACue(Sfx.C3aSeeThroughCounter, isSecondStage ? 0.90f : 0.82f))
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RuyiFinisher_Slam", isSecondStage ? 0.90f : 0.72f, isSecondStage ? 0.96f : 1.14f);
            Sfx.HeavyHit();
            CombatFeelJuice.TriggerChargedHit(fwd, isSecondStage ? 3 : (resoluteSuccess ? 2 : 1));
            if (resoluteSuccess || isSecondStage)
                ChargedFocusStrikeReleased?.Invoke(isSecondStage ? 3 : 2);
        }

        // =========================================================================
        // 旋棍「棍花」（长按 LeftCtrl / RightCtrl / 手柄 LT+RB，彻底解除与 K 影神图 / 侧键切锁敌冲突）：
        // 移动护体 + 0-GC 拦截反弹敌方投射物 + 贴身多段棍风刮伤 + 极速攒棍势！
        // =========================================================================
        void TickStaffSpinInput()
        {
            bool altRealmJumpCombo = Input.GetKey(KeyCode.LeftAlt) && (
                Input.GetKey(KeyCode.Alpha3) || Input.GetKey(KeyCode.Alpha4) || Input.GetKey(KeyCode.Alpha5)
                || Input.GetKey(KeyCode.Alpha6) || Input.GetKey(KeyCode.Alpha7) || Input.GetKey(KeyCode.Alpha8) || Input.GetKey(KeyCode.Alpha9));

            bool grounded = motor == null || motor.IsGrounded;
            bool padSpinHeld = InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKey(KeyCode.JoystickButton5);
            bool keySpinHeld = !altRealmJumpCombo && (
                Input.GetKey(KeyCode.LeftControl)
                || Input.GetKey(KeyCode.RightControl)
                || padSpinHeld);

            bool blockedByAction = (travelCombat != null && travelCombat.IsAttacking)
                || (travelController != null && (travelController.IsDodging || travelController.IsVaulting || travelController.ExternalMovementOverride));

            bool wantSpin = keySpinHeld && grounded && !blockedByAction;
            if (wantSpin && travelController != null && !travelController.TryConsumeStamina(11f * Time.deltaTime))
                wantSpin = false;

            if (wantSpin)
            {
                if (!isStaffSpinning)
                {
                    isStaffSpinning = true;
                    if (travelCombat != null) travelCombat.IsStaffSpinning = true;
                    staffSpinHitTickTimer = 0.08f;
                    staffSpinWhooshTimer = 0f;
                    EnsureStaffSpinVfx();
                    if (staffSpinVfxRoot != null) staffSpinVfxRoot.SetActive(true);
                }

                lastCombatActivityAt = Time.time;
                float dt = Time.deltaTime;
                AddFocus(42f * dt, silent: true);
                GamepadHapticsDirector.SetContinuousHold(0.06f, 0.16f, 0.08f);

                // 更新胸前金色旋棍风轮特效跟随
                UpdateStaffSpinVfx(dt);

                // 周期棍花破风声
                staffSpinWhooshTimer -= dt;
                if (staffSpinWhooshTimer <= 0f)
                {
                    staffSpinWhooshTimer = 0.24f;
                    if (!Sfx.PlayCombat3ACue(Sfx.C3aStaffSpinLoop, 0.58f))
                        Sfx.StaffSwing(2);
                }

                // 0-GC 拦截偏转前方 2.75m 内所有敌方飞弹（巨灵神雷刃 / 毕方火羽 / 钦原毒刺）
                DeflectNearbyEnemyProjectiles();

                // 近身 2.25m 贴怪高速多段刮伤（极速蹭满三段棍势！）
                staffSpinHitTickTimer -= dt;
                if (staffSpinHitTickTimer <= 0f)
                {
                    staffSpinHitTickTimer = 0.20f;
                    ApplyStaffSpinContactHits();
                }
            }
            else if (isStaffSpinning)
            {
                StopStaffSpin(immediate: false);
            }
        }

        void StopStaffSpin(bool immediate)
        {
            if (!isStaffSpinning && !immediate) return;
            isStaffSpinning = false;
            if (travelCombat != null) travelCombat.IsStaffSpinning = false;
            if (staffSpinVfxRoot != null) staffSpinVfxRoot.SetActive(false);
        }

        void DeflectNearbyEnemyProjectiles()
        {
            var projs = EnemyProjectile.ActiveProjectiles;
            if (projs.Count == 0) return;

            Vector3 fwd = travelCombat != null && travelCombat.AttackFacing.sqrMagnitude > 0.01f
                ? travelCombat.AttackFacing : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 guardCenter = transform.position + Vector3.up * 1.15f + fwd * 0.65f;

            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                if (p == null || p.IsSpent || p.IsDeflectedByPlayer) continue;
                float sqrDist = (p.transform.position - guardCenter).sqrMagnitude;
                if (sqrDist > 2.75f * 2.75f) continue;

                Vector3 bounceDir = fwd;
                if (p.Owner != null)
                {
                    Vector3 toShooter = (p.Owner.transform.position + Vector3.up * 1.15f) - p.transform.position;
                    if (toShooter.sqrMagnitude > 0.04f) bounceDir = toShooter.normalized;
                }
                else
                {
                    bounceDir = (-p.Direction + Vector3.up * 0.05f).normalized;
                }

                if (p.TryDeflect(bounceDir, gameObject, speedMultiplier: 1.55f, damageMultiplier: 2.15f))
                {
                    AddFocus(28f, silent: true);
                    Vfx.RingBurst(p.transform.position, 0.18f, 2.4f, new Color(1.0f, 0.84f, 0.30f, 0.78f), 0.24f, true);
                    if (!Sfx.PlayCombat3ACue(Sfx.C3aStaffSpinDeflect, 0.78f))
                        NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RockSolid_Clang", 0.62f, 1.36f);
                    GamepadHapticsDirector.PulseDeflect();
                    CombatTelemetryHUD.SpawnDamageNumber(p.transform.position + Vector3.up * 0.25f, 28f, DamagePopupKind.Deflect);
                    CombatFeelJuice.TriggerLightHit(bounceDir);
                    AchievementTracker.UnlockCombatMastery(AchievementTracker.AchStaffSpinDeflect, "金箍弹矢", "施展移动棍花金光反弹敌方飞弹", 60);
                    if (Time.time >= staffSpinDeflectToastUntil)
                    {
                        staffSpinDeflectToastUntil = Time.time + 1.4f;
                        Toast.Show("棍花弹矢！（金光反弹 · 斗意急升）", 1.15f);
                    }
                }
            }
        }

        void ApplyStaffSpinContactHits()
        {
            Vector3 fwd = transform.forward;
            if (travelController != null && travelController.visualPivot != null)
                fwd = Quaternion.Euler(0f, -travelController.modelYawOffset, 0f) * travelController.visualPivot.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 hitCenter = transform.position + Vector3.up * 1.05f + fwd * 1.05f;
            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float spinDmg = baseAtk * 0.36f;

            int hitCount = Physics.OverlapSphereNonAlloc(hitCenter, 2.25f, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            bool hitAny = false;
            for (int i = 0; i < hitCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var d = col.GetComponentInParent<Damageable>();
                if (d == null || d == playerHealth || !d.IsAlive) continue;
                var myth = d.GetComponent<MythEnemyBase>();
                var legacy = d.GetComponent<TravelEnemyAI>();
                var oldAi = d.GetComponent<EnemyAI>();
                if (myth == null && legacy == null && oldAi == null) continue;

                Vector3 pt = d.transform.position + Vector3.up * 1.1f;
                d.TakeDamage(new DamageInfo(spinDmg, pt, fwd * 2.2f, gameObject, heavy: false));
                if (myth != null) myth.AddPostureDamage(4.5f, "棍花连击削势");
                Vfx.HitSpark(pt, new Color(1f, 0.86f, 0.38f, 1f), 4, 3.2f);
                AddFocus(12f, silent: true);
                hitAny = true;
            }
            if (hitAny) Sfx.StaffContact(false);
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(hitCenter, 2.35f, fwd, gameObject);
        }

        static Texture2D GetProceduralSpinVortexTex()
        {
            if (cachedSpinVortexTex != null) return cachedSpinVortexTex;
            const int sz = 256;
            cachedSpinVortexTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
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
                if (r > 0.99f || r < 0.12f)
                {
                    px[y * sz + x] = Color.clear;
                    continue;
                }
                float ang = Mathf.Atan2(dy, dx);
                // 双端棍影圆弧（主旋转风轮 + 同心拉丝金弧，边缘 100% 平滑羽化零方边）
                float outerBand = Mathf.Exp(-Mathf.Pow((r - 0.84f) / 0.11f, 2f));
                float midBand = Mathf.Exp(-Mathf.Pow((r - 0.56f) / 0.16f, 2f)) * 0.48f;
                float arcStreak = 0.42f + 0.58f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2f + r * 5.2f)), 1.6f);
                float fineRipple = 0.72f + 0.28f * Mathf.Sin(r * 38f - ang * 4f);
                float edgeFade = Mathf.Clamp01((0.98f - r) / 0.10f) * Mathf.Clamp01((r - 0.12f) / 0.18f);
                float intensity = (outerBand + midBand) * arcStreak * fineRipple * edgeFade;
                Color c = Color.Lerp(new Color(1.0f, 0.58f, 0.16f, 1f), new Color(1.0f, 0.94f, 0.58f, 1f), Mathf.Clamp01(outerBand * 1.1f));
                c.a = Mathf.Clamp01(intensity * 0.92f);
                px[y * sz + x] = c;
            }
            cachedSpinVortexTex.SetPixels(px);
            cachedSpinVortexTex.Apply(false, true);
            return cachedSpinVortexTex;
        }

        void EnsureStaffSpinVfx()
        {
            if (staffSpinVfxRoot != null) return;
            staffSpinVfxRoot = new GameObject("VFX3A_StaffSpinWheel");
            staffSpinVfxRoot.transform.SetParent(transform, false);

            // 1:1 复刻黑神话「棍花」冷银高速风轮动态模糊（优先 URP 14 VFX3A_StaffSpinVortex，三层独立渲染队列 3012/3013/3014 + 严格同速锁相！）
            staffSpinAddMat = Vfx3AEffectsRuntime.CreateStaffSpinVortexMaterial(outerLayer: false, phaseOffset: 0f, queueOverride: 3012);
            staffSpinSmokeMat = Vfx3AEffectsRuntime.CreateStaffSpinVortexMaterial(outerLayer: true, phaseOffset: 0.42f, queueOverride: 3013);
            staffSpinMidMat = Vfx3AEffectsRuntime.CreateStaffSpinVortexMaterial(outerLayer: true, phaseOffset: 1.18f, queueOverride: 3014);

            if (staffSpinAddMat == null)
            {
                Texture2D vortexTex = GetProceduralSpinVortexTex();
                Shader addSh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                staffSpinAddMat = new Material(addSh);
                if (staffSpinAddMat.HasProperty("_MainTex")) staffSpinAddMat.SetTexture("_MainTex", vortexTex);
                if (staffSpinAddMat.HasProperty("_BaseMap")) staffSpinAddMat.SetTexture("_BaseMap", vortexTex);
                if (staffSpinAddMat.HasProperty("_BaseColor")) staffSpinAddMat.SetColor("_BaseColor", new Color(0.94f, 0.96f, 0.98f, 0.62f));
                if (staffSpinAddMat.HasProperty("_Color")) staffSpinAddMat.SetColor("_Color", new Color(0.94f, 0.96f, 0.98f, 0.62f));
            }
            if (staffSpinSmokeMat == null)
            {
                Texture2D vortexTex = GetProceduralSpinVortexTex();
                Shader smokeSh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                staffSpinSmokeMat = new Material(smokeSh);
                if (staffSpinSmokeMat.HasProperty("_MainTex")) staffSpinSmokeMat.SetTexture("_MainTex", vortexTex);
                if (staffSpinSmokeMat.HasProperty("_BaseMap")) staffSpinSmokeMat.SetTexture("_BaseMap", vortexTex);
                if (staffSpinSmokeMat.HasProperty("_BaseColor")) staffSpinSmokeMat.SetColor("_BaseColor", new Color(0.88f, 0.91f, 0.95f, 0.34f));
                if (staffSpinSmokeMat.HasProperty("_Color")) staffSpinSmokeMat.SetColor("_Color", new Color(0.88f, 0.91f, 0.95f, 0.34f));
            }

            // 1. 内层冷银高速风轮动态模糊圆盘（V13: 直径紧贴实棍两端，消除 35cm 悬空错位！）
            var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            innerDisc.name = "SpinInnerFlameDisc";
            Destroy(innerDisc.GetComponent<Collider>());
            innerDisc.transform.SetParent(staffSpinVfxRoot.transform, false);
            innerDisc.transform.localScale = new Vector3(2.02f, 2.02f, 1f);
            var innerMr = innerDisc.GetComponent<MeshRenderer>();
            if (innerMr != null)
            {
                innerMr.sharedMaterial = staffSpinAddMat;
                innerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                innerMr.receiveShadows = false;
            }
            staffSpinWheelTf = innerDisc.transform;

            // 2. 外层破风冷雾斜倾圆盘（V13: 更立体的 ±15° 双叶 3D 气压锥厚度感，对齐 ref_gunhua 棍花1/棍花2）
            var outerDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outerDisc.name = "SpinOuterWindDisc";
            Destroy(outerDisc.GetComponent<Collider>());
            outerDisc.transform.SetParent(staffSpinVfxRoot.transform, false);
            outerDisc.transform.localPosition = new Vector3(0f, 0f, -0.07f);
            outerDisc.transform.localRotation = Quaternion.Euler(14f, -15f, 0f);
            outerDisc.transform.localScale = new Vector3(2.26f, 2.26f, 1f);
            var outerMr = outerDisc.GetComponent<MeshRenderer>();
            if (outerMr != null)
            {
                outerMr.sharedMaterial = staffSpinSmokeMat;
                outerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outerMr.receiveShadows = false;
            }
            staffSpinOuterRingTf = outerDisc.transform;

            // 2.5 第三层反向斜倾风压副盘（多角度 3D 立体气压漩涡体积感）
            var midDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            midDisc.name = "SpinTiltAirDisc";
            Destroy(midDisc.GetComponent<Collider>());
            midDisc.transform.SetParent(staffSpinVfxRoot.transform, false);
            midDisc.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            midDisc.transform.localRotation = Quaternion.Euler(-15f, 16f, 45f);
            midDisc.transform.localScale = new Vector3(2.12f, 2.12f, 1f);
            var midMr = midDisc.GetComponent<MeshRenderer>();
            if (midMr != null)
            {
                midMr.sharedMaterial = staffSpinMidMat != null ? staffSpinMidMat : staffSpinSmokeMat;
                midMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                midMr.receiveShadows = false;
            }

            // 3. V6 沿气流弧线旋转飞散的柔焦微雪/风尘星屑（Orbital + Curl Noise，彻底淘汰生硬直线刻痕！）
            var psGo = new GameObject("SpinSparks");
            psGo.transform.SetParent(staffSpinVfxRoot.transform, false);
            staffSpinSparksPs = psGo.AddComponent<ParticleSystem>();
            var main = staffSpinSparksPs.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.068f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.98f, 1.00f, 0.68f),
                new Color(1.00f, 0.86f, 0.48f, 0.56f));
            var em = staffSpinSparksPs.emission;
            em.rateOverTime = 26f;
            var sh = staffSpinSparksPs.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.96f;
            var vel = staffSpinSparksPs.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(9.5f, 14.5f);
            var snoise = staffSpinSparksPs.noise;
            snoise.enabled = true;
            snoise.strength = 0.42f;
            snoise.frequency = 1.6f;
            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 2.0f;
                pr.velocityScale = 0.045f;
                // V13 FIX (Bugs #5 & #6): Assign Gaussian radial glow texture (ZERO solid rectangles!) & Queue 3015 strictly AFTER vortex discs (3012/3013/3014)!
                staffSpinSparksMat = RuntimeMaterials.CreateUrpParticleMaterial(
                    new Color(0.98f, 0.97f, 0.92f, 0.72f),
                    additive: true,
                    tex: Vfx3AEffectsRuntime.GetOrBuildCloudStreakTexture());
                staffSpinSparksMat.renderQueue = 3015;
                pr.sharedMaterial = staffSpinSparksMat;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            staffSpinVfxRoot.SetActive(false);
        }

        void UpdateStaffSpinVfx(float dt)
        {
            if (staffSpinVfxRoot == null) return;
            Vector3 fwd = transform.forward;
            if (travelController != null && travelController.visualPivot != null)
                fwd = Quaternion.Euler(0f, -travelController.modelYawOffset, 0f) * travelController.visualPivot.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            staffSpinVfxRoot.transform.position = transform.position + Vector3.up * 1.18f + fwd * 0.72f;
            staffSpinVfxRoot.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            // V11 FIX (0-GC): Only spin quad transforms when falling back to legacy static texture; VFX3A_StaffSpinVortex already spins smoothly in polar shader space!
            if (staffSpinAddMat == null || staffSpinAddMat.shader == null || !staffSpinAddMat.HasProperty(ShaderIdSpinSpeed))
            {
                if (staffSpinWheelTf != null)
                    staffSpinWheelTf.Rotate(Vector3.forward, 1320f * dt, Space.Self);
                if (staffSpinOuterRingTf != null)
                    staffSpinOuterRingTf.Rotate(Vector3.forward, -840f * dt, Space.Self);
            }
        }

        void CleanupStaffSpinVfx()
        {
            if (staffSpinVfxRoot != null)
            {
                Destroy(staffSpinVfxRoot);
                staffSpinVfxRoot = null;
                staffSpinWheelTf = null;
                staffSpinOuterRingTf = null;
                staffSpinSparksPs = null;
            }
            Ui3ACanvasFactory.SafeDestroyMaterial(ref staffSpinAddMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref staffSpinSmokeMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref staffSpinMidMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref staffSpinSparksMat);
        }

        void BeginRuyiSizeShiftStrike(int realm)
        {
            RecordStanceExecuted(StaffStanceType.Smash);
            int spend = Mathf.Clamp(realm, 1, MaxFocusOrbs);
            if (FocusOrbs >= spend)
                focusValue = Mathf.Max(0f, focusValue - spend * FocusPerOrb);
            else
                focusValue = Mathf.Max(0f, focusValue - 65f);

            if (realm == 1 && SpellTalentCatalog.Has(SpellTalentId.RuyiSwiftRelease))
                focusValue = Mathf.Clamp(focusValue + 30f, 0f, MaxFocus);
            else if (realm >= 3 && SpellTalentCatalog.Has(SpellTalentId.RuyiApexEcho))
                focusValue = Mathf.Max(focusValue, 75f);

            lastCombatActivityAt = Time.time;

            // 挥击全程保持金箍棒按境界暴涨，并在动画砸落收势后顺滑弹回原尺寸
            bool useV4Track = ShouldUseV4AnimatorTrack();
            staffTargetScaleMult = realm >= 3 ? 2.40f : (realm == 2 ? 1.82f : 1.32f);
            staffExpandHoldTimer = useV4Track
                ? (realm >= 3 ? 2.25f : (realm == 2 ? 1.95f : 1.45f))
                : (realm >= 3 ? 0.88f : (realm == 2 ? 0.58f : 0.42f));

            // 轨 1（V4 黑金猴哥 V16 精确帧锁重劈）：由动画触地帧 HasCurrentRuyiReachedImpact 0ms 驱动体积爆发，严禁半空提前炸特效！
            if (useV4Track)
            {
                float v4LeadSec = realm >= 3 ? 1.18f : (realm == 2 ? 1.08f : 0.88f);
                if (hasAnimFocusTierInt && playerAnimator != null) playerAnimator.SetInteger("FocusTier", realm);
                if (hasAnimChargedTrigger && playerAnimator != null) playerAnimator.SetTrigger("ChargedSmash");
                StartCoroutine(DelayedImpactRoutine(realm, v4LeadSec));
                return;
            }

            // 轨 2（当前 Wukong_Tier2 原生挥棒动作）：精确在突刺 / 旋扫 / 重砸触击帧释放伤害与 3A 特效！
            if (travelCombat != null && travelCombat.PlayRuyiSizeShiftStrike(realm, () => ApplyRuyiImpactPayload(realm)))
                return;

            // 极端无 TravelCombat 兜底（如单元测试桩场景）
            ApplyRuyiImpactPayload(realm);
        }

        IEnumerator DelayedImpactRoutine(int realm, float leadSec)
        {
            var v4Ad = Zaomeng.Player.WukongV4RuntimeAdapter.Instance;
            if (v4Ad != null && v4Ad.IsUsingV4Hero)
            {
                // 0.000ms 逐帧锁定动画触地帧（HasCurrentRuyiReachedImpact），彻底杜绝「棍子还在半空、地上特效先炸」的穿帮！
                float elapsed = 0f;
                float maxWait = leadSec + 0.85f;
                yield return null;
                while (elapsed < maxWait)
                {
                    var ad = Zaomeng.Player.WukongV4RuntimeAdapter.Instance;
                    if (ad != null && ad.HasCurrentRuyiReachedImpact)
                        break;
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(leadSec);
            }
            ApplyRuyiImpactPayload(realm);
        }

        void ApplyRuyiImpactPayload(int realm)
        {
            float baseAtk = 26f * (playerStats != null ? playerStats.AttackMultiplier : 1f) * GourdBrewSystem.ActiveAttackMultiplier;
            float dmgMult = realm == 3 ? 2.95f : (realm == 2 ? 2.15f : 1.48f);
            float postureDmg = realm == 3 ? 78f : (realm == 2 ? 46f : 26f);
            float forwardReach = realm == 3 ? 3.8f : (realm == 2 ? 2.8f : 2.0f);
            float hitRadius = realm == 3 ? 6.2f : (realm == 2 ? 4.4f : 3.2f);

            if (realm == 1)
            {
                int t1 = SpellTalentCatalog.Rank(SpellTalentId.RuyiTier1);
                dmgMult *= 1f + t1 * 0.15f;
                postureDmg *= 1f + t1 * 0.15f;
            }
            else if (realm == 2)
            {
                hitRadius += SpellTalentCatalog.Rank(SpellTalentId.RuyiSweepRange) * 0.75f;
                dmgMult *= 1f + SpellTalentCatalog.Rank(SpellTalentId.RuyiSweepDmg) * 0.16f;
                postureDmg *= 1f + SpellTalentCatalog.Rank(SpellTalentId.RuyiSweepPoise) * 0.22f;
            }
            else if (realm >= 3)
            {
                dmgMult *= 1f + SpellTalentCatalog.Rank(SpellTalentId.RuyiApexDmg) * 0.18f;
                postureDmg *= 1f + SpellTalentCatalog.Rank(SpellTalentId.RuyiApexPoise) * 0.25f;
            }

            if (FieryEyesAbility.Instance != null)
                dmgMult *= FieryEyesAbility.Instance.ActiveDamageBonusMultiplier;

            float damage = baseAtk * dmgMult;

            var v4AdFwd = Zaomeng.Player.WukongV4RuntimeAdapter.Instance;
            Vector3 fwd = (v4AdFwd != null && v4AdFwd.IsUsingV4Hero)
                ? v4AdFwd.V4Forward
                : (travelCombat != null && travelCombat.AttackFacing.sqrMagnitude > 0.01f
                    ? travelCombat.AttackFacing
                    : transform.forward);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 slamCenter = transform.position + fwd * forwardReach;

            int hitCount = 0;
            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var e = mythList[i];
                if (e == null || e.IsDead || e.Health == null || !e.Health.IsAlive) continue;
                if (Vector3.Distance(slamCenter, e.transform.position) <= hitRadius)
                {
                    Vector3 hp = e.transform.position + Vector3.up * 1.2f;
                    e.Health.TakeDamage(new DamageInfo(damage, hp, fwd * (7f + realm * 3.8f), gameObject, heavy: true));
                    e.AddPostureDamage(postureDmg, realm >= 3 ? "破霄 · 擎天如意击破阵" : "如意变幻重击破势");
                    Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, fwd, realm >= 2 ? 2 : 1);
                    hitCount++;
                }
            }

            int legacyOvCount = Physics.OverlapSphereNonAlloc(slamCenter + Vector3.up * 0.9f, hitRadius, combatOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < legacyOvCount; i++)
            {
                var col = combatOverlapBuf[i];
                if (col == null) continue;
                var e = col.GetComponentInParent<TravelEnemyAI>();
                if (e == null || e.Health == null || !e.Health.IsAlive) continue;
                Vector3 hp = e.transform.position + Vector3.up * 1.2f;
                e.Health.TakeDamage(new DamageInfo(damage, hp, fwd * (7f + realm * 3.8f), gameObject, heavy: true));
                Vfx3AEffectsRuntime.SpawnStaffImpact3A(hp, fwd, realm >= 2 ? 2 : 1);
                hitCount++;
            }

            if (realm == 2 && hitCount > 0 && SpellTalentCatalog.Has(SpellTalentId.RuyiSweepSustain))
            {
                if (playerHealth != null && playerHealth.IsAlive) playerHealth.Heal(hitCount * 10f);
                if (playerMana != null) playerMana.Restore(hitCount * 8f);
            }

            var v4AdFx = Zaomeng.Player.WukongV4RuntimeAdapter.Instance;
            if (v4AdFx != null && v4AdFx.IsUsingV4Hero)
            {
                // V17 若 RuntimeAdapter 已在 0.000ms 同帧触发体积爆发，则不再重复或延迟 100ms 触发！
                if (!v4AdFx.HasCurrentRuyiVfxFired)
                    v4AdFx.TriggerV4HeavyImpactAt(slamCenter, realm);
            }
            else
            {
                Vfx.HeavySmash(slamCenter, Vector3.up, 1.45f + realm * 0.60f);
                if (realm >= 2) Vfx3AEffectsRuntime.SpawnCloudSlam3A(slamCenter);
            }
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(slamCenter, hitRadius + 0.35f, fwd, gameObject);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RuyiFinisher_Slam", realm >= 3 ? 0.92f : 0.70f, realm >= 3 ? 0.94f : 1.08f);
            Sfx.HeavyHit();
            CombatFeelJuice.TriggerChargedHit(fwd, realm);
            ChargedFocusStrikeReleased?.Invoke(realm);

            string strikeTitle = realm == 3 ? "破霄 · 擎天如意击！" : (realm == 2 ? "惊涛 · 如意横扫！" : "微澜 · 疾点挑击！");
            if (hitCount > 0 || realm >= 2)
                Toast.Show(strikeTitle, 1.35f);
        }

        static string GetRealmName(int realm)
        {
            if (realm >= 3) return "破霄";
            if (realm == 2) return "惊涛";
            if (realm == 1) return "微澜";
            return "潜息";
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            float s = InkGoldUI.FitScale;
            float syncedAlpha = Mathf.Max(hudFadeAlpha, HudImmersionCoordinator.GetCombatHudAlpha(playerHealth, null, chargingHeavy || FocusOrbs > 0) * (FocusOrbs > 0 || chargingHeavy ? 1f : 0.65f));
            if (syncedAlpha > 0.02f)
            {
                Rect talRect = HudImmersionCoordinator.GetTalismanCardRect(s);
                float rulerW = talRect.width;
                float rulerH = 12f * s;
                float baseX = talRect.x;
                float baseY = talRect.y - 22f * s;
                float a = syncedAlpha;
                float pct = SpiritPercent;
                int realm = FocusOrbs;

                InkGoldUI.DrawInkBrushBack(new Rect(baseX - 12f * s, baseY - 26f * s, rulerW + 24f * s, 48f * s),
                    new Color(0.016f, 0.024f, 0.030f, 0.60f * a));

                string header = chargingHeavy
                    ? $"大小随心 · {GetRealmName(Mathf.Max(1, currentChargeTier))}"
                    : $"如意斗意 · {GetRealmName(realm)}";
                Color headerCol = (chargingHeavy || realm >= 3)
                    ? new Color(1.0f, 0.84f, 0.36f, a)
                    : (realm >= 2 ? new Color(0.92f, 0.78f, 0.44f, 0.92f * a) : new Color(0.80f, 0.78f, 0.70f, 0.84f * a));
                InkGoldUI.DrawText(new Rect(baseX, baseY - 22f * s, rulerW, 18f * s),
                    header, InkGoldUI.ScrollFont, Mathf.RoundToInt(12.5f * s), headerCol, TextAnchor.MiddleCenter);

                float capW = 9f * s;
                Color goldCap = new Color(0.88f, 0.72f, 0.34f, (chargingHeavy ? 1.0f : 0.86f) * a);
                InkGoldUI.Fill(new Rect(baseX, baseY, capW, rulerH), goldCap);
                InkGoldUI.Fill(new Rect(baseX + rulerW - capW, baseY, capW, rulerH), goldCap);
                Color etch = new Color(0.16f, 0.12f, 0.06f, 0.75f * a);
                InkGoldUI.Fill(new Rect(baseX + capW - 2.5f * s, baseY, 1.2f * s, rulerH), etch);
                InkGoldUI.Fill(new Rect(baseX + rulerW - capW + 1.3f * s, baseY, 1.2f * s, rulerH), etch);

                Rect coreR = new Rect(baseX + capW + 1.5f * s, baseY + 2f * s, rulerW - capW * 2f - 3f * s, rulerH - 4f * s);
                InkGoldUI.Fill(coreR, new Color(0.08f, 0.10f, 0.12f, 0.86f * a));

                if (pct > 0.004f)
                {
                    Color fillCol = realm >= 3
                        ? new Color(1.0f, 0.78f, 0.24f, a)
                        : (realm == 2 ? new Color(0.90f, 0.68f, 0.28f, 0.95f * a) : new Color(0.56f, 0.76f, 0.72f, 0.92f * a));
                    if (chargingHeavy)
                    {
                        float shimmer = 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 14f);
                        fillCol = Color.Lerp(fillCol, new Color(1.0f, 0.92f, 0.56f, a), 0.35f * shimmer);
                    }
                    InkGoldUI.Fill(new Rect(coreR.x, coreR.y, coreR.width * pct, coreR.height), fillCol);
                }

                Color markCol = new Color(0.96f, 0.86f, 0.56f, 0.48f * a);
                InkGoldUI.Fill(new Rect(coreR.x + coreR.width * 0.333f, coreR.y - 1f * s, 1f, coreR.height + 2f * s), markCol);
                InkGoldUI.Fill(new Rect(coreR.x + coreR.width * 0.667f, coreR.y - 1f * s, 1f, coreR.height + 2f * s), markCol);
                InkGoldUI.DrawFadeHairline(new Rect(coreR.x, coreR.y, coreR.width, 1f), new Color(goldCap.r, goldCap.g, goldCap.b, 0.45f * a));
                InkGoldUI.DrawFadeHairline(new Rect(coreR.x, coreR.yMax - 1f, coreR.width, 1f), new Color(goldCap.r, goldCap.g, goldCap.b, 0.45f * a));
            }

            if (perfectDodgeFlashTimer > 0.02f)
            {
                float a = Mathf.Clamp01(perfectDodgeFlashTimer / 0.45f) * Mathf.Clamp01((1.15f - perfectDodgeFlashTimer) / 0.12f);
                Rect tag = new Rect(Screen.width * 0.5f - 90f * s, Screen.height * 0.62f, 180f * s, 40f * s);
                InkGoldUI.DrawText(tag, currentBannerLabel, InkGoldUI.BrushFont, Mathf.RoundToInt(32f * s),
                    new Color(InkGoldUI.GoldBright.r, InkGoldUI.GoldBright.g, InkGoldUI.GoldBright.b, a),
                    TextAnchor.MiddleCenter, FontStyle.Normal, true);
            }
        }
    }
}
