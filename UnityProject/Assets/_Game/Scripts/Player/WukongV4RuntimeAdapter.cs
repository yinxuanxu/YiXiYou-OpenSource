using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Map;

namespace Zaomeng.Player
{
    /// <summary>
    /// 《忆西游》悟空 V4 91 骨「终极 3A 运行时大脑」适配器（零基线侵入 · URP 14）：
    /// 1. 完整驱动 35+ 动作状态机（6 套多待机含转花棍/挠耳抖袍/斜倚长棍 + 1:1 黑悟空五连与劈棍重击 + 收招还棍 + 急停/转身/跳跃三段/死亡/土地庙打坐）；
    /// 2. 活猴微表情系统：自然随机眨眼、奔跑/蓄力皱眉微眯、火眼金睛熔金+颧骨眼眶反光、激战动态汗泽、100% 会话 D 口型驱动，以及 3D 眼睫毛 19 项 Blendshape 逐帧锁步同步；
    /// 3. 联动 WukongV4TailAndClothRuntime（视线先行 Look-At、情绪化尾巴 AI、独立呼吸与战后急喘、台阶 Foot IK、压弯侧倾、5 层 Cloth 风场）；
    /// 4. 联动 WukongV4CombatVfxRuntime（黑金炽焰挥棍刀光、重击火星气浪、如意变棍金光爆发、局部微顿帧与脚底轻尘，全零 Particle Assert！）。
    /// </summary>
    [DefaultExecutionOrder(15)]
    public sealed class WukongV4RuntimeAdapter : MonoBehaviour
    {
        public static WukongV4RuntimeAdapter Instance { get; private set; }

        public const string CandidateDirPrimary = "Assets/_Game/Models/Wukong_V4_Candidate";
        public const string CandidateDirSecondary = "Assets/_Game/Candidates/WukongV4_AAA";
        public const string CandidateResourcePathA = "Wukong_V4_Candidate/Wukong_V4_Hero_Candidate";
        public const string CandidateResourcePathB = "WukongV4_AAA/Wukong_V4_Hero_Candidate";

        /// <summary>31 项完整 3A Animator 参数契约清单（向下 100% 兼容原有 29 项，新增动态步频与连招节奏变速参数）。</summary>
        public static readonly string[] MappedAnimatorParamNames =
        {
            "Speed", "InAir", "CloudRide",
            "IsChargingRuyi", "FocusTier", "ChargedSmash", "PerfectDodge",
            "AttackCombo", "AttackTrigger",
            "SkillId", "SkillTrigger",
            "ParryTrigger", "HitLight", "HitHeavy",
            "IdleFlourish", "SprintStop", "DodgeBackflip", "SprintAttack", "AirPlunge", "IdleGroundRest",
            "IdleStaffSpin", "IdleEarScratch", "IdleStaffLean",
            "TurnLeft", "TurnRight", "LandLight", "LandHeavy",
            "IsDead", "IsShrineMeditating",
            "LocoSpeedMul", "ActionSpeedMul",
            "DoubleJump", "RunStart", "Pivot180"
        };

        [Header("候选热插拔开关（关闭或未找到候选资产时 100% 无损回落老 33 骨基线）")]
        public bool enableV4CandidateHotSwap = true;

        [Header("火眼金睛材质与嘴型权重")]
        [Range(0f, 3f)] public float maxFieryEyesIntensity = 2.4f;
        [Range(0f, 100f)] public float maxLipSyncWeight = 82f;

        public bool IsCandidateDetected { get; private set; }
        public bool IsUsingV4Hero { get; private set; }
        public string ActiveModeSummary => IsUsingV4Hero ? "Wukong_V4_91Bone_AAA_V7" : "Baseline_33Bone_Lossless";
        public float CurrentFieryEyesIntensity => fieryEyesIntensity;
        public float CurrentLipSyncEnvelope => smoothedLipEnv;
        public int MappedParamCount => MappedAnimatorParamNames.Length;
        public bool HasCurrentRuyiReachedImpact => activeRuyiImpactReached;
        public bool HasCurrentRuyiVfxFired => activeRuyiVfxFired;
        public bool IsInActiveRuyiStrike => activeRuyiTier > 0;
        public float CurrentRuyiNormalizedTime { get; private set; }
        public Vector3 V4Forward => v4Instance != null ? v4Instance.transform.forward : transform.forward;
        public void TriggerV4HeavyImpactAt(Vector3 worldPos, int tier)
        {
            if (vfxRuntime != null) vfxRuntime.TriggerHeavyImpact(worldPos, tier);
        }

        static readonly int PropFieryEyesIntensity = Shader.PropertyToID("_FieryEyesIntensity");
        static readonly int PropFieryCheekGlow = Shader.PropertyToID("_FieryCheekGlow");
        static readonly int PropDynamicSweat = Shader.PropertyToID("_DynamicSweat");
        static readonly int PropCamFadeEnable = Shader.PropertyToID("_WukongCamFadeEnable");
        static readonly int PropCamFadeParams = Shader.PropertyToID("_WukongCamFadeParams");
        static readonly int PropHeroFadeAnchor = Shader.PropertyToID("_WukongHeroFadeAnchor");

        static readonly int HashSpeed = Animator.StringToHash("Speed");
        static readonly int HashInAir = Animator.StringToHash("InAir");
        static readonly int HashCloudRide = Animator.StringToHash("CloudRide");
        static readonly int HashIsChargingRuyi = Animator.StringToHash("IsChargingRuyi");
        static readonly int HashFocusTier = Animator.StringToHash("FocusTier");
        static readonly int HashChargedSmash = Animator.StringToHash("ChargedSmash");
        static readonly int HashPerfectDodge = Animator.StringToHash("PerfectDodge");
        static readonly int HashAttackCombo = Animator.StringToHash("AttackCombo");
        static readonly int HashAttackTrigger = Animator.StringToHash("AttackTrigger");
        static readonly int HashSkillId = Animator.StringToHash("SkillId");
        static readonly int HashSkillTrigger = Animator.StringToHash("SkillTrigger");
        static readonly int HashParryTrigger = Animator.StringToHash("ParryTrigger");
        static readonly int HashHitLight = Animator.StringToHash("HitLight");
        static readonly int HashHitHeavy = Animator.StringToHash("HitHeavy");
        static readonly int HashIdleFlourish = Animator.StringToHash("IdleFlourish");
        static readonly int HashIdleGroundRest = Animator.StringToHash("IdleGroundRest");
        static readonly int HashIdleStaffSpin = Animator.StringToHash("IdleStaffSpin");
        static readonly int HashIdleEarScratch = Animator.StringToHash("IdleEarScratch");
        static readonly int HashIdleStaffLean = Animator.StringToHash("IdleStaffLean");
        static readonly int HashSprintStop = Animator.StringToHash("SprintStop");
        static readonly int HashDodgeBackflip = Animator.StringToHash("DodgeBackflip");
        static readonly int HashSprintAttack = Animator.StringToHash("SprintAttack");
        static readonly int HashAirPlunge = Animator.StringToHash("AirPlunge");
        static readonly int HashTurnLeft = Animator.StringToHash("TurnLeft");
        static readonly int HashTurnRight = Animator.StringToHash("TurnRight");
        static readonly int HashLandLight = Animator.StringToHash("LandLight");
        static readonly int HashLandHeavy = Animator.StringToHash("LandHeavy");
        static readonly int HashIsDead = Animator.StringToHash("IsDead");
        static readonly int HashIsShrineMeditating = Animator.StringToHash("IsShrineMeditating");
        static readonly int HashLocoSpeedMul = Animator.StringToHash("LocoSpeedMul");
        static readonly int HashActionSpeedMul = Animator.StringToHash("ActionSpeedMul");
        static readonly int HashDoubleJump = Animator.StringToHash("DoubleJump");
        static readonly int HashRunStart = Animator.StringToHash("RunStart");
        static readonly int HashPivot180 = Animator.StringToHash("Pivot180");
        static readonly int StateJumpTakeoffHash = Animator.StringToHash("Jump_Takeoff");
        static readonly int StateDoubleJumpHash = Animator.StringToHash("DoubleJump_Somersault");
        static readonly int StateLandLightHash = Animator.StringToHash("Jump_Land_Light");
        static readonly int StateLandHeavyHash = Animator.StringToHash("Jump_Land_Heavy");
        static readonly int StateSprintStopHash = Animator.StringToHash("Sprint_Stop");

        static readonly int[] StateComboHashes =
        {
            Animator.StringToHash("08_Light_Combo1_HorizSweep"),
            Animator.StringToHash("09_Light_Combo2_RisingSweep"),
            Animator.StringToHash("10_Light_Combo3_SpinSweep"),
            Animator.StringToHash("11_Light_Combo4_ForwardThrust"),
            Animator.StringToHash("12_Light_Combo5_LeapHeavySmash"),
        };
        static readonly int[] StateRuyiHashes =
        {
            Animator.StringToHash("16_Ruyi_Tier1_Weilan"),
            Animator.StringToHash("17_Ruyi_Tier2_Jingtao"),
            Animator.StringToHash("18_Ruyi_Tier3_Poxiao"),
        };
        static readonly int[] StateSkillHashes =
        {
            Animator.StringToHash("23_Skill_E_FlameDash"),
            Animator.StringToHash("24_Skill_Q_EyeBeam"),
            Animator.StringToHash("25_Skill_R_FlameStorm"),
            Animator.StringToHash("26_Skill_F_SeventyTwo"),
            Animator.StringToHash("27_Skill_T_FireDemonSlash"),
            Animator.StringToHash("28_Skill_G_CloudSomersault"),
        };
        static readonly int StateSprintAttackHash = Animator.StringToHash("Sprint_ThrustStrike");
        static readonly int StateAirPlungeHash = Animator.StringToHash("Air_PlungeSmash");
        static readonly int StateDodgeBackflipHash = Animator.StringToHash("Dodge_Backflip");
        static readonly int StatePerfectDodgeHash = Animator.StringToHash("PerfectDodge_Shadow");

        TravelCombat travelCombat;
        TravelController travel;
        Motor3D motor;
        Damageable health;
        StaffFocusStanceSystem focusSys;
        WukongFacialController facialCtrl;
        FieryEyesAbility fieryEyes;
        CloudSomersaultController cloudCtrl;

        GameObject v4Instance;
        Animator v4Animator;
        bool[] validParamFlags;

        SkinnedMeshRenderer activeFaceSmr;
        SkinnedMeshRenderer activeLashSmr;
        int idxJawOpen = -1, idxMouthA = -1, idxMouthO = -1, idxFierce = -1, idxBrowFurrow = -1;
        int idxBlinkL = -1, idxBlinkR = -1, idxSquintL = -1, idxSquintR = -1, idxSmirkR = -1;
        int[] lashToFaceIndexMap;

        Renderer[] eyeRenderers;
        MaterialPropertyBlock eyeMpb;
        Cloth capeCloth;
        Transform v4HeadTr;
        WukongV4TailAndClothRuntime tailClothRuntime;
        WukongV4CombatVfxRuntime vfxRuntime;

        Vector3 prevPos;
        Vector3 smoothedVel;
        bool hasPrevPos;
        float prevYaw;
        float prevHorizSpeed;
        float prevVerticalSpeed;
        Vector3 prevRunDir;
        float runStartCooldown;
        float pivot180Cooldown;
        float doubleJumpCooldown;
        bool pendingDoubleJumpEvent;
        float v4FootLocalY;
        float smoothedGroundLiftY;
        float airborneTimer;
        bool wasInAir;
        bool wasDodging;
        bool wasSprintingFast;
        float airPeakY;
        float idleSeconds;
        float nextIdleTriggerTime = 7.8f;
        int idleVariantIndex;
        float turnInPlaceCooldown;
        int lastAttackAction;
        float prevActionPhase;
        bool combo5ImpactVfxFired;
        float chargedSmashGuardTimer;
        bool wasChargingRuyi;
        int lastChargingTier;
        float lastChargingHeldSec;
        int activeRuyiTier;
        float activeRuyiElapsed;
        float activeRuyiLeadSec;
        float activeRuyiLockDur;
        float activeRuyiTotalDur;
        bool activeRuyiImpactReached;
        bool activeRuyiVfxFired;
        float activeRuyiHitstopTimer;
        bool activeRuyiTrailFired;
        float currentActionSpeedMul = 1.0f;
        float activeStrikeSpeedMul = 1.65f;
        float fieryEyesIntensity;
        float dynamicSweat;
        float smoothedLipEnv;
        float hurtClenchTimer;
        float roarPulseTimer;
        float postCombatTimer;
        bool wasAttacking;
        bool manualShrineOverride;
        int baselineGuardFrames;
        int lastWatchedChildCount = -1;

        // V12: Unified 1:1 Black Myth 5-hit combat pacing + matched footwork lunge (100% restored on legacy fallback!)
        bool v4PacingApplied;
        float[] origComboDuration;
        float[] origComboLunge;
        int[] origComboTransitionFrames;

        // Blink state
        float nextBlinkTimer = 2.8f;
        float blinkProgress = -1f;
        bool pendingDoubleBlink;

        // Enemy proximity LookAt / Tail AI cache (zero per-frame allocations)
        float enemyScanTimer;
        Transform nearestEnemyTr;
        bool enemyInCombatRange;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            Shader.SetGlobalFloat(PropCamFadeEnable, 0f);
            Shader.SetGlobalVector(PropHeroFadeAnchor, Vector4.zero);
        }

        void Awake()
        {
            Instance = this;
            travelCombat = GetComponent<TravelCombat>();
            travel = GetComponent<TravelController>();
            motor = GetComponent<Motor3D>();
            health = GetComponent<Damageable>();
            focusSys = GetComponent<StaffFocusStanceSystem>();
            facialCtrl = GetComponent<WukongFacialController>();
            fieryEyes = GetComponent<FieryEyesAbility>();
            cloudCtrl = GetComponent<CloudSomersaultController>();
            eyeMpb = new MaterialPropertyBlock();
            validParamFlags = new bool[MappedAnimatorParamNames.Length];

            var swapper = GetComponent<WukongV4PlayerVisualSwapper>();
            bool wantV4 = swapper != null ? swapper.useWukongV4Hero : enableV4CandidateHotSwap;
            if (wantV4 && ProbeCandidateAssetsExistOnDisk())
            {
                SuppressLegacyVisualsDeep(v4Root: null);
            }
        }

        public void SetShrineMeditate(bool active)
        {
            manualShrineOverride = active;
        }

        public void SyncFromVisualSwapper(bool v4Ready, GameObject swapperV4Instance)
        {
            enableV4CandidateHotSwap = v4Ready;
            if (swapperV4Instance != null)
                v4Instance = swapperV4Instance;
            IsUsingV4Hero = v4Ready && v4Instance != null;
            baselineGuardFrames = 0;
            lastWatchedChildCount = -1;
            if (IsUsingV4Hero)
            {
                v4Animator = v4Instance.GetComponentInChildren<Animator>(true);
                AlignV4FeetToPlayerCapsule(v4Instance.transform);
                CacheAnimatorFlags(v4Animator);
                CacheFaceAndClothTargets();
                SuppressLegacyVisualsDeep(v4Instance);
                ApplyV4BlackMythCombatPacing();
            }
            else
            {
                RestoreLegacyCombatPacing();
            }
        }

        void Start()
        {
            ProbeAndAttachCandidateReadOnly();
            CacheFaceAndClothTargets();
        }

        void OnEnable()
        {
            Instance = this;
            if (health != null) health.Damaged += HandlePlayerDamaged;
            if (travel != null) travel.DoubleJumpTriggered += HandleDoubleJumpTriggered;
            StaffFocusStanceSystem.ChargedFocusStrikeReleased += HandleRuyiChargedStrike;
            StaffFocusStanceSystem.PerfectDodgeTriggered += HandlePerfectDodge;
            IronBodyAbility.PerfectParryTriggered += HandlePerfectParry;
        }

        void OnDisable()
        {
            Shader.SetGlobalFloat(PropCamFadeEnable, 0f);
            Shader.SetGlobalVector(PropHeroFadeAnchor, Vector4.zero);
            RestoreLegacyCombatPacing();
            if (health != null) health.Damaged -= HandlePlayerDamaged;
            if (travel != null) travel.DoubleJumpTriggered -= HandleDoubleJumpTriggered;
            StaffFocusStanceSystem.ChargedFocusStrikeReleased -= HandleRuyiChargedStrike;
            StaffFocusStanceSystem.PerfectDodgeTriggered -= HandlePerfectDodge;
            IronBodyAbility.PerfectParryTriggered -= HandlePerfectParry;
        }

        void HandleDoubleJumpTriggered()
        {
            pendingDoubleJumpEvent = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool ProbeCandidateAssetsExistOnDisk()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string p1 = Path.Combine(projectRoot, CandidateDirPrimary);
            string p2 = Path.Combine(projectRoot, CandidateDirSecondary);
            if (Directory.Exists(p1) && Directory.GetFiles(p1, "*.prefab", SearchOption.AllDirectories).Length > 0)
                return true;
            if (Directory.Exists(p2) && Directory.GetFiles(p2, "*.prefab", SearchOption.AllDirectories).Length > 0)
                return true;
            if (Resources.Load<GameObject>(CandidateResourcePathA) != null || Resources.Load<GameObject>(CandidateResourcePathB) != null)
                return true;
            return false;
        }

        void ProbeAndAttachCandidateReadOnly()
        {
            IsCandidateDetected = ProbeCandidateAssetsExistOnDisk();

            for (int i = 0; i < transform.childCount; i++)
            {
                var ch = transform.GetChild(i);
                if (ch != null && ch.name.IndexOf("Wukong_V4", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    v4Instance = ch.gameObject;
                    IsCandidateDetected = true;
                    break;
                }
            }

            if (v4Instance == null && enableV4CandidateHotSwap)
            {
                var prefab = Resources.Load<GameObject>(CandidateResourcePathA)
                          ?? Resources.Load<GameObject>(CandidateResourcePathB);
                if (prefab != null)
                {
                    v4Instance = Instantiate(prefab, transform, false);
                    v4Instance.name = "Wukong_V4_Hero_Candidate";
                    v4Instance.transform.localPosition = Vector3.zero;
                    v4Instance.transform.localRotation = Quaternion.identity;
                    IsCandidateDetected = true;
                }
            }

            if (v4Instance != null && enableV4CandidateHotSwap)
            {
                IsUsingV4Hero = true;
                v4Instance.SetActive(true);
                AlignV4FeetToPlayerCapsule(v4Instance.transform);
                v4Animator = v4Instance.GetComponentInChildren<Animator>(true);
                AlignV4FeetToPlayerCapsule(v4Instance.transform);
                CacheAnimatorFlags(v4Animator);
                SuppressLegacyVisualsDeep(v4Instance);
                ApplyV4BlackMythCombatPacing();
                if (travel != null) travel.modelYawOffset = 0f;
            }
            else
            {
                IsUsingV4Hero = false;
                RestoreLegacyCombatPacing();
                v4Animator = GetComponentInChildren<Animator>(true);
                CacheAnimatorFlags(v4Animator);
            }
        }

        void ApplyV4BlackMythCombatPacing()
        {
            if (v4PacingApplied || travelCombat == null) return;
            origComboDuration = travelCombat.comboDuration != null ? (float[])travelCombat.comboDuration.Clone() : null;
            origComboLunge = travelCombat.comboLunge != null ? (float[])travelCombat.comboLunge.Clone() : null;
            origComboTransitionFrames = travelCombat.comboTransitionFrames != null ? (int[])travelCombat.comboTransitionFrames.Clone() : null;
            // V46/V47 1:1 纯血黑神话五连击精准时长与零滑步前冲速度（全部 5 段均为 60fps 精雕，精确咬合 v47_combo_active_cuts_30fps [19,26,26,38,48]！）
            travelCombat.useCustomComboDurations = true;
            travelCombat.comboDuration = new float[] { 0.63f, 0.87f, 0.87f, 1.27f, 1.60f };
            travelCombat.comboLunge = new float[] { 3.70f, 4.48f, 6.65f, 6.35f, 8.35f };
            travelCombat.comboTransitionFrames = new int[] { 19, 26, 26, 38, 48 };
            v4PacingApplied = true;
        }

        void RestoreLegacyCombatPacing()
        {
            if (!v4PacingApplied || travelCombat == null) return;
            travelCombat.useCustomComboDurations = false;
            if (origComboDuration != null) travelCombat.comboDuration = (float[])origComboDuration.Clone();
            if (origComboLunge != null) travelCombat.comboLunge = (float[])origComboLunge.Clone();
            if (origComboTransitionFrames != null) travelCombat.comboTransitionFrames = (int[])origComboTransitionFrames.Clone();
            v4PacingApplied = false;
        }

        void AlignV4FeetToPlayerCapsule(Transform v4Tr)
        {
            float footLocalY = 0f;
            var cc = GetComponent<CharacterController>();
            if (cc != null)
                footLocalY = cc.center.y - Mathf.Max(cc.height * 0.5f, cc.radius);
            else
            {
                var cap = GetComponent<CapsuleCollider>();
                if (cap != null)
                    footLocalY = cap.center.y - Mathf.Max(cap.height * 0.5f, cap.radius);
            }
            // V52 精准对齐 CharacterController 胶囊底面，严禁再硬减 -0.032f 把猴哥靴底压进石板地底！
            v4FootLocalY = (footLocalY < -0.05f && footLocalY > -1.5f) ? footLocalY : 0f;
            v4Tr.localPosition = new Vector3(0f, v4FootLocalY, 0f);
        }

        void SuppressLegacyVisualsDeep(GameObject v4Root)
        {
            var nativeVis = GetComponent<WukongNativeVisual>();
            if (nativeVis != null && nativeVis.enabled) nativeVis.enabled = false;
            var staffVis = GetComponent<StaffVisual>();
            if (staffVis != null && staffVis.enabled) staffVis.enabled = false;
            var mixamo = GetComponent<MixamoLocomotion>();
            if (mixamo != null && mixamo.enabled) mixamo.enabled = false;
            if (facialCtrl != null && facialCtrl.enabled) facialCtrl.enabled = false;
            var poses = GetComponentsInChildren<WukongPose>(true);
            for (int i = 0; i < poses.Length; i++)
            {
                if (poses[i] != null && poses[i].enabled) poses[i].enabled = false;
            }
            if (travel != null && Mathf.Abs(travel.modelYawOffset) > 0.01f)
                travel.modelYawOffset = 0f;

            var volSkins = GetComponentsInChildren<WukongVolumeSkin>(true);
            for (int i = 0; i < volSkins.Length; i++)
            {
                var vs = volSkins[i];
                if (vs == null) continue;
                if (v4Root != null && vs.transform.IsChildOf(v4Root.transform)) continue;
                if (vs.enabled) vs.enabled = false;
            }

            var allTr = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTr.Length; i++)
            {
                var tr = allTr[i];
                if (tr == null || tr == transform) continue;
                if (v4Root != null && tr.IsChildOf(v4Root.transform)) continue;
                string n = tr.name;
                if (n == "Preserve Volume Surface" || n == "Wukong Native" || n == "Wukong Native Attack")
                {
                    if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                }
            }

            if (v4Root != null)
            {
                var allRenderers = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    var r = allRenderers[i];
                    if (r == null) continue;
                    if (r.transform.IsChildOf(v4Root.transform)) continue;
                    if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                    if (r.GetComponentInParent<Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig>(true)) continue;
                    if (r.enabled) r.enabled = false;
                    if (!r.forceRenderingOff) r.forceRenderingOff = true;
                }
            }
        }

        void CacheAnimatorFlags(Animator anim)
        {
            if (validParamFlags == null || validParamFlags.Length != MappedAnimatorParamNames.Length)
                validParamFlags = new bool[MappedAnimatorParamNames.Length];
            for (int i = 0; i < validParamFlags.Length; i++) validParamFlags[i] = false;
            if (anim == null || anim.runtimeAnimatorController == null) return;
            var ps = anim.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                for (int k = 0; k < MappedAnimatorParamNames.Length; k++)
                {
                    if (ps[i].name == MappedAnimatorParamNames[k])
                    {
                        validParamFlags[k] = true;
                        break;
                    }
                }
            }
        }

        void CacheFaceAndClothTargets()
        {
            Transform searchRoot = v4Instance != null ? v4Instance.transform : transform;
            activeFaceSmr = null;
            activeLashSmr = null;
            var smrs = searchRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var r = smrs[i];
                if (r == null || r.sharedMesh == null || r.sharedMesh.blendShapeCount < 8) continue;
                if (r.name.IndexOf("Eyelash", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    activeLashSmr = r;
                }
                else if (activeFaceSmr == null)
                {
                    activeFaceSmr = r;
                    var fm = r.sharedMesh;
                    idxJawOpen = fm.GetBlendShapeIndex("JawOpen");
                    idxMouthA = fm.GetBlendShapeIndex("Mouth_A");
                    idxMouthO = fm.GetBlendShapeIndex("Mouth_O");
                    idxFierce = fm.GetBlendShapeIndex("MouthFierce");
                    idxBrowFurrow = fm.GetBlendShapeIndex("BrowFurrow");
                    idxBlinkL = fm.GetBlendShapeIndex("EyeBlink_L");
                    idxBlinkR = fm.GetBlendShapeIndex("EyeBlink_R");
                    idxSquintL = fm.GetBlendShapeIndex("EyeSquint_L");
                    idxSquintR = fm.GetBlendShapeIndex("EyeSquint_R");
                    idxSmirkR = fm.GetBlendShapeIndex("MouthSmirk_R");
                }
            }

            if (activeFaceSmr != null && activeLashSmr != null)
            {
                var fm = activeFaceSmr.sharedMesh;
                var lm = activeLashSmr.sharedMesh;
                lashToFaceIndexMap = new int[lm.blendShapeCount];
                for (int li = 0; li < lm.blendShapeCount; li++)
                    lashToFaceIndexMap[li] = fm.GetBlendShapeIndex(lm.GetBlendShapeName(li));
            }

            eyeRenderers = searchRoot.GetComponentsInChildren<Renderer>(true);
            capeCloth = searchRoot.GetComponentInChildren<Cloth>(true);
            v4HeadTr = null;
            foreach (var tr in searchRoot.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "Head") { v4HeadTr = tr; break; }
            }
            tailClothRuntime = searchRoot.GetComponentInChildren<WukongV4TailAndClothRuntime>(true);
            vfxRuntime = searchRoot.GetComponentInChildren<WukongV4CombatVfxRuntime>(true);
            if (vfxRuntime == null && v4Instance != null && Application.isPlaying)
                vfxRuntime = v4Instance.AddComponent<WukongV4CombatVfxRuntime>();
        }

        void HandlePlayerDamaged(DamageInfo info)
        {
            hurtClenchTimer = 0.42f;
            dynamicSweat = Mathf.Min(0.65f, dynamicSweat + 0.14f);
            if (!IsUsingV4Hero || v4Animator == null) return;
            bool attackingNow = travelCombat != null && travelCombat.IsAttacking;
            if (info.heavy && HasParam(13)) v4Animator.SetTrigger(HashHitHeavy);
            else if (!attackingNow && HasParam(12)) v4Animator.SetTrigger(HashHitLight);
        }

        void HandleRuyiChargedStrike(int tier)
        {
            int tClamped = Mathf.Clamp(tier, 1, 3);
            roarPulseTimer = 0.45f + tClamped * 0.12f;
            postCombatTimer = 2.6f;
            chargedSmashGuardTimer = 0.45f;
            dynamicSweat = Mathf.Min(0.75f, dynamicSweat + 0.22f);
            // V21: 砸地后绝不重新点亮刀光（彻底消灭 ruyismash f_039/f_048 回抬 C 形黄鱼钩脏尾！）
            if (vfxRuntime != null && !activeRuyiImpactReached)
                vfxRuntime.ActivateSwingTrail(0.32f, true);
            if (!IsUsingV4Hero || v4Animator == null) return;
            // 关键根治：StaffFocusStanceSystem 在松手后 leadSec (0.16s/0.24s) 精确砸地瞬间才触发本事件！
            // 严禁再 CrossFade(..., 0f) 把动画倒带回第 0 帧！若尚未处于对应重砸状态（如 F7 调试或处决触发），则直接跳至砸地瞬间 nt=0.28！
            int targetHash = StateRuyiHashes[tClamped - 1];
            var curSt = v4Animator.GetCurrentAnimatorStateInfo(0);
            var nxtSt = v4Animator.GetNextAnimatorStateInfo(0);
            bool alreadyInSmash = curSt.shortNameHash == targetHash || nxtSt.shortNameHash == targetHash;
            if (!alreadyInSmash && v4Animator.HasState(0, targetHash))
            {
                float ruyiImpFallback = tClamped == 1 ? 0.344f : (tClamped == 2 ? 0.400f : 0.412f);
                activeRuyiTier = tClamped;
                activeRuyiLeadSec = tClamped >= 3 ? 0.88f : (tClamped == 2 ? 0.74f : 0.52f);
                activeRuyiElapsed = activeRuyiLeadSec;
                activeRuyiLockDur = tClamped >= 3 ? 1.55f : (tClamped == 2 ? 1.32f : 1.02f);
                activeRuyiTotalDur = tClamped >= 3 ? 2.35f : (tClamped == 2 ? 2.05f : 1.68f);
                currentActionSpeedMul = 1.00f;
                if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                v4Animator.CrossFadeInFixedTime(targetHash, 0.08f, 0, Mathf.Max(0.05f, ruyiImpFallback - 0.04f));
            }
        }

        void HandlePerfectDodge(Vector3 pos)
        {
            if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 10);
            if (!IsUsingV4Hero || v4Animator == null) return;
            activeStrikeSpeedMul = 1.30f;
            currentActionSpeedMul = 1.30f;
            if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
            if (v4Animator.HasState(0, StatePerfectDodgeHash))
                v4Animator.CrossFadeInFixedTime(StatePerfectDodgeHash, 0.08f, 0, 0f);
            else if (HasParam(6))
                v4Animator.SetTrigger(HashPerfectDodge);
            else if (HasParam(16))
                v4Animator.SetTrigger(HashDodgeBackflip);
        }

        void HandlePerfectParry(Vector3 pos)
        {
            roarPulseTimer = 0.35f;
            if (vfxRuntime != null) vfxRuntime.TriggerHeavyImpact(pos, 1);
            if (!IsUsingV4Hero || v4Animator == null) return;
            if (HasParam(11)) v4Animator.SetTrigger(HashParryTrigger);
        }

        bool HasParam(int idx)
        {
            return validParamFlags != null && idx >= 0 && idx < validParamFlags.Length && validParamFlags[idx];
        }

        void Update()
        {
            if (!IsUsingV4Hero || v4Animator == null || v4Instance == null || !v4Instance.activeInHierarchy) return;
            if (Time.deltaTime <= 0.0001f) return;
            bool isDead = health != null && !health.IsAlive;
            bool isAttacking = travelCombat != null && travelCombat.IsAttacking;
            bool isDodging = travel != null && travel.IsDodging;
            bool isSprinting = travel != null && travel.IsSprinting;
            bool onCloud = cloudCtrl != null && cloudCtrl.IsFlying;
            bool inAir = motor != null && !motor.IsGrounded && (motor.VerticalSpeed > 1.2f || airborneTimer >= 0.18f);
            SyncDodgeAndCombatTriggers(isAttacking, isDodging, isSprinting, inAir, onCloud, isDead);
        }

        void SyncDodgeAndCombatTriggers(bool isAttacking, bool isDodging, bool isSprinting, bool inAir, bool onCloud, bool isDead)
        {
            if (v4Animator == null || v4Instance == null) return;

            if (isDodging && !wasDodging && !isDead && !onCloud)
            {
                // V52 按 Shift 闪身改为零转身 1:1 黑悟空「闪身」滑步（PerfectDodge_Shadow），彻底消灭按 Shift 原地转圈转身！
                activeStrikeSpeedMul = 1.45f;
                currentActionSpeedMul = 1.45f;
                if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 4);
                if (v4Animator.HasState(0, StatePerfectDodgeHash))
                    v4Animator.CrossFadeInFixedTime(StatePerfectDodgeHash, 0.06f, 0, 0.02f);
                else if (v4Animator.HasState(0, StateDodgeBackflipHash))
                    v4Animator.CrossFadeInFixedTime(StateDodgeBackflipHash, 0.085f, 0, 0.02f);
                else if (HasParam(16))
                    v4Animator.SetTrigger(HashDodgeBackflip);
            }
            wasDodging = isDodging;

            if (isAttacking && !isDead)
            {
                int act = travelCombat.CurrentAction;
                float actPhase = travelCombat.ActionPhase01;
                bool restartedSame = act == lastAttackAction && act > 0 && (actPhase + 0.35f < prevActionPhase);
                if ((act != lastAttackAction || restartedSame) && chargedSmashGuardTimer <= 0f)
                {
                    lastAttackAction = act;
                    Vector3 atkFwd = v4Instance.transform.forward;
                    if ((act >= 1 && act <= 3) || act == TravelCombat.FinisherAction || act == TravelCombat.ThrustAction)
                    {
                        int comboIdx = act == TravelCombat.FinisherAction ? 5 : (act == TravelCombat.ThrustAction ? 4 : Mathf.Clamp(act, 1, 3));
                        combo5ImpactVfxFired = false;
                        if (vfxRuntime != null)
                        {
                            // V18 全五连完整墨金刀光覆窗：Hits 1-4 覆盖整段挥击与 360° 旋棍，Hit 5 由下方精准下劈窗点火并在触石 0ms 洁净熄弧！
                            if (comboIdx < 5)
                            {
                                float[] trailDurs = { 0.44f, 0.68f, 0.70f, 1.05f };
                                vfxRuntime.ActivateSwingTrail(trailDurs[comboIdx - 1], comboIdx >= 3 || inAir);
                            }
                            else
                            {
                                // V46 Hit 5 腾空反弓阶段不提前亮脏尾，交由下方 f18..f29 雷霆下劈精准点火！
                                vfxRuntime.StopSwingTrailSmooth();
                            }
                        }

                        if ((inAir || travelCombat.IsAerialSmash) && v4Animator.HasState(0, StateAirPlungeHash))
                        {
                            activeStrikeSpeedMul = 1.40f;
                            currentActionSpeedMul = activeStrikeSpeedMul;
                            if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                            v4Animator.CrossFadeInFixedTime(StateAirPlungeHash, 0.085f, 0, 0.02f);
                        }
                        else if (isSprinting && comboIdx == 1 && v4Animator.HasState(0, StateSprintAttackHash))
                        {
                            activeStrikeSpeedMul = 1.35f;
                            currentActionSpeedMul = activeStrikeSpeedMul;
                            if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                            v4Animator.CrossFadeInFixedTime(StateSprintAttackHash, 0.095f, 0, 0.02f);
                        }
                        else
                        {
                            // V46 全部 5 段均已按 60fps 1:1 黑神话原速无缝精雕（1.00x），与 comboDuration 及 4 处 0.0° 接缝精确咬合！
                            float[] comboSpeeds = { 1.00f, 1.00f, 1.00f, 1.00f, 1.00f };
                            activeStrikeSpeedMul = comboSpeeds[comboIdx - 1];
                            currentActionSpeedMul = activeStrikeSpeedMul;
                            if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                            if (HasParam(7)) v4Animator.SetInteger(HashAttackCombo, comboIdx);

                            int stHash = StateComboHashes[comboIdx - 1];
                            float startNt = comboIdx == 1 ? 0.015f : 0.00f;
                            float fadeSec = comboIdx == 1 ? 0.065f : (comboIdx == 2 ? 0.045f : 0.055f);
                            if (v4Animator.HasState(0, stHash))
                                v4Animator.CrossFadeInFixedTime(stHash, fadeSec, 0, startNt);
                            else if (HasParam(8))
                                v4Animator.SetTrigger(HashAttackTrigger);
                        }
                    }
                    else if (act == 4)
                    {
                        // V52 E 烈焰闪：0.28s 化火隐身突进期间绝不播冗长怪动作与空挥刀光；
                        // 改为直接衔接干脆和谐的急停稳步收势（Sprint_Stop），现身即利落刹步归待机，按 WASD 0.08s 瞬切奔跑！
                        activeStrikeSpeedMul = 1.15f;
                        currentActionSpeedMul = activeStrikeSpeedMul;
                        if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                        if (vfxRuntime != null) vfxRuntime.StopSwingTrailSmooth();
                        if (tailClothRuntime != null) tailClothRuntime.ResetAllXPBDClothsToSkinnedPose();
                        if (v4Animator.HasState(0, StateSprintStopHash))
                            v4Animator.CrossFadeInFixedTime(StateSprintStopHash, 0.06f, 0, 0.05f);
                    }
                    else if (act >= 5 && act <= 9)
                    {
                        int skillId = Mathf.Clamp(act - 3, 1, 6);
                        activeStrikeSpeedMul = 1.30f;
                        currentActionSpeedMul = activeStrikeSpeedMul;
                        if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                        if (vfxRuntime != null && act != 8) vfxRuntime.ActivateSwingTrail(0.55f, true);
                        if (HasParam(9)) v4Animator.SetInteger(HashSkillId, skillId);
                        int skHash = StateSkillHashes[skillId - 1];
                        if (v4Animator.HasState(0, skHash))
                            v4Animator.CrossFadeInFixedTime(skHash, 0.09f, 0, 0.03f);
                        else if (HasParam(10))
                            v4Animator.SetTrigger(HashSkillTrigger);
                    }
                }
                // V46 第五连（60fps 179f / 2.967s，砸地峰帧 f29@30fps = f58@60fps -> nt=0.326）下劈全弧点燃 + 砸地 0.000ms 同帧精确贴棍梢爆发！
                if (act == TravelCombat.FinisherAction && vfxRuntime != null && v4Animator != null)
                {
                    var st5 = v4Animator.GetCurrentAnimatorStateInfo(0);
                    if (st5.shortNameHash == StateComboHashes[4])
                    {
                        if (!combo5ImpactVfxFired && st5.normalizedTime >= 0.19f && st5.normalizedTime < 0.324f)
                            vfxRuntime.ActivateSwingTrail(0.45f, true);
                        if (!combo5ImpactVfxFired && st5.normalizedTime >= 0.324f)
                        {
                            combo5ImpactVfxFired = true;
                            vfxRuntime.StopSwingTrailSmooth();
                            Vector3 impPos = transform.position + v4Instance.transform.forward * 1.55f;
                            if (vfxRuntime.TryGetStaffTipWorldPosition(out Vector3 tipW))
                                impPos = new Vector3(tipW.x, v4Instance.transform.position.y, tipW.z);
                            vfxRuntime.TriggerHeavyImpact(impPos, 2);
                        }
                    }
                }
                prevActionPhase = actPhase;
            }
            else
            {
                lastAttackAction = 0;
                prevActionPhase = 0f;
            }
        }

        void LateUpdate()
        {
            // 3A 镜头近距全角色统一 Bayer 4x4 渐隐开关（以头胸中心统一锚点判距 -> 头部/发冠/围巾/战袍 100% 同步渐隐，绝不局部半透明穿帮！）
            bool enableCamDither = Application.isPlaying && !InkGoldUI.IsAnyModalOpen && !SkillLoadout.UIOpen && Time.timeScale > 0.001f;
            Shader.SetGlobalFloat(PropCamFadeEnable, enableCamDither ? 1f : 0f);
            Shader.SetGlobalVector(PropCamFadeParams, new Vector4(0.36f, 0.88f, 0f, 0f));
            Vector3 fadeAnchor = v4HeadTr != null
                ? (v4HeadTr.position - Vector3.up * 0.04f)
                : ((v4Instance != null ? v4Instance.transform.position : transform.position) + Vector3.up * 1.44f);
            Shader.SetGlobalVector(PropHeroFadeAnchor, new Vector4(fadeAnchor.x, fadeAnchor.y, fadeAnchor.z, 1f));
            float heroFloorY = v4Instance != null ? v4Instance.transform.position.y : transform.position.y;
            Shader.SetGlobalFloat("_WukongHeroFloorY", heroFloorY);

            if (IsUsingV4Hero && v4Instance != null && v4Instance.activeInHierarchy)
            {
                baselineGuardFrames++;
                if (baselineGuardFrames <= 30 || transform.childCount != lastWatchedChildCount)
                {
                    lastWatchedChildCount = transform.childCount;
                    SuppressLegacyVisualsDeep(v4Instance);
                }

                // 关键根因修复 #1（即使 Time.timeScale==0 打开行囊预览页时也即时执行！）：
                // 1:1 同步 TravelController / TravelCombat 旋转 travel.visualPivot 的真实朝向与楼梯平滑高度，
                // 彻底根治“猴哥不转身、往回跑成太空步倒滑、出招朝向错位”以及装备页立像歪斜！
                if (InkGoldUI.IsAnyModalOpen)
                {
                    v4Instance.transform.localRotation = Quaternion.identity;
                }
                else if (travel != null && travel.visualPivot != null && travel.visualPivot != v4Instance.transform)
                {
                    // V13 平滑朝向阻尼：消除 TravelCombat 切招硬切 visualPivot 导致的瞬拐抽搐，出招柔顺转向、奔跑精准跟手！
                    float targetYaw = travel.visualPivot.eulerAngles.y - travel.modelYawOffset;
                    Quaternion wantRot = Quaternion.Euler(0f, targetYaw, 0f);
                    float dtRot = Time.deltaTime;
                    if (dtRot <= 0.0001f || !hasPrevPos)
                    {
                        v4Instance.transform.rotation = wantRot;
                    }
                    else
                    {
                        bool inCombatSwing = (travelCombat != null && travelCombat.IsAttacking) || activeRuyiTier > 0;
                        float sharp = inCombatSwing ? 13.5f : 24.0f;
                        v4Instance.transform.rotation = Quaternion.Slerp(v4Instance.transform.rotation, wantRot, 1f - Mathf.Exp(-sharp * dtRot));
                    }
                }

                float stairY = motor != null ? motor.PresentationYOffset : 0f;
                float wantLift = 0f;
                if (motor != null && motor.IsGrounded && !InkGoldUI.IsAnyModalOpen)
                {
                    Vector3 rayOrigin = transform.position + Vector3.up * 0.75f;
                    int mask = ~(1 << gameObject.layer);
                    if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit gHit, 1.35f, mask, QueryTriggerInteraction.Ignore)
                        && !(gHit.collider is CharacterController))
                    {
                        float curFootW = transform.position.y + v4FootLocalY + stairY;
                        float deltaG = (gHit.point.y + 0.006f) - curFootW;
                        // 仅在地面碰撞体高于胶囊底面 0..18cm 时平滑托起靴底（彻底杜绝陷地，绝不悬空！）
                        if (deltaG > 0f && deltaG < 0.18f)
                            wantLift = deltaG;
                    }
                }
                float liftDt = Time.deltaTime > 0.0001f ? Time.deltaTime : 1f / 60f;
                smoothedGroundLiftY = Mathf.Lerp(smoothedGroundLiftY, wantLift, 1f - Mathf.Exp(-18f * liftDt));
                v4Instance.transform.localPosition = new Vector3(0f, v4FootLocalY + stairY + smoothedGroundLiftY, 0f);
            }

            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (chargedSmashGuardTimer > 0f)
                chargedSmashGuardTimer = Mathf.Max(0f, chargedSmashGuardTimer - dt);

            float curYaw = (IsUsingV4Hero && v4Instance != null)
                ? v4Instance.transform.eulerAngles.y
                : transform.eulerAngles.y;
            float yawVel = 0f;
            if (hasPrevPos)
            {
                Vector3 rawVel = (transform.position - prevPos) / dt;
                if (rawVel.sqrMagnitude > 1600f) rawVel = Vector3.zero;
                smoothedVel = Vector3.Lerp(smoothedVel, rawVel, 1f - Mathf.Exp(-14f * dt));
                yawVel = Mathf.DeltaAngle(prevYaw, curYaw) / dt;
            }
            prevPos = transform.position;
            prevYaw = curYaw;
            hasPrevPos = true;

            // V22 优先采用 Motor3D 与“处于激活状态”的 TravelController 精准平面速度（当验证器禁用 TravelController 时绝不读取陈旧冻结速度导致待机披风 45° 强吹！）
            float measuredVel = new Vector2(smoothedVel.x, smoothedVel.z).magnitude;
            float horizSpeed = measuredVel;
            if (motor != null)
            {
                float targetSpd = motor.HorizontalSpeed;
                if (travel != null && travel.isActiveAndEnabled)
                    targetSpd = Mathf.Max(targetSpd, travel.CurrentSpeed);
                if (targetSpd < 0.04f && (travel == null || !travel.isActiveAndEnabled))
                    smoothedVel = Vector3.Lerp(smoothedVel, Vector3.zero, 1f - Mathf.Exp(-26f * dt));
                horizSpeed = targetSpd < 0.04f ? Mathf.Min(measuredVel * 0.35f, targetSpd) : Mathf.Lerp(measuredVel, targetSpd, 0.78f);
            }

            // 关键根因修复 #2（楼梯边缘离地防抖）：
            // 主动起跳（VerticalSpeed > 1.2f）零延迟播跳姿；下楼梯/过石缝导致的 < 0.18s 胶囊短暂离地绝不误切空中蜷腿！
            bool rawGrounded = motor == null || motor.IsGrounded;
            airborneTimer = rawGrounded ? 0f : (airborneTimer + dt);
            bool deliberateJump = motor != null && !motor.IsGrounded && motor.VerticalSpeed > 1.2f;
            bool inAir = motor != null && !motor.IsGrounded && (deliberateJump || airborneTimer >= 0.18f);

            bool onCloud = cloudCtrl != null && cloudCtrl.IsFlying;
            bool isAttacking = travelCombat != null && travelCombat.IsAttacking;
            bool isDodging = travel != null && travel.IsDodging;
            bool isSprinting = travel != null && travel.IsSprinting;
            bool isCharging = focusSys != null && focusSys.IsCharging;
            bool isDead = health != null && !health.IsAlive;
            bool isShrineOpen = manualShrineOverride || ShrineRestUI.IsOpen;

            // 战后急喘计时（连招/重击结束后的 2.5 秒自动触发真实胸廓急促喘息！）
            if (isAttacking || isCharging)
                postCombatTimer = 2.5f;
            else if (wasAttacking && !isAttacking)
                postCombatTimer = Mathf.Max(postCombatTimer, 2.4f);
            else if (postCombatTimer > 0f)
                postCombatTimer = Mathf.Max(0f, postCombatTimer - dt);
            wasAttacking = isAttacking;

            // 激战微汗积累与缓慢消退
            if (isAttacking || isCharging || horizSpeed > 5.0f)
                dynamicSweat = Mathf.MoveTowards(dynamicSweat, 0.58f, dt * 0.08f);
            else
                dynamicSweat = Mathf.MoveTowards(dynamicSweat, 0f, dt * 0.03f);

            // 扫描周围 14m 内敌方目标（每 0.4s 轻量刷新，供视线先行 & 情绪化警觉尾巴 AI 使用）
            UpdateNearestEnemyTarget(dt);

            // 关键根治：在右键松手释放蓄力大棍重击的第 0 帧立刻进入 Ruyi 重砸闭环！
            // 在 0..leadSec (0.16s / 0.24s) 精准锁步将 nt 从 0.02 推进至砸地峰帧 0.30（与 SFX3A_RuyiFinisher_Slam / 重击气浪 0ms 误差同步！），
            // 并在砸地后锁住 Speed=0 直至 ground-pin 余震完成（杜绝轻按 WASD 中途打断导致大棍子没打下去！）。
            if (isCharging && !isDead)
            {
                if (!wasChargingRuyi && IsUsingV4Hero && v4Animator != null)
                {
                    // V23 0延迟直切低伏猛虎蓄力态 `Ruyi_ChargeLoop`（彻底消除 ruyismash/f004..f016 僵直站立零蓄力架势！）
                    int chargeHash = Animator.StringToHash("Ruyi_ChargeLoop");
                    if (v4Animator.HasState(0, chargeHash))
                        v4Animator.CrossFadeInFixedTime(chargeHash, 0.08f, 0, 0f);
                }
                wasChargingRuyi = true;
                lastChargingTier = Mathf.Max(1, focusSys != null ? focusSys.ChargeTier : 1);
                lastChargingHeldSec += dt;
            }
            else if (wasChargingRuyi)
            {
                wasChargingRuyi = false;
                if (!isDead && lastChargingHeldSec >= 0.17f && lastChargingTier >= 1)
                {
                    int rt = Mathf.Clamp(lastChargingTier, 1, 3);
                    activeRuyiTier = rt;
                    activeRuyiElapsed = 0f;
                    activeRuyiImpactReached = false;
                    activeRuyiVfxFired = false;
                    activeRuyiHitstopTimer = 0f;
                    activeRuyiTrailFired = false;
                    // V47 1:1 蓄力劈棍三段重击（62f/76f/86f @ 30fps = 2.03/2.50/2.83s，精确砸地帧 f21/f30/f35 -> nt=0.344/0.400/0.412！）
                    activeRuyiLeadSec = rt >= 3 ? 0.88f : (rt == 2 ? 0.74f : 0.52f);
                    activeRuyiLockDur = rt >= 3 ? 1.55f : (rt == 2 ? 1.32f : 1.02f);
                    activeRuyiTotalDur = rt >= 3 ? 2.35f : (rt == 2 ? 2.05f : 1.68f);
                    CurrentRuyiNormalizedTime = 0f;
                    chargedSmashGuardTimer = activeRuyiLockDur;
                    if (IsUsingV4Hero && v4Animator != null && v4Animator.HasState(0, StateRuyiHashes[rt - 1]))
                    {
                        activeStrikeSpeedMul = 1.00f;
                        currentActionSpeedMul = 1.00f;
                        if (HasParam(4)) v4Animator.SetInteger(HashFocusTier, rt);
                        if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);
                        v4Animator.CrossFadeInFixedTime(StateRuyiHashes[rt - 1], 0.06f, 0, 0.00f);
                    }
                }
                lastChargingHeldSec = 0f;
            }
            if (activeRuyiTier == 0 && IsUsingV4Hero && v4Animator != null && !isDead)
            {
                var st0 = v4Animator.GetCurrentAnimatorStateInfo(0);
                var stN = v4Animator.GetNextAnimatorStateInfo(0);
                for (int rIdx = 0; rIdx < 3; rIdx++)
                {
                    bool hitCur = st0.shortNameHash == StateRuyiHashes[rIdx] && st0.normalizedTime < 0.18f;
                    bool hitNxt = v4Animator.IsInTransition(0) && stN.shortNameHash == StateRuyiHashes[rIdx];
                    if (hitCur || hitNxt)
                    {
                        int rt = rIdx + 1;
                        activeRuyiTier = rt;
                        activeRuyiElapsed = 0f;
                        activeRuyiImpactReached = false;
                        activeRuyiVfxFired = false;
                        activeRuyiHitstopTimer = 0f;
                        activeRuyiTrailFired = false;
                        activeRuyiLeadSec = rt >= 3 ? 0.88f : (rt == 2 ? 0.74f : 0.52f);
                        activeRuyiLockDur = rt >= 3 ? 1.55f : (rt == 2 ? 1.32f : 1.02f);
                        activeRuyiTotalDur = rt >= 3 ? 2.35f : (rt == 2 ? 2.05f : 1.68f);
                        CurrentRuyiNormalizedTime = 0f;
                        chargedSmashGuardTimer = activeRuyiLockDur;
                        activeStrikeSpeedMul = 1.00f;
                        currentActionSpeedMul = 1.00f;
                        break;
                    }
                }
            }
            bool isRuyiSlamLocked = false;
            if (activeRuyiTier > 0)
            {
                activeRuyiElapsed += dt;
                isRuyiSlamLocked = activeRuyiElapsed < activeRuyiLockDur;
                if (activeRuyiElapsed >= activeRuyiTotalDur || isDead)
                {
                    activeRuyiTier = 0;
                    activeRuyiImpactReached = false;
                    activeRuyiVfxFired = false;
                    CurrentRuyiNormalizedTime = 0f;
                    if (vfxRuntime != null) vfxRuntime.ApplyStaffScaleAndFloorSlide(0f);
                }
            }

            // 驱动 41 段动作状态机
            if (IsUsingV4Hero && v4Animator != null)
            {
                // 关键根因修复 #3：BlendTree 阈值 0.00(Idle) / 0.28(Walk) / 0.68(Run)
                // 普通 WASD 跑速 5.0m/s -> Speed = 0.78 -> 100% 纯血《黑神话》紧凑疾跑！
                // 出招/蓄力大棍砸地期间暂锁 Speed=0，确保连招与大棍砸地不被 WASD 误截断；砸地收势后立刻放开丝滑接跑！
                float rawSpeed01 = Mathf.Clamp01(horizSpeed / 6.4f);
                float animSpeedParam = (isAttacking || isDodging || isRuyiSlamLocked) ? 0f : rawSpeed01;
                if (HasParam(0)) v4Animator.SetFloat(HashSpeed, animSpeedParam);
                if (HasParam(1)) v4Animator.SetBool(HashInAir, inAir);
                if (HasParam(2)) v4Animator.SetBool(HashCloudRide, onCloud);
                if (HasParam(3)) v4Animator.SetBool(HashIsChargingRuyi, isCharging);
                if (HasParam(27)) v4Animator.SetBool(HashIsDead, isDead);
                if (HasParam(28)) v4Animator.SetBool(HashIsShrineMeditating, isShrineOpen && !isDead && !isAttacking);

                // V51 匹配 1:1 黑悟空 20f 奔跑节奏（普通跑 1.00x 原速，Shift 疾跑 1.22x，利落自然不滑步！）
                if (HasParam(29))
                {
                    float locoMul = horizSpeed < 0.25f ? 1.0f : (isSprinting ? 1.22f : Mathf.Lerp(0.95f, 1.04f, rawSpeed01));
                    v4Animator.SetFloat(HashLocoSpeedMul, locoMul);
                }

                // 关键根因修复 #4（V12 柔顺无橡皮筋音画相位同步）：
                // ① 蓄力劈棍重击（Tier 1/2/3）：0..leadSec (0.62/0.96/1.12s) 以 1.35x~1.85x 完整演完撑杆跃空与立劈，
                //    0ms 精准落点 V12 实测砸地帧 (0.437 / 0.410 / 0.390)，砸地后 1.00x 原速稳重拔棍起势！
                // ② 普攻五连击（Combo 1~5）：采用柔顺增益 (1.6f) + 窄速带 [0.86x..1.24x]，保留真人动捕原生加减速鞭打曲线，
                //    彻底消除强伺服带来的橡皮筋拉扯感！
                if (activeRuyiTier > 0 && !isDead)
                {
                    // V47 1:1 蓄力劈棍三段重击（62f/76f/86f，精准砸地帧 f21/f30/f35 -> ruyiImpNt = 0.344 / 0.400 / 0.412）+ 0.000ms 棍梢爆发！
                    var curSt = v4Animator.GetCurrentAnimatorStateInfo(0);
                    int wantHash = StateRuyiHashes[Mathf.Clamp(activeRuyiTier - 1, 0, 2)];
                    float ruyiImpNt = activeRuyiTier == 1 ? 0.344f : (activeRuyiTier == 2 ? 0.400f : 0.412f);
                    float nt = (curSt.shortNameHash == wantHash) ? curSt.normalizedTime : 0f;
                    CurrentRuyiNormalizedTime = nt;

                    // 覆盖最终下劈全弧（ruyiImpNt - 0.14 .. ruyiImpNt - 0.01）点燃 1.95m 黑金水墨劈天巨弧！
                    if (!activeRuyiTrailFired && nt >= ruyiImpNt - 0.14f && nt < ruyiImpNt)
                    {
                        activeRuyiTrailFired = true;
                        if (vfxRuntime != null) vfxRuntime.ActivateSwingTrail(0.55f, true);
                    }
                    // V47 砸地稳锚末期（ruyiImpNt+0.14..+0.25）在地面完成 2.40x -> 1.0x 回缩，随后单段起身收棍零晃动！
                    float shrinkStart = ruyiImpNt + 0.14f;
                    float shrink01 = (curSt.shortNameHash == wantHash && nt > shrinkStart) ? Mathf.Clamp01((nt - shrinkStart) / 0.11f) : 0f;
                    if (vfxRuntime != null) vfxRuntime.ApplyStaffScaleAndFloorSlide(shrink01);

                    if (!activeRuyiImpactReached && curSt.shortNameHash == wantHash && nt >= ruyiImpNt - 0.004f)
                    {
                        activeRuyiImpactReached = true;
                        activeRuyiHitstopTimer = activeRuyiTier >= 3 ? 0.060f : (activeRuyiTier == 2 ? 0.048f : 0.038f);
                        if (!activeRuyiVfxFired && vfxRuntime != null)
                        {
                            activeRuyiVfxFired = true;
                            vfxRuntime.StopSwingTrailSmooth();
                            float reach = activeRuyiTier >= 3 ? 3.85f : (activeRuyiTier == 2 ? 2.85f : 2.05f);
                            Vector3 fwdW = v4Instance != null ? v4Instance.transform.forward : transform.forward;
                            fwdW.y = 0f; if (fwdW.sqrMagnitude < 0.01f) fwdW = Vector3.forward; fwdW.Normalize();
                            Vector3 impPos = transform.position + fwdW * reach;
                            if (vfxRuntime.TryGetStaffTipWorldPosition(out Vector3 tipW))
                                impPos = new Vector3(tipW.x, v4Instance != null ? v4Instance.transform.position.y : transform.position.y, tipW.z);
                            vfxRuntime.TriggerHeavyImpact(impPos, activeRuyiTier);
                        }
                    }

                    if (activeRuyiHitstopTimer > 0f)
                    {
                        activeRuyiHitstopTimer -= dt;
                        currentActionSpeedMul = 0.08f; // 砸地触石瞬间 0.060s 干脆顿帧卡肉！
                    }
                    else if (curSt.shortNameHash == wantHash && nt >= ruyiImpNt - 0.14f && nt < ruyiImpNt)
                    {
                        currentActionSpeedMul = 1.48f; // 雷霆加速下劈，力量爆棚！
                    }
                    else if (curSt.shortNameHash == wantHash && nt < ruyiImpNt - 0.14f)
                    {
                        currentActionSpeedMul = 1.36f; // 利落干脆的撑杆跃空 + 翻转起势！
                    }
                    else
                    {
                        currentActionSpeedMul = 1.18f; // 稳重拔棍起势收招！
                    }
                }
                else if (isAttacking && !isDead)
                {
                    // V46 1:1 匹配 60fps 精雕五连击实测相位（WK_V4_08..12: 119/135/143/135/179f）
                    var curSt = v4Animator.GetCurrentAnimatorStateInfo(0);
                    int actNow = travelCombat != null ? travelCombat.CurrentAction : 1;
                    int cSlot = actNow == TravelCombat.FinisherAction ? 4
                              : (actNow == TravelCombat.ThrustAction ? 3 : Mathf.Clamp(actNow - 1, 0, 2));
                    float[] gpImpacts = { 0.500f, 0.520f, 0.520f, 0.620f, 0.646f };
                    float[] clipImpacts = { 0.203f, 0.239f, 0.225f, 0.418f, 0.326f };
                    float[] clipEnds = { 0.322f, 0.388f, 0.366f, 0.567f, 0.539f };
                    float gpP = Mathf.Clamp01(travelCombat.ActionPhase01);
                    float gpImp = gpImpacts[cSlot];
                    float clipImp = clipImpacts[cSlot];
                    float clipEnd = clipEnds[cSlot];

                    float targetNt = gpP <= gpImp
                        ? Mathf.Lerp(0.00f, clipImp, gpP / Mathf.Max(0.05f, gpImp))
                        : Mathf.Lerp(clipImp, clipEnd, (gpP - gpImp) / Mathf.Max(0.05f, 1f - gpImp));

                    float servoMul = activeStrikeSpeedMul;
                    if (!v4Animator.IsInTransition(0) && curSt.length > 0.25f && curSt.normalizedTime < 0.72f)
                    {
                        float phaseErr = targetNt - curSt.normalizedTime;
                        servoMul = activeStrikeSpeedMul + (phaseErr * curSt.length) * 0.90f;
                    }
                    currentActionSpeedMul = Mathf.Clamp(servoMul, activeStrikeSpeedMul * 0.90f, activeStrikeSpeedMul * 1.14f);
                }
                else
                {
                    float wantActMul = isDodging ? activeStrikeSpeedMul : 0.96f;
                    currentActionSpeedMul = Mathf.Lerp(currentActionSpeedMul, wantActMul, 1f - Mathf.Exp(-14f * dt));
                }
                if (HasParam(30)) v4Animator.SetFloat(HashActionSpeedMul, currentActionSpeedMul);

                // 同帧兜底触发（主触发已在 Update 0帧延迟完成）
                SyncDodgeAndCombatTriggers(isAttacking, isDodging, isSprinting, inAir, onCloud, isDead);

                // 一段跳零延迟切入（从待机/急停/折返/收招/落地任意地面态起跳 100% 首帧立刻跃空，绝不卡地面态！）
                if (deliberateJump && !wasInAir && !isAttacking && !isDodging && !onCloud && !isDead)
                {
                    if (v4Animator.HasState(0, StateJumpTakeoffHash))
                        v4Animator.CrossFadeInFixedTime(StateJumpTakeoffHash, 0.05f, 0, 0f);
                }

                // 真·二段跳检测（支持 TravelController.DoubleJumpTriggered 事件 + 空中垂速跃升兜底，直接 0.04s 切入齐天大圣凌空筋斗翻 + 筋斗云气环 VFX！）
                if (doubleJumpCooldown > 0f) doubleJumpCooldown -= dt;
                float curVertSpeed = motor != null ? motor.VerticalSpeed : smoothedVel.y;
                bool midAirImpulseJump = wasInAir && inAir && !onCloud && !isDead && (curVertSpeed > prevVerticalSpeed + 4.8f) && (curVertSpeed > 4.5f);
                if ((pendingDoubleJumpEvent || midAirImpulseJump) && inAir && !onCloud && !isDead && doubleJumpCooldown <= 0f)
                {
                    pendingDoubleJumpEvent = false;
                    doubleJumpCooldown = 0.25f;
                    if (vfxRuntime != null)
                        vfxRuntime.TriggerDoubleJumpCloudRing(v4Instance != null ? v4Instance.transform.position : transform.position);
                    if (v4Animator.HasState(0, StateDoubleJumpHash))
                        v4Animator.CrossFadeInFixedTime(StateDoubleJumpHash, 0.04f, 0, 0f);
                    else if (HasParam(31))
                        v4Animator.SetTrigger(HashDoubleJump);
                }
                else if (!inAir)
                {
                    pendingDoubleJumpEvent = false;
                }
                prevVerticalSpeed = curVertSpeed;

                // 高低落差双级落地检测（轻落 LandLight vs 高台重坠 3 点撑地 LandHeavy！）
                if (inAir && !onCloud)
                {
                    if (!wasInAir) airPeakY = transform.position.y;
                    else if (transform.position.y > airPeakY) airPeakY = transform.position.y;
                }
                else if (wasInAir && !inAir && !onCloud && !isDead)
                {
                    float dropH = airPeakY - transform.position.y;
                    if (dropH > 4.80f)
                    {
                        if (v4Animator.HasState(0, StateLandHeavyHash))
                            v4Animator.CrossFadeInFixedTime(StateLandHeavyHash, 0.06f, 0, 0f);
                        else if (HasParam(26))
                            v4Animator.SetTrigger(HashLandHeavy);
                        if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 14);
                    }
                    else if (dropH > 0.12f)
                    {
                        if (v4Animator.HasState(0, StateLandLightHash))
                            v4Animator.CrossFadeInFixedTime(StateLandLightHash, 0.06f, 0, 0f);
                        else if (HasParam(25))
                            v4Animator.SetTrigger(HashLandLight);
                        if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 7);
                    }
                }
                wasInAir = inAir;

                // 起跑启动 (Run_Start) & 奔跑急停折返 (Pivot_180) & 急刹收步 (Run_Stop / SprintStop)
                if (runStartCooldown > 0f) runStartCooldown -= dt;
                if (pivot180Cooldown > 0f) pivot180Cooldown -= dt;
                Vector3 curPlanarVel = new Vector3(smoothedVel.x, 0f, smoothedVel.z);
                if (curPlanarVel.sqrMagnitude > 2.2f * 2.2f)
                {
                    Vector3 curDir = curPlanarVel.normalized;
                    if (prevRunDir.sqrMagnitude > 0.5f && Vector3.Dot(prevRunDir, curDir) < -0.58f
                        && !inAir && !onCloud && !isAttacking && !isDodging && !isDead && pivot180Cooldown <= 0f && HasParam(33))
                    {
                        v4Animator.SetTrigger(HashPivot180);
                        if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 4);
                        pivot180Cooldown = 0.65f;
                    }
                    prevRunDir = curDir;
                }
                else if (horizSpeed < 0.8f)
                {
                    prevRunDir = Vector3.zero;
                }
                if (prevHorizSpeed < 0.35f && horizSpeed > 2.0f && !inAir && !onCloud && !isAttacking && !isDodging && !isDead && runStartCooldown <= 0f && HasParam(32))
                {
                    v4Animator.SetTrigger(HashRunStart);
                    runStartCooldown = 0.85f;
                }

                // 奔跑/疾跑松键急停收步（> 4.4m/s 松键触发干脆收步，彻底消除停步冰面滑步！）
                if (horizSpeed > 4.4f) wasSprintingFast = true;
                else if (horizSpeed < 0.8f && wasSprintingFast)
                {
                    wasSprintingFast = false;
                    bool noMoveWish = travel == null || !travel.MoveRequested;
                    if (noMoveWish && !inAir && !isDead && !isAttacking && !isDodging && HasParam(15))
                    {
                        v4Animator.SetTrigger(HashSprintStop);
                        if (vfxRuntime != null) vfxRuntime.EmitFootDust(transform.position, 4);
                    }
                }
                else if (horizSpeed < 3.0f)
                {
                    wasSprintingFast = false;
                }

                // 原地转身检测（静止急转 > 95°/s）
                if (turnInPlaceCooldown > 0f) turnInPlaceCooldown -= dt;
                if (horizSpeed < 0.20f && !inAir && !onCloud && !isAttacking && !isDodging && !isDead && !isShrineOpen && turnInPlaceCooldown <= 0f)
                {
                    if (yawVel < -95f && HasParam(23))
                    {
                        v4Animator.SetTrigger(HashTurnLeft);
                        turnInPlaceCooldown = 0.70f;
                    }
                    else if (yawVel > 95f && HasParam(24))
                    {
                        v4Animator.SetTrigger(HashTurnRight);
                        turnInPlaceCooldown = 0.70f;
                    }
                }

                // 6 套黑悟空休闲多待机随机轮播池（扛肩 / 拄棍 / 转花棍 / 挠耳抖袍 / 斜倚金箍棒）
                if (horizSpeed < 0.15f && !inAir && !onCloud && !isAttacking && !isDodging && !isCharging && !isDead && !isShrineOpen)
                {
                    idleSeconds += dt;
                    if (idleSeconds > nextIdleTriggerTime)
                    {
                        idleSeconds = 0f;
                        nextIdleTriggerTime = UnityEngine.Random.Range(7.5f, 10.8f);
                        TriggerNextIdleVariant();
                    }
                }
                else
                {
                    idleSeconds = 0f;
                }
            }
            prevHorizSpeed = horizSpeed;

            // 驱动活猴微表情 + 自然眨眼 + 3D 眼睫毛锁步 + 火眼金睛颧骨反光 + 动态汗泽
            UpdateFacialAndFieryEyes(dt, horizSpeed, isAttacking, isCharging, isShrineOpen, isDead);

            // 驱动生命力尾巴 AI / 呼吸喘息 / 台阶 Foot IK / 压弯侧倾 / 视线先行 & 九重天风场
            if (tailClothRuntime != null)
            {
                bool hasTgt = nearestEnemyTr != null && enemyInCombatRange;
                Vector3 tgtPos = hasTgt ? (nearestEnemyTr.position + Vector3.up * 1.35f) : Vector3.zero;
                bool anyCombatAttack = isAttacking || activeRuyiTier > 0;
                tailClothRuntime.SetRuntimeVitalityState(
                    !inAir, anyCombatAttack, enemyInCombatRange || anyCombatAttack, isCharging,
                    isShrineOpen, isDead, Mathf.Clamp01(postCombatTimer / 2.5f),
                    hasTgt, tgtPos);
            }
            UpdateWindAndClothField(horizSpeed, smoothedVel.y, inAir, onCloud);

            // 驱动零 Assert 黑金炽焰 VFX & 局部顿帧
            if (vfxRuntime != null)
                vfxRuntime.StepCombatVfx(dt, horizSpeed, !inAir, isCharging);
        }

        void TriggerNextIdleVariant()
        {
            int slot = idleVariantIndex % 5;
            idleVariantIndex++;
            if (slot == 0 && HasParam(20))
            {
                v4Animator.SetTrigger(HashIdleStaffSpin);
                if (vfxRuntime != null) vfxRuntime.ActivateSwingTrail(1.8f, false);
            }
            else if (slot == 1 && HasParam(14)) v4Animator.SetTrigger(HashIdleFlourish);
            else if (slot == 2 && HasParam(21)) v4Animator.SetTrigger(HashIdleEarScratch);
            else if (slot == 3 && HasParam(22)) v4Animator.SetTrigger(HashIdleStaffLean);
            else if (HasParam(19)) v4Animator.SetTrigger(HashIdleGroundRest);
            else if (HasParam(14)) v4Animator.SetTrigger(HashIdleFlourish);
        }

        void UpdateNearestEnemyTarget(float dt)
        {
            enemyScanTimer -= dt;
            if (enemyScanTimer > 0f) return;
            enemyScanTimer = 0.42f;
            nearestEnemyTr = null;
            enemyInCombatRange = false;
            float bestSq = 14f * 14f;
            var allDmg = FindObjectsOfType<Damageable>();
            Vector3 myPos = transform.position;
            for (int i = 0; i < allDmg.Length; i++)
            {
                var d = allDmg[i];
                if (d == null || d == health || !d.IsAlive || d.transform.IsChildOf(transform)) continue;
                float sq = (d.transform.position - myPos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    nearestEnemyTr = d.transform;
                    enemyInCombatRange = true;
                }
            }
        }

        void UpdateFacialAndFieryEyes(float dt, float horizSpeed, bool isAttacking, bool isCharging, bool isMeditating, bool isDead)
        {
            if (hurtClenchTimer > 0f) hurtClenchTimer = Mathf.Max(0f, hurtClenchTimer - dt);
            if (roarPulseTimer > 0f) roarPulseTimer = Mathf.Max(0f, roarPulseTimer - dt);

            float rawEnv = VoiceDirector.WukongLipEnvelope;
            smoothedLipEnv = Mathf.Lerp(smoothedLipEnv, rawEnv, 1f - Mathf.Exp(-22f * dt));

            // 自然随机眨眼状态机（含偶发灵动双眨！）
            float blinkWeight = 0f;
            if (isMeditating || isDead)
            {
                blinkWeight = 92f; // 土地庙打坐/死亡时安详闭目！
            }
            else
            {
                if (blinkProgress < 0f)
                {
                    nextBlinkTimer -= dt;
                    if (nextBlinkTimer <= 0f)
                    {
                        blinkProgress = 0f;
                        pendingDoubleBlink = UnityEngine.Random.value < 0.18f;
                        nextBlinkTimer = pendingDoubleBlink ? 0.24f : UnityEngine.Random.Range(2.6f, 5.2f);
                    }
                }
                else
                {
                    blinkProgress += dt / 0.145f; // 145ms crisp natural blink!
                    if (blinkProgress >= 1f)
                    {
                        blinkProgress = -1f;
                        blinkWeight = 0f;
                    }
                    else
                    {
                        // Fast close (0..0.38), soft natural open (0.38..1.0)
                        float u = blinkProgress < 0.38f ? (blinkProgress / 0.38f) : (1f - (blinkProgress - 0.38f) / 0.62f);
                        blinkWeight = Mathf.SmoothStep(0f, 100f, u);
                    }
                }
            }

            if (activeFaceSmr != null)
            {
                // 温和基础神态：奔跑/进战/蓄力时自动锐利微眯 + 英雄皱眉（告别死鱼眼！）
                float combatFocus = (isCharging || isAttacking) ? 1f : (horizSpeed > 4.2f ? 0.65f : (enemyInCombatRange ? 0.45f : 0f));
                float baseSquint = Mathf.Lerp(14f, 44f, combatFocus);
                float baseFurrow = Mathf.Lerp(0f, 58f, combatFocus);

                if (idxBlinkL >= 0) activeFaceSmr.SetBlendShapeWeight(idxBlinkL, blinkWeight);
                if (idxBlinkR >= 0) activeFaceSmr.SetBlendShapeWeight(idxBlinkR, blinkWeight);
                if (idxSquintL >= 0) activeFaceSmr.SetBlendShapeWeight(idxSquintL, Mathf.Max(baseSquint, blinkWeight * 0.2f));
                if (idxSquintR >= 0) activeFaceSmr.SetBlendShapeWeight(idxSquintR, Mathf.Max(baseSquint, blinkWeight * 0.2f));
                if (idxBrowFurrow >= 0) activeFaceSmr.SetBlendShapeWeight(idxBrowFurrow, baseFurrow);
                // 每帧先将全部口型/呲牙/咧嘴权重清零（彻底根治喊话或战斗后嘴巴永久卡死张开露白牙！），再仅由实时语音/怒吼驱动！
                if (idxSmirkR >= 0) activeFaceSmr.SetBlendShapeWeight(idxSmirkR, 0f);
                if (idxFierce >= 0) activeFaceSmr.SetBlendShapeWeight(idxFierce, 0f);
                if (idxJawOpen >= 0) activeFaceSmr.SetBlendShapeWeight(idxJawOpen, 0f);
                if (idxMouthA >= 0) activeFaceSmr.SetBlendShapeWeight(idxMouthA, 0f);
                if (idxMouthO >= 0) activeFaceSmr.SetBlendShapeWeight(idxMouthO, 0f);

                if (smoothedLipEnv > 0.045f && !isDead && !isMeditating)
                {
                    float wOpen = Mathf.Clamp((smoothedLipEnv - 0.03f) * maxLipSyncWeight, 0f, maxLipSyncWeight);
                    float vowelWave = 0.5f + 0.5f * Mathf.Sin(Time.time * 13.5f);
                    if (idxJawOpen >= 0) activeFaceSmr.SetBlendShapeWeight(idxJawOpen, wOpen * 0.65f);
                    if (idxMouthA >= 0) activeFaceSmr.SetBlendShapeWeight(idxMouthA, wOpen * vowelWave * 0.85f);
                    if (idxMouthO >= 0) activeFaceSmr.SetBlendShapeWeight(idxMouthO, wOpen * (1f - vowelWave) * 0.72f);
                }
                if (roarPulseTimer > 0.01f)
                {
                    float t = Mathf.Clamp01(roarPulseTimer / 0.45f);
                    if (idxJawOpen >= 0) activeFaceSmr.SetBlendShapeWeight(idxJawOpen, Mathf.Max(activeFaceSmr.GetBlendShapeWeight(idxJawOpen), t * 28f));
                    if (idxMouthO >= 0) activeFaceSmr.SetBlendShapeWeight(idxMouthO, Mathf.Max(activeFaceSmr.GetBlendShapeWeight(idxMouthO), t * 48f));
                    if (idxBrowFurrow >= 0) activeFaceSmr.SetBlendShapeWeight(idxBrowFurrow, Mathf.Max(activeFaceSmr.GetBlendShapeWeight(idxBrowFurrow), t * 76f));
                }
                if (hurtClenchTimer > 0.01f)
                {
                    float t = Mathf.Clamp01(hurtClenchTimer / 0.35f);
                    if (idxFierce >= 0) activeFaceSmr.SetBlendShapeWeight(idxFierce, Mathf.Max(activeFaceSmr.GetBlendShapeWeight(idxFierce), t * 22f));
                    if (idxBrowFurrow >= 0) activeFaceSmr.SetBlendShapeWeight(idxBrowFurrow, Mathf.Max(activeFaceSmr.GetBlendShapeWeight(idxBrowFurrow), t * 78f));
                }

                // 关键 3A 锁步：将面部全部 19 项表情权重 1:1 实时同步到 3D 眼睫毛，眨眼/闭目打坐/怒眯永不浮空！
                if (activeLashSmr != null && lashToFaceIndexMap != null)
                {
                    for (int li = 0; li < lashToFaceIndexMap.Length; li++)
                    {
                        int fi = lashToFaceIndexMap[li];
                        if (fi >= 0) activeLashSmr.SetBlendShapeWeight(li, activeFaceSmr.GetBlendShapeWeight(fi));
                    }
                }
            }

            // 火眼金睛平滑驱动 _FieryEyesIntensity + 面部颧骨/眼眶熔金反光 + 动态激战汗泽！
            bool eyesOn = (fieryEyes != null && fieryEyes.IsActive) || isCharging;
            float targetEye = (fieryEyes != null && fieryEyes.IsActive) ? maxFieryEyesIntensity : (isCharging ? 1.15f : 0f);
            fieryEyesIntensity = Mathf.MoveTowards(fieryEyesIntensity, targetEye, dt * (eyesOn ? 7.5f : 3.2f));
            ApplyDynamicMaterialProperties(fieryEyesIntensity, dynamicSweat);
        }

        void ApplyDynamicMaterialProperties(float eyeIntensity, float sweat)
        {
            if (eyeRenderers == null) return;
            for (int i = 0; i < eyeRenderers.Length; i++)
            {
                var r = eyeRenderers[i];
                if (r == null) continue;
                var sm = r.sharedMaterial;
                if (sm == null) continue;
                bool hasEye = sm.HasProperty(PropFieryEyesIntensity);
                bool hasCheek = sm.HasProperty(PropFieryCheekGlow);
                bool hasSweat = sm.HasProperty(PropDynamicSweat);
                if (!hasEye && !hasCheek && !hasSweat) continue;
                r.GetPropertyBlock(eyeMpb);
                if (hasEye) eyeMpb.SetFloat(PropFieryEyesIntensity, eyeIntensity);
                if (hasCheek) eyeMpb.SetFloat(PropFieryCheekGlow, eyeIntensity * 0.72f);
                if (hasSweat) eyeMpb.SetFloat(PropDynamicSweat, sweat);
                r.SetPropertyBlock(eyeMpb);
            }
        }

        void UpdateWindAndClothField(float horizSpeed, float verticalVel, bool inAir, bool onCloud)
        {
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int ord = tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1;

            float tierWind = ord == 5 || ord == 6 || ord == 9 ? 3.8f : (ord == 1 || ord == 2 ? 2.4f : 1.7f);
            if (onCloud) tierWind += 4.5f;

            Vector3 heroFwd = (v4Instance != null ? v4Instance.transform.forward : transform.forward);
            if (tailClothRuntime != null)
            {
                tailClothRuntime.ApplyDynamicWindField(heroFwd, horizSpeed, verticalVel, inAir, tierWind);
                tailClothRuntime.tailWaveStrength = Mathf.Clamp(0.42f + horizSpeed * 0.035f + (onCloud ? 0.20f : 0f), 0.35f, 0.78f);
            }
            else if (capeCloth != null)
            {
                Vector3 backDrag = -heroFwd * (1.2f + horizSpeed * 0.95f + tierWind * 0.65f);
                float liftY = inAir ? Mathf.Clamp(-verticalVel * 0.65f, -2.5f, 6.0f) : -1.8f;
                float gustX = Mathf.Sin(Time.time * 1.9f) * tierWind * 0.45f;
                capeCloth.externalAcceleration = new Vector3(backDrag.x + gustX, liftY, backDrag.z);
                capeCloth.randomAcceleration = new Vector3(1.0f + tierWind * 0.32f, 0.40f, 1.0f + tierWind * 0.32f);
            }
        }
    }
}
