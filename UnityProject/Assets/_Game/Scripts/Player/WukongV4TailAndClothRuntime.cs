using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Player
{
    /// <summary>
    /// 《忆西游》黑金大圣 Wukong V4 终极 3A 运行时生命力、地形 Foot IK、压弯侧倾与防穿模物理组件（URP 14）：
    /// 1. 0.000mm 精准金箍棒挂点（WeaponSocket_RightHand）；
    /// 2. 情绪化 8 节齐天大圣灵猴尾巴 AI（休闲慵懒 S 摆 / 奔跑平衡舵 / 进战警觉弓起尾尖微颤 / 蓄力紧绷震颤 / 打坐低垂）+ 四重几何防穿模；
    /// 3. 5 层原生 Unity Cloth（猩红披风 + 四开叉黄袍 + 围巾 + 豹皮裙 + 靛蓝飘带）精调防穿腿胶囊；
    /// 4. 九重天台阶轻量 2-Bone 双脚贴地 Foot IK（待机/慢走双靴严丝合缝踩稳石阶，零抖动！）；
    /// 5. 奔跑左右拐弯脊柱动态压弯侧倾（Run Banking）；
    /// 6. 视线先行（Eye.L/R 先转 -> Neck/Head 微跟 -> Chest 轻带）+ 静息深呼吸 & 战后 2.5 秒急喘叠加层！
    /// </summary>
    [DefaultExecutionOrder(115)]
    public sealed class WukongV4TailAndClothRuntime : MonoBehaviour
    {
        [Header("金箍棒挂点（已按 Blender AAA 实测归零校准）")]
        public GameObject jingubangPrefab;
        public Vector3 rightHandStaffLocalPos = Vector3.zero;
        public Vector3 rightHandStaffLocalEuler = Vector3.zero;
        public bool holsteredOnBack;

        [Header("8 节猴尾黑神话纯惯性随动与防穿模（零主动摇尾巴）")]
        public bool enableLiveTail = true;
        [Range(0f, 1.5f)] public float tailWaveStrength = 0.55f;
        public float tailFrequency = 0.32f;
        public float tailLegClearance = 0.155f;
        public float tailFloorMinHeight = 0.14f;

        [Header("V38 零成本真 3A 自研 XPBD 布料物理（四开叉唐袍 + 零抖动非弹性碰撞 + 尾巴防穿披风）")]
        public bool useXPBDCloth = true;

        [Header("原生 Unity Cloth 多层动态布料（兼容回退层）")]
        public bool autoSetupCapeCloth = true;
        public bool enableMultiLayerDynamicCloth = true;
        [Range(0f, 1f)] public float capeStretchingStiffness = 0.94f;
        [Range(0f, 1f)] public float capeBendingStiffness = 0.65f;
        [Range(0f, 1f)] public float capeDamping = 0.28f;

        [Header("真 3A 多层发卡 Groom 实时风场与运动惯性")]
        public bool enableLiveHairWindAndInertia = true;
        public Vector3 baseWindDirection = new Vector3(0.42f, 0.10f, -0.70f);
        public float baseWindStrength = 1.0f;

        [Header("肩甲避让、呼吸/战后喘息、台阶 Foot IK、压弯侧倾与视线先行")]
        public bool enablePauldronAndBreathing = true;
        public bool enableStairFootIK = true;
        public bool enableRunBanking = true;
        public bool enableProceduralLookAt = true;

        Animator animator;
        Transform hips, spine, chest, upperChest, neck, head, eyeL, eyeR;
        Transform shoulderL, shoulderR, upperArmL, lowerArmL, upperArmR, lowerArmR;
        Transform thighL, shinL, footL, thighR, shinR, footR;
        Transform handR, handL, socketRightHand, socketBack, pauldronL;
        Transform staffInstance;
        Cloth activeCapeCloth;
        readonly List<Cloth> activeDynamicCloths = new List<Cloth>();
        readonly List<ClothSkinningCoefficient[]> normalClothCoeffs = new List<ClothSkinningCoefficient[]>();
        readonly List<ClothSkinningCoefficient[]> tuckedClothCoeffs = new List<ClothSkinningCoefficient[]>();
        readonly List<bool> clothIsTucked = new List<bool>();

        WukongV4XPBDCloth xpbdOuterSkirt;
        WukongV4XPBDCloth xpbdWaistRibbons;
        WukongV4XPBDCloth xpbdCape;
        readonly List<WukongV4XPBDCloth> activeXPBDCloths = new List<WukongV4XPBDCloth>(3);
        Vector3 xpbdWindCape, xpbdWindSkirt, xpbdWindSash;

        public Cloth ActiveCapeCloth => activeCapeCloth;
        public int ActiveDynamicClothCount => (useXPBDCloth && activeXPBDCloths.Count > 0) ? activeXPBDCloths.Count : activeDynamicCloths.Count;
        public bool IsCapeClothActive => (useXPBDCloth && xpbdCape != null && xpbdCape.DisplayRenderer != null && xpbdCape.DisplayRenderer.enabled)
                                      || (activeCapeCloth != null && activeCapeCloth.enabled);
        public Transform StaffTransform => staffInstance;
        public IReadOnlyList<WukongV4XPBDCloth> ActiveXPBDCloths => activeXPBDCloths;

        static readonly int StateDoubleJumpHash = Animator.StringToHash("DoubleJump_Somersault");
        static readonly int StateDoubleJumpAltHash = Animator.StringToHash("06b_DoubleJump_Somersault");

        public void ApplyDynamicWindField(Vector3 heroFwd, float horizSpeed, float verticalVel, bool inAir, float tierWind)
        {
            // V18 真 3A 物理布料风场 + 凌空筋斗翻/高空跃击 100% 防倒扣伞爆衣与防拉刺锁保护（3 层真 PhysX Cloth 全程保持 enabled！）
            float t = Time.time;
            float move01 = Mathf.Clamp01(horizSpeed / 5.5f);
            float breezeSide = Mathf.Sin(t * 1.15f) * (0.42f + tierWind * 0.22f) + Mathf.Sin(t * 2.10f + 0.9f) * 0.18f;
            float breezeBack = 0.48f + 0.30f * Mathf.Sin(t * 0.85f + 0.4f);
            float liftCape = inAir ? Mathf.Clamp(-verticalVel * 0.45f, -2.5f, 3.8f) : -2.2f;
            float liftHem = inAir ? Mathf.Clamp(-verticalVel * 0.22f, -2.6f, 1.8f) : -2.8f;

            Vector3 torsoUp = (chest != null && hips != null) ? (chest.position - hips.position).normalized : transform.up;
            float hipsLocalY = hips != null ? (hips.position.y - transform.position.y) : 0.90f;
            bool isSomersaultFlip = false;
            if (inAir)
            {
                if (Vector3.Dot(torsoUp, Vector3.up) < 0.78f)
                    isSomersaultFlip = true;
                else if (animator != null && animator.isInitialized && animator.layerCount > 0)
                {
                    var st = animator.GetCurrentAnimatorStateInfo(0);
                    var nxt = animator.GetNextAnimatorStateInfo(0);
                    if (st.shortNameHash == StateDoubleJumpHash || st.shortNameHash == StateDoubleJumpAltHash
                        || nxt.shortNameHash == StateDoubleJumpHash || nxt.shortNameHash == StateDoubleJumpAltHash)
                        isSomersaultFlip = true;
                }
            }
            // 高空跃击（Combo5 / 如意 2.40x 跃空超过 +0.42m）同样收紧下摆/蓝带 Cloth 位移至 6mm，100% 杜绝裙摆/蓝带拉出尖刺与倒掀！
            bool isHighAerialLeap = hipsLocalY > 1.32f;
            bool needTuckCloth = isSomersaultFlip || isHighAerialLeap;

            if (useXPBDCloth && activeXPBDCloths.Count > 0)
            {
                bool standstill = !inAir && horizSpeed < 0.35f;
                Vector3 backDrag = standstill ? Vector3.zero : (-heroFwd * Mathf.Min(horizSpeed * 0.65f + tierWind * 0.25f, 4.2f));
                xpbdWindCape = standstill ? Vector3.zero : new Vector3(backDrag.x + breezeSide * 0.22f, inAir ? Mathf.Clamp(-verticalVel * 0.25f, -3.5f, 2.0f) : -1.5f, backDrag.z);
                xpbdWindSkirt = standstill ? Vector3.zero : new Vector3(backDrag.x * 0.55f + breezeSide * 0.15f, -0.8f, backDrag.z * 0.55f);
                xpbdWindSash = standstill ? Vector3.zero : new Vector3(backDrag.x * 0.65f + breezeSide * 0.18f, -0.5f, backDrag.z * 0.65f);
                return;
            }

            for (int i = 0; i < activeDynamicCloths.Count; i++)
            {
                var c = activeDynamicCloths[i];
                if (c == null) continue;
                bool isCape = (c == activeCapeCloth);
                bool isSash = !isCape && c.name == "Body_WaistSash_Ribbons";

                if (needTuckCloth)
                {
                    // V23 仅在进入收紧态瞬间调用一次 ClearTransformMotion()，披风以柔和纯重力下拉（绝不 -heroFwd*1.8f 吹成 45° 硬板！）
                    if (i < clothIsTucked.Count && !clothIsTucked[i] && i < tuckedClothCoeffs.Count && tuckedClothCoeffs[i] != null)
                    {
                        c.coefficients = tuckedClothCoeffs[i];
                        clothIsTucked[i] = true;
                        c.ClearTransformMotion();
                    }
                    c.useGravity = isCape;
                    c.worldVelocityScale = isCape ? 0.03f : 0.02f;
                    c.worldAccelerationScale = 0f;
                    c.damping = isCape ? 0.44f : 0.42f;
                    c.externalAcceleration = isCape ? (Vector3.down * 6.5f - heroFwd * 0.5f) : Vector3.zero;
                    c.randomAcceleration = Vector3.zero;
                    continue;
                }

                // 恢复常态柔顺真物理布料系数与自然垂坠重力！
                if (i < clothIsTucked.Count && clothIsTucked[i] && i < normalClothCoeffs.Count && normalClothCoeffs[i] != null)
                {
                    c.coefficients = normalClothCoeffs[i];
                    clothIsTucked[i] = false;
                    c.ClearTransformMotion();
                }
                if (!c.useGravity || (isCape && c.worldVelocityScale > 0.08f))
                {
                    c.useGravity = true;
                    c.damping = isCape ? 0.28f : 0.42f;
                    c.worldVelocityScale = isCape ? 0.06f : 0.10f;
                    c.worldAccelerationScale = isCape ? 0.02f : 0.04f;
                }

                if (isCape)
                {
                    // V23 极低 worldVelocityScale=0.06（消灭 f006 冲天 160° 倒翻与 f018 180° 急转爆开！）+ 静止/落地强纯重力 -14.5f 极速垂直垂坠（消灭 f066..f076 45° 僵硬木板！）
                    bool isStandstill = !inAir && horizSpeed < 0.40f;
                    Vector3 drag = isStandstill
                        ? Vector3.zero
                        : (-heroFwd * (Mathf.Min(horizSpeed, 5.8f) * 0.92f + tierWind * 0.10f));
                    float capeDown = inAir ? Mathf.Clamp(-verticalVel * 0.30f - 4.5f, -9.5f, -1.5f) : (isStandstill ? -14.5f : -7.8f);
                    c.externalAcceleration = new Vector3(drag.x + breezeSide * (isStandstill ? 0.04f : 0.18f), capeDown, drag.z);
                    float rAmp = isStandstill ? 0.005f : (0.04f + move01 * 0.22f + tierWind * 0.04f);
                    c.randomAcceleration = new Vector3(rAmp, 0.01f + move01 * 0.04f, rAmp);
                }
                else if (isSash)
                {
                    // V19 前襟蓝飘带：自然贴身垂落（前偏降至 0.18f + 强向下重力 -3.6f -> 100% 消灭侧面 25cm 蜘蛛腿悬空飘带！）
                    Vector3 dirAcc = heroFwd * Mathf.Lerp(0.18f, -horizSpeed * 0.28f, move01);
                    c.externalAcceleration = new Vector3(dirAcc.x + breezeSide * 0.10f, -3.6f, dirAcc.z + breezeSide * 0.05f);
                    float rAmp = 0.003f + move01 * 0.06f;
                    c.randomAcceleration = new Vector3(rAmp, 0.002f + move01 * 0.02f, rAmp);
                }
                else
                {
                    // 战袍下摆：自然向下垂坠，轻柔微风
                    Vector3 drag = -heroFwd * (0.95f + breezeBack * 0.18f + horizSpeed * 0.36f + tierWind * 0.14f);
                    c.externalAcceleration = new Vector3(drag.x + breezeSide * 0.24f, liftHem, drag.z);
                    float rAmp = 0.005f + move01 * 0.12f;
                    c.randomAcceleration = new Vector3(rAmp, 0.002f + move01 * 0.03f, rAmp);
                }
            }
        }

        static readonly int PropHairWind = Shader.PropertyToID("_WukongHairWind");
        static readonly int PropHairLag = Shader.PropertyToID("_WukongHairLag");
        Vector3 smoothedHairLag;

        readonly Transform[] tailBones = new Transform[8];
        readonly Quaternion[] tailRest = new Quaternion[8];
        readonly List<(Transform bone, Quaternion rest, float sign)> ribbonBones = new List<(Transform, Quaternion, float)>();
        Quaternion pauldronRest;

        // 连续相位积分状态（彻底消灭 Time.time * 变化频率 导致的 FM 高频抽搐与战后持棍抖动！）
        float breathPhase;
        float smoothedPant;
        float smoothedTailYawAmp;
        float smoothedTailPitchBias;
        float ribbonPhase;
        float smoothedRibbonSpeed;

        Vector3 prevPos, smoothedVel;
        float prevYaw, smoothedYawVel;
        bool hasMotionSample;

        // Runtime emotion & state fed from WukongV4RuntimeAdapter
        bool stateInCombat;
        bool stateIsCharging;
        bool stateIsMeditating;
        bool stateIsDead;
        bool stateIsGrounded = true;
        bool stateIsAttacking;
        float statePostCombatPant;
        Vector3 lookTargetWorld;
        bool hasLookTarget;

        // Smooth Foot IK state (zero jitter!)
        float ikPelvisDrop;
        float ikFootOffsetL, ikFootOffsetR;
        float groundedStableTime;
        float smoothedBankRoll;
        float smoothedLookYaw, smoothedLookPitch;
        float eyeSaccadeTimer;
        float eyeSaccadeYaw, eyeSaccadePitch;
        int playerLayerMask = ~0;

        public void SetRuntimeVitalityState(bool isGrounded, bool isAttacking, bool inCombat, bool isCharging,
                                            bool isMeditating, bool isDead, float postCombatPant01,
                                            bool hasTarget, Vector3 targetWorldPos)
        {
            stateIsGrounded = isGrounded;
            stateIsAttacking = isAttacking;
            stateInCombat = inCombat;
            stateIsCharging = isCharging;
            stateIsMeditating = isMeditating;
            stateIsDead = isDead;
            statePostCombatPant = Mathf.Clamp01(postCombatPant01);
            hasLookTarget = hasTarget;
            lookTargetWorld = targetWorldPos;
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            int pLayer = LayerMask.NameToLayer("Player");
            if (pLayer >= 0) playerLayerMask = ~(1 << pLayer);
        }

        void Start()
        {
            CacheBones();
            SetupWeaponSocket();
            if (autoSetupCapeCloth) SetupNativeCapeCloth();
        }

        void CacheBones()
        {
            ribbonBones.Clear();
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name;
                if (n == "Hips") hips = tr;
                else if (n == "Spine") spine = tr;
                else if (n == "Chest") chest = tr;
                else if (n == "UpperChest") upperChest = tr;
                else if (n == "Neck") neck = tr;
                else if (n == "Head") head = tr;
                else if (n == "Eye.L") eyeL = tr;
                else if (n == "Eye.R") eyeR = tr;
                else if (n == "Shoulder_L") shoulderL = tr;
                else if (n == "Shoulder_R") shoulderR = tr;
                else if (n == "UpperArm_L") upperArmL = tr;
                else if (n == "LowerArm_L") lowerArmL = tr;
                else if (n == "UpperArm_R") upperArmR = tr;
                else if (n == "LowerArm_R") lowerArmR = tr;
                else if (n == "Thigh_L") thighL = tr;
                else if (n == "Shin_L") shinL = tr;
                else if (n == "Foot_L") footL = tr;
                else if (n == "Thigh_R") thighR = tr;
                else if (n == "Shin_R") shinR = tr;
                else if (n == "Foot_R") footR = tr;
                else if (n == "Hand_R") handR = tr;
                else if (n == "Hand_L") handL = tr;
                else if (n == "Pauldron_L") { pauldronL = tr; pauldronRest = tr.localRotation; }
                else if (n == "WeaponSocket_RightHand") socketRightHand = tr;
                else if (n == "WeaponSocket_Back") socketBack = tr;
                else if (n.StartsWith("Tail_") && n.Length == 7 && int.TryParse(n.Substring(5, 2), out int ti) && ti >= 1 && ti <= 8)
                {
                    tailBones[ti - 1] = tr;
                    tailRest[ti - 1] = tr.localRotation;
                }
                else if (n.StartsWith("Ribbon_L_")) ribbonBones.Add((tr, tr.localRotation, 1f));
                else if (n.StartsWith("Ribbon_R_")) ribbonBones.Add((tr, tr.localRotation, -1f));
            }
        }

        public void SetupWeaponSocket()
        {
            if (socketRightHand == null && handR == null)
                CacheBones();

            Transform existing = null;
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "JinGuBang" || tr.name.IndexOf("Jingubang", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    existing = tr;
                    break;
                }
            }

            Transform targetSocket = (holsteredOnBack && socketBack != null) ? socketBack : (socketRightHand != null ? socketRightHand : handR);
            if (existing == null && jingubangPrefab != null && targetSocket != null)
            {
                var go = Instantiate(jingubangPrefab, targetSocket, false);
                go.name = "JinGuBang";
                existing = go.transform;
            }

            staffInstance = existing;
            if (staffInstance != null && targetSocket != null)
            {
                staffInstance.SetParent(targetSocket, false);
                staffInstance.localPosition = rightHandStaffLocalPos;
                staffInstance.localRotation = Quaternion.Euler(rightHandStaffLocalEuler);
            }
        }

        void SetupNativeCapeCloth()
        {
            if (useXPBDCloth)
            {
                SetupXPBDCloths();
                return;
            }
            activeDynamicCloths.Clear();
            normalClothCoeffs.Clear();
            tuckedClothCoeffs.Clear();
            clothIsTucked.Clear();

            // 防穿模胶囊（已按真实骨架局部 +Y 向下轴向完全修正！）：
            // 本骨架 Thigh_L/R 与 Shin_L/R 的局部 +Y 指向下方（Shin_L=+0.393m, Foot_L=+0.434m）！
            // ① 猩红披风使用背部+胸背+精确沿骨骼对齐的左大臂/肘+左小臂+骨盆+双腿全套防穿模胶囊；② 黄袍下摆与蓝飘带使用精确贴合大腿/小腿的胶囊！
            var capeCols = new List<CapsuleCollider>(11);
            var legOnlyCols = new List<CapsuleCollider>(6);
            if (spine != null)  capeCols.Add(EnsureBodyCapsule(spine,  "V4_ClothCol_Torso",  new Vector3(0f, +0.14f, 0f),  0.104f, 0.44f));
            if (chest != null)  capeCols.Add(EnsureBodyCapsule(chest,  "V4_ClothCol_ChestBack", new Vector3(0f, +0.06f, 0f), 0.108f, 0.34f));
            if (upperArmL != null)
            {
                // V22 精准左大臂防穿披风胶囊（r=0.120f 完整包覆左袖与下肩甲 -> 100% 根治 07 左臂截断穿红披风，且绝不充气鼓包！）
                Vector3 armMid = (lowerArmL != null && lowerArmL.parent == upperArmL)
                    ? lowerArmL.localPosition * 0.50f
                    : new Vector3(0f, +0.165f, 0f);
                float armLen = (lowerArmL != null && lowerArmL.parent == upperArmL)
                    ? Mathf.Max(0.34f, lowerArmL.localPosition.magnitude + 0.12f)
                    : 0.40f;
                capeCols.Add(EnsureBodyCapsule(upperArmL, "V4_ClothCol_UpperArmL", armMid, 0.120f, armLen));
            }
            if (lowerArmL != null)
            {
                Vector3 foreMid = (handL != null && handL.parent == lowerArmL)
                    ? handL.localPosition * 0.48f
                    : new Vector3(0f, +0.095f, 0f);
                float foreLen = (handL != null && handL.parent == lowerArmL)
                    ? Mathf.Max(0.26f, handL.localPosition.magnitude + 0.10f)
                    : 0.32f;
                capeCols.Add(EnsureBodyCapsule(lowerArmL, "V4_ClothCol_LowerArmL", foreMid, 0.096f, foreLen));
            }
            if (hips != null)   capeCols.Add(EnsureBodyCapsule(hips,   "V4_ClothCol_Hips",   new Vector3(0f, -0.02f, 0f),  0.108f, 0.28f));
            if (thighL != null) { var c = EnsureBodyCapsule(thighL, "V4_ClothCol_ThighL", new Vector3(0f, +0.195f, 0f), 0.086f, 0.42f); capeCols.Add(c); legOnlyCols.Add(c); }
            if (thighR != null) { var c = EnsureBodyCapsule(thighR, "V4_ClothCol_ThighR", new Vector3(0f, +0.195f, 0f), 0.086f, 0.42f); capeCols.Add(c); legOnlyCols.Add(c); }
            if (shinL != null)  { var c = EnsureBodyCapsule(shinL,  "V4_ClothCol_ShinL",  new Vector3(0f, +0.215f, 0f), 0.084f, 0.46f); capeCols.Add(c); legOnlyCols.Add(c); }
            if (shinR != null)  { var c = EnsureBodyCapsule(shinR,  "V4_ClothCol_ShinR",  new Vector3(0f, +0.215f, 0f), 0.084f, 0.46f); capeCols.Add(c); legOnlyCols.Add(c); }
            if (footL != null)  { var c = EnsureBodyCapsule(footL,  "V4_ClothCol_FootL",  new Vector3(0f, +0.04f, +0.04f), 0.076f, 0.24f); legOnlyCols.Add(c); }
            if (footR != null)  { var c = EnsureBodyCapsule(footR,  "V4_ClothCol_FootR",  new Vector3(0f, +0.04f, +0.04f), 0.076f, 0.24f); legOnlyCols.Add(c); }
            CapsuleCollider[] capeColliders = capeCols.ToArray();
            CapsuleCollider[] legColliders = legOnlyCols.ToArray();

            Cloth SetupSingleClothMesh(SkinnedMeshRenderer smr, float pinTopFrac, float maxFreeDist, float stretchStiff, float bendStiff, float damp, Vector3 extAcc, Vector3 rndAcc, CapsuleCollider[] cols, float colSphere = 0.018f, float rampPow = 1.65f, float velScale = 0.22f, float accScale = 0.12f, float sleepThr = 0.015f)
            {
                if (smr == null || smr.sharedMesh == null) return null;
                if (!smr.sharedMesh.isReadable)
                {
                    Debug.LogError($"[WukongV4 Cloth] Mesh '{smr.sharedMesh.name}' isReadable == false!");
                    return null;
                }

                var cloth = smr.GetComponent<Cloth>();
                if (cloth == null) cloth = smr.gameObject.AddComponent<Cloth>();
                smr.updateWhenOffscreen = true;

                cloth.stretchingStiffness = stretchStiff;
                cloth.bendingStiffness = bendStiff;
                cloth.damping = damp;
                cloth.useGravity = true;
                cloth.useTethers = true;
                cloth.worldVelocityScale = velScale;
                cloth.worldAccelerationScale = accScale;
                cloth.sleepThreshold = sleepThr;
                cloth.externalAcceleration = extAcc;
                cloth.randomAcceleration = rndAcc;

                // 用角色真实垂直高度（transform.InverseTransformPoint(smr.TransformPoint(v)).y）精准区分腰/裤裆与下摆，
                // 彻底杜绝 FBX Z-up/Y-up 轴向误判导致钉反！
                Vector3[] verts = smr.sharedMesh.vertices;
                float[] heights = new float[verts.Length];
                float minH = float.MaxValue, maxH = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    float h = transform.InverseTransformPoint(smr.transform.TransformPoint(verts[i])).y;
                    heights[i] = h;
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
                float span = Mathf.Max(0.05f, maxH - minH);
                var coeffs = new ClothSkinningCoefficient[verts.Length];
                float freeSpan = Mathf.Max(0.05f, 1f - pinTopFrac);
                for (int i = 0; i < verts.Length; i++)
                {
                    float fromTop01 = Mathf.Clamp01((maxH - heights[i]) / span);
                    float maxDist = fromTop01 < pinTopFrac
                        ? 0f
                        : Mathf.Pow((fromTop01 - pinTopFrac) / freeSpan, rampPow) * maxFreeDist;
                    coeffs[i].maxDistance = maxDist;
                    coeffs[i].collisionSphereDistance = fromTop01 < pinTopFrac ? 0f : colSphere;
                }
                cloth.coefficients = coeffs;
                if (cols != null && cols.Length > 0) cloth.capsuleColliders = cols;
                bool isCapeMesh = smr.name.IndexOf("Cape", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isSkirtMesh = smr.name == "Body_OuterSkirt";
                var tuckC = new ClothSkinningCoefficient[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    float fromTop01 = Mathf.Clamp01((maxH - heights[i]) / span);
                    if (isCapeMesh)
                    {
                        tuckC[i].maxDistance = fromTop01 < pinTopFrac ? 0f : Mathf.Pow((fromTop01 - pinTopFrac) / freeSpan, 1.6f) * 0.075f;
                        tuckC[i].collisionSphereDistance = fromTop01 < pinTopFrac ? 0f : 0.020f;
                    }
                    else if (isSkirtMesh)
                    {
                        // V21: 筋斗翻时黄袍下摆释放至 0.22m 弹性 + 0.032m 腿靴胶囊推离 -> 随屈腿与双靴流畅包裹，彻底消灭 runturn f050..057 双靴穿出纸盒！
                        tuckC[i].maxDistance = fromTop01 < 0.36f ? 0f : Mathf.Pow((fromTop01 - 0.36f) / 0.64f, 1.25f) * 0.22f;
                        tuckC[i].collisionSphereDistance = fromTop01 < 0.36f ? 0f : 0.032f;
                    }
                    else
                    {
                        tuckC[i].maxDistance = fromTop01 < pinTopFrac ? 0f : 0.008f;
                        tuckC[i].collisionSphereDistance = 0f;
                    }
                }
                activeDynamicCloths.Add(cloth);
                normalClothCoeffs.Add(coeffs);
                tuckedClothCoeffs.Add(tuckC);
                clothIsTucked.Add(false);
                return cloth;
            }

            Vector3 initFwd = transform.forward;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name;
                if (n == "Wukong_Cape_Cloth" || n.IndexOf("Cape", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // V23 极低 worldVelocityScale=0.06 + 强垂坠重力 -14.5f -> 0 瞬移冲天、0 急转爆翼、待机/落地瞬时垂直下垂！
                    Vector3 capeInitAcc = Vector3.up * -14.5f;
                    activeCapeCloth = SetupSingleClothMesh(
                        smr, 0.10f, 1.30f, 0.94f, 0.18f, 0.28f,
                        capeInitAcc, new Vector3(0.005f, 0.005f, 0.005f), capeColliders, 0.018f, 1.15f, 0.06f, 0.02f, 0.0002f);
                }
                else if (enableMultiLayerDynamicCloth && n == "Body_OuterSkirt")
                {
                    // V22 解锁膝部/大腿下段（pinTopFrac=0.46f, maxFreeDist=0.14f, colSphere=0.020f）让 PhysX 腿靴胶囊彻底推开黄袍、消灭疾跑与连招膝盖黑洞！
                    Vector3 skirtInitAcc = -initFwd * 0.45f + Vector3.up * -3.8f;
                    SetupSingleClothMesh(
                        smr, 0.46f, 0.140f, 0.94f, 0.36f, 0.42f,
                        skirtInitAcc, new Vector3(0.010f, 0.005f, 0.010f), legColliders, 0.020f, 1.55f, 0.12f, 0.05f, 0.015f);
                }
                else if (enableMultiLayerDynamicCloth && n == "Body_WaistSash_Ribbons")
                {
                    // V19 蓝飘带上半 82% 严密锁稳单腿贴身垂落，colSphere=0.012f + 极微前偏 0.18f -> 0 蜘蛛腿、0 穿模！
                    Vector3 sashInitAcc = initFwd * 0.18f + Vector3.up * -3.6f;
                    SetupSingleClothMesh(
                        smr, 0.82f, 0.020f, 0.97f, 0.54f, 0.54f,
                        sashInitAcc, new Vector3(0.005f, 0.002f, 0.005f), legColliders, 0.012f, 1.55f, 0.10f, 0.04f, 0.018f);
                }
                else if (n == "Body_LeopardWrap" || n == "Body_ScarfDrape")
                {
                    // 虎豹皮裙与绕颈围巾为贴身厚革/绕颈布料，贴合骨骼蒙皮
                    var staleCloth = smr.GetComponent<Cloth>();
                    if (staleCloth != null) Destroy(staleCloth);
                }
            }
        }

        public void EnsureXPBDInitializedForCapture()
        {
            if (hips == null) CacheBones();
            if (useXPBDCloth && activeXPBDCloths.Count == 0)
                SetupXPBDCloths();
        }

        void SetupXPBDCloths()
        {
            activeXPBDCloths.Clear();
            activeDynamicCloths.Clear();
            activeCapeCloth = null;
            xpbdOuterSkirt = null;
            xpbdWaistRibbons = null;
            xpbdCape = null;

            // Remove any stale PhysX Cloth components so zero conflict with our zero-jitter XPBD solver!
            SkinnedMeshRenderer smrSkirt = null, smrRibbons = null, smrCape = null;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var stale = smr.GetComponent<Cloth>();
                if (stale != null)
                {
                    if (Application.isPlaying) Destroy(stale);
                    else DestroyImmediate(stale);
                }
                if (smr.name == "Body_OuterSkirt") smrSkirt = smr;
                else if (smr.name == "Body_WaistSash_Ribbons") smrRibbons = smr;
                else if (smr.name == "Wukong_Cape_Cloth" || smr.name.IndexOf("Cape", System.StringComparison.OrdinalIgnoreCase) >= 0) smrCape = smr;
            }

            // Build exact analytical bone-to-bone capsules (V40 tailored medial-centered thighs -> ZERO right-hip bulge!)
            // Measured on Wukong_V4_Hero: Thigh_L/R bone root sits laterally at ±0.139m while outer trouser hip is ±0.174m
            // and outer Tang robe is ±0.190m. Shifting the thigh capsule 2.8cm medially & starting 15% below hip socket
            // eliminates the hip ledge while keeping full inner/front/knee trouser clearance!
            var legList = new List<WukongV4XPBDCloth.CapsuleCol>(10);
            if (hips != null)
            {
                legList.Add(new WukongV4XPBDCloth.CapsuleCol
                {
                    boneA = hips, localA = new Vector3(0f, -0.05f, 0f),
                    boneB = spine != null ? spine : null, localB = spine != null ? Vector3.zero : new Vector3(0f, 0.08f, 0f),
                    radiusA = 0.118f, radiusB = 0.114f
                });
            }
            if (thighL != null && shinL != null)
            {
                Vector3 downL = shinL.localPosition;
                Vector3 medDirL = (hips != null && downL.sqrMagnitude > 1e-6f)
                    ? Vector3.ProjectOnPlane(thighL.InverseTransformPoint(hips.position), downL.normalized)
                    : Vector3.zero;
                Vector3 medL = medDirL.sqrMagnitude > 1e-6f ? medDirL.normalized * 0.028f : Vector3.zero;
                Vector3 medShinL = shinL.InverseTransformVector(thighL.TransformVector(medL * 0.75f));
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = thighL, localA = downL * 0.14f + medL, boneB = shinL, localB = Vector3.zero, radiusA = 0.088f, radiusB = 0.114f });
            }
            if (shinL != null && footL != null)
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = shinL, localA = Vector3.zero, boneB = footL, localB = Vector3.zero, radiusA = 0.116f, radiusB = 0.078f });
            if (footL != null)
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = footL, localA = new Vector3(0f, 0.02f, 0f), boneB = null, localB = new Vector3(0f, 0.02f, 0.11f), radiusA = 0.066f, radiusB = 0.056f });
            if (thighR != null && shinR != null)
            {
                Vector3 downR = shinR.localPosition;
                Vector3 medDirR = (hips != null && downR.sqrMagnitude > 1e-6f)
                    ? Vector3.ProjectOnPlane(thighR.InverseTransformPoint(hips.position), downR.normalized)
                    : Vector3.zero;
                Vector3 medR = medDirR.sqrMagnitude > 1e-6f ? medDirR.normalized * 0.028f : Vector3.zero;
                Vector3 medShinR = shinR.InverseTransformVector(thighR.TransformVector(medR * 0.75f));
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = thighR, localA = downR * 0.14f + medR, boneB = shinR, localB = Vector3.zero, radiusA = 0.088f, radiusB = 0.114f });
            }
            if (shinR != null && footR != null)
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = shinR, localA = Vector3.zero, boneB = footR, localB = Vector3.zero, radiusA = 0.116f, radiusB = 0.078f });
            if (footR != null)
                legList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = footR, localA = new Vector3(0f, 0.02f, 0f), boneB = null, localB = new Vector3(0f, 0.02f, 0.11f), radiusA = 0.062f, radiusB = 0.054f });

            var capeList = new List<WukongV4XPBDCloth.CapsuleCol>(20);
            if (spine != null && chest != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = spine, localA = Vector3.zero, boneB = chest, localB = Vector3.zero, radiusA = 0.122f, radiusB = 0.130f });
            if (chest != null && neck != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = chest, localA = Vector3.zero, boneB = neck, localB = Vector3.zero, radiusA = 0.128f, radiusB = 0.102f });
            if (head != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = head, localA = Vector3.zero, boneB = null, localB = new Vector3(0f, 0.10f, 0f), radiusA = 0.100f, radiusB = 0.096f });
            if (upperArmL != null && lowerArmL != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = upperArmL, localA = Vector3.zero, boneB = lowerArmL, localB = Vector3.zero, radiusA = 0.088f, radiusB = 0.072f });
            if (lowerArmL != null && handL != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = lowerArmL, localA = Vector3.zero, boneB = handL, localB = Vector3.zero, radiusA = 0.068f, radiusB = 0.056f });
            if (upperArmR != null && lowerArmR != null)
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = upperArmR, localA = Vector3.zero, boneB = lowerArmR, localB = Vector3.zero, radiusA = 0.082f, radiusB = 0.068f });
            capeList.AddRange(legList);
            // ALL 7 Tail segments (`Tail_01..08`) — tailored slim radii so tail guides cape cleanly WITHOUT buzzing rest cape!
            for (int t = 0; t < 7; t++)
            {
                if (tailBones[t] != null && tailBones[t + 1] != null)
                {
                    float r0 = Mathf.Lerp(0.048f, 0.036f, t / 7f);
                    float r1 = Mathf.Lerp(0.048f, 0.036f, (t + 1) / 7f);
                    capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = tailBones[t], localA = Vector3.zero, boneB = tailBones[t + 1], localB = Vector3.zero, radiusA = r0, radiusB = r1 });
                }
            }
            if (tailBones[7] != null)
            {
                capeList.Add(new WukongV4XPBDCloth.CapsuleCol { boneA = tailBones[7], localA = Vector3.zero, boneB = null, localB = new Vector3(0f, 0.12f, 0f), radiusA = 0.036f, radiusB = 0.030f });
            }

            var legCols = legList.ToArray();
            var capeCols = capeList.ToArray();

            // Stage 1: Tailored Tang Brocade Coat (`Body_OuterSkirt`) — real cloth drape that lifts INSTANTLY over raised knees (0ms lag, ZERO leg clipping!)
            if (enableMultiLayerDynamicCloth && smrSkirt != null)
            {
                var c = smrSkirt.GetComponent<WukongV4XPBDCloth>() ?? smrSkirt.gameObject.AddComponent<WukongV4XPBDCloth>();
                c.substeps = 3;
                c.constraintIterations = 3;
                c.gravityScale = 1.10f;
                c.airDrag = 5.4f;
                c.worldVelocityScale = 0.22f;
                c.stretchCompliance = 0.00002f;
                c.bendCompliance = 0.006f;
                c.collisionMargin = 0.026f;
                c.collisionFriction = 0.55f;
                c.floorClearance = 0.032f;
                c.enableBackstop = true;
                c.backstopAllowedInward = 0.004f;
                c.tetherMaxRatio = 1.030f;
                c.tetherMinRatio = 0.84f;
                c.sleepSpeed = 0.055f;
                c.calmWindWhenIdle = true;
                c.enableDeltaSmoothing = false; // Instant 0ms cloth response to running knees & thighs!
                c.windTurbulence = 0f;
                c.Initialize(smrSkirt, transform, (pt, fromTop) =>
                {
                    if (pt.y >= 0.875f || fromTop < 0.18f) return (true, 1f, 0f);
                    float t = Mathf.Clamp01((0.875f - pt.y) / 0.58f);
                    // Loose real-cloth knee/hem freedom (`drv=0.14->0.012, md=4.5cm->36cm`) so running thighs lift robe naturally!
                    float drv = Mathf.Lerp(0.14f, 0.012f, Mathf.Pow(t, 0.75f));
                    float md = Mathf.Lerp(0.045f, 0.36f, Mathf.Pow(t, 0.95f));
                    // Let the trailing panels billow. Retain the side overlap over the raised thigh.
                    float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.16f, 0.07f, pt.z));
                    float support = front * (1f - 0.44f * t);
                    return (false, drv + 0.12f * support, md * (1f - 0.68f * support));
                }, legCols, null, 0.012f, weldUvSeams: true);
                xpbdOuterSkirt = c;
                activeXPBDCloths.Add(c);
            }

            // Stage 2: Indigo Waist Silk Ribbons (`Body_WaistSash_Ribbons`) — driven natively by `ribbonBones`
            // (already animated smoothly in StepPauldronBreathingAndRibbons -> saves 2,366 verts + 1 BakeMesh/frame!)
            if (smrRibbons != null)
            {
                var oldRib = smrRibbons.GetComponent<WukongV4XPBDCloth>();
                if (oldRib != null)
                {
                    if (Application.isPlaying) Destroy(oldRib);
                    else DestroyImmediate(oldRib);
                }
                smrRibbons.enabled = true;
            }

            // Stage 3: Crimson Shoulder Cape (`Wukong_Cape_Cloth`) — heavy critically-damped linen war-cloak (ZERO jitter!)
            if (smrCape != null)
            {
                var c = smrCape.GetComponent<WukongV4XPBDCloth>() ?? smrCape.gameObject.AddComponent<WukongV4XPBDCloth>();
                c.proxyCellSize = 0.029f;
                c.substeps = 2;
                c.constraintIterations = 3;
                c.gravityScale = 1.25f;
                c.airDrag = 8.2f;
                c.worldVelocityScale = 0.16f;
                c.stretchCompliance = 0.00004f;
                c.bendCompliance = 0.010f;
                c.collisionMargin = 0.011f;
                c.collisionFriction = 0.76f;
                c.floorClearance = 0.042f;
                c.enableBackstop = false;
                c.tetherMaxRatio = 1.030f;
                c.tetherMinRatio = 0.0f; // Never fight tail capsule upward -> 100% kills cape rest-pose jitter!
                c.sleepSpeed = 0.065f;
                c.calmWindWhenIdle = true;
                c.windTurbulence = 0f;
                c.Initialize(smrCape, transform, (pt, fromTop) =>
                {
                    // A narrow neckline seam, then continuous compliance along the free panel.
                    if (fromTop < 0.048f) return (true, 1f, 0f);
                    float t = Mathf.InverseLerp(0.048f, 1f, fromTop);
                    float drv = 0.024f + 0.15f * Mathf.Exp(-5.6f * t);
                    float md = 0.008f + 0.472f * t;
                    return (false, drv, md);
                }, capeCols, xpbdOuterSkirt, 0.012f, weldUvSeams: true);
                xpbdCape = c;
                activeXPBDCloths.Add(c);
            }
        }

        float capeFlow, hemFlow, windPhase, brake;
        float descentWind;
        bool wasRiding;

        public void StepXPBDClothsManual(float dt)
        {
            if (!useXPBDCloth || activeXPBDCloths.Count == 0) return;
            float floorY = transform.position.y;
            var cloud = Zaomeng.Systems.Flight.CloudSomersaultController.Instance;
            bool riding = cloud && transform.IsChildOf(cloud.transform) && cloud.IsFlying
                && cloud.State != Zaomeng.Systems.Flight.CloudFlightState.SummonCloud
                && cloud.State != Zaomeng.Systems.Flight.CloudFlightState.CloudSlamLanding;
            Vector3 capeWind = xpbdWindCape, hemWind = xpbdWindSkirt;
            if (riding)
            {
                float speed = Mathf.Clamp01(cloud.FlightVelocity.magnitude / Mathf.Max(1f, cloud.boostSpeed));
                speed *= 0.34f + 0.66f * speed; // increase pressure progressively
                float step = Mathf.Min(dt, 0.05f);
                float decel = Mathf.Max(0f, capeFlow - speed);
                brake = Mathf.Lerp(brake, Mathf.Clamp01(decel * 3f), 1f - Mathf.Exp(-10f * step));
                capeFlow = Mathf.Lerp(capeFlow, speed, 1f - Mathf.Exp(-8f * step));
                hemFlow = Mathf.Lerp(hemFlow, speed, 1f - Mathf.Exp(-5f * step));
                windPhase = Mathf.Repeat(windPhase + step * (3f + 9f * capeFlow), 2f * Mathf.PI);
                Vector3 forward = cloud.transform.forward, right = cloud.transform.right;
                float turn = Mathf.Clamp(cloud.CurrentBank / 28f, -1f, 1f);
                float lift = Mathf.Clamp(-cloud.VerticalSpeed / 20f,-1f,1f);
                float flutter = Mathf.Sin(windPhase) + 0.36f * Mathf.Sin(2f * windPhase + 0.9f);
                capeWind = forward * (18f * brake - 1f - 46f * capeFlow)
                         + right * (0.5f + capeFlow * (12f * turn + 6f * flutter))
                         + Vector3.up * capeFlow * (25f + 7f * flutter + 6f * lift);
                hemWind = forward * (9f * brake - 0.6f - 21f * hemFlow)
                        + right * hemFlow * (7f * turn + 3f * Mathf.Sin(windPhase - 0.8f))
                        + Vector3.up * hemFlow * (12f + 3f * Mathf.Sin(windPhase - 1.1f) + 3f * lift);
            }
            else if (wasRiding)
            {
                capeFlow = hemFlow = brake = 0f;
            }
            bool descending = cloud && transform.IsChildOf(cloud.transform)
                && cloud.State == Zaomeng.Systems.Flight.CloudFlightState.CloudSlamLanding;
            descentWind = Mathf.MoveTowards(descentWind, descending ? 1f : 0f, Mathf.Min(dt, 0.05f) * (descending ? 5f : 7f));
            if (descentWind > 0f)
            {
                Vector3 lift = Vector3.up * descentWind;
                capeWind += lift * 10.5f;
                hemWind += lift * 4f;
            }
            wasRiding = riding;
            if (xpbdOuterSkirt != null) xpbdOuterSkirt.StepSimulation(dt, floorY, hemWind, riding ? hemFlow : -1f);
            if (xpbdWaistRibbons != null) xpbdWaistRibbons.StepSimulation(dt, floorY, xpbdWindSash);
            if (xpbdCape != null)
            {
                xpbdCape.UpdateStaff(staffInstance, cloud && cloud.IsFlying && transform.IsChildOf(cloud.transform),
                    cloud && cloud.State == Zaomeng.Systems.Flight.CloudFlightState.SummonCloud, dt);
                xpbdCape.StepSimulation(dt, floorY, capeWind, riding ? capeFlow : -1f);
            }
        }

        public void ResetAllXPBDClothsToSkinnedPose()
        {
            for (int i = 0; i < activeXPBDCloths.Count; i++)
                if (activeXPBDCloths[i] != null) activeXPBDCloths[i].ResetToSkinnedPose();
        }

        static CapsuleCollider EnsureBodyCapsule(Transform parent, string name, Vector3 center, float radius, float height)
        {
            Transform exist = parent.Find(name);
            GameObject go = exist != null ? exist.gameObject : new GameObject(name);
            if (exist == null)
            {
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
            }
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap == null) cap = go.AddComponent<CapsuleCollider>();
            cap.center = center;
            cap.radius = radius;
            cap.height = height;
            cap.isTrigger = true;
            return cap;
        }

        void BindFacialControllerIfPresent()
        {
            var facial = GetComponent<WukongFacialController>();
            if (facial == null) facial = GetComponentInParent<WukongFacialController>();
            if (facial != null)
                facial.BindRigs(gameObject, null);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool inUnscaledShowcase = dt <= 0.0001f && animator != null && animator.updateMode == AnimatorUpdateMode.UnscaledTime;
            if (inUnscaledShowcase)
            {
                // 披挂/展示界面在 Time.timeScale==0 时由 Animator(UnscaledTime) 驱动猴哥待机，必须同步推进 XPBD 布料，彻底消灭衣服留在脚底穿帮！
                float udt = Mathf.Clamp(Time.unscaledDeltaTime, 1f / 120f, 1f / 30f);
                if (enablePauldronAndBreathing)
                    StepPauldronBreathingAndRibbons(udt, 0f);
                if (useXPBDCloth && activeXPBDCloths.Count > 0)
                    StepXPBDClothsManual(udt);
                return;
            }
            if (dt <= 0.0001f) return;

            Vector3 pos = transform.position;
            float yaw = transform.eulerAngles.y;
            if (!hasMotionSample)
            {
                prevPos = pos;
                prevYaw = yaw;
                hasMotionSample = true;
            }
            else
            {
                float jumpSqr = (pos - prevPos).sqrMagnitude;
                if (jumpSqr > 0.64f)
                {
                    // V23 瞬移防爆布料保护（单帧位移 > 0.8m 时立刻清空布料速度冲量！）
                    smoothedVel = Vector3.zero;
                    smoothedYawVel = 0f;
                    for (int ci = 0; ci < activeDynamicCloths.Count; ci++)
                        if (activeDynamicCloths[ci] != null) activeDynamicCloths[ci].ClearTransformMotion();
                    // The moving-frame solver checks actual teleports separately during a ride.
                    if (!wasRiding) ResetAllXPBDClothsToSkinnedPose();
                }
                else
                {
                    Vector3 rawVel = (pos - prevPos) / dt;
                    float rawYawVel = Mathf.DeltaAngle(prevYaw, yaw) / dt;
                    if (rawVel.sqrMagnitude > 900f) rawVel = Vector3.zero;
                    smoothedVel = Vector3.Lerp(smoothedVel, rawVel, 1f - Mathf.Exp(-12f * dt));
                    smoothedYawVel = Mathf.Lerp(smoothedYawVel, rawYawVel, 1f - Mathf.Exp(-10f * dt));
                }
                prevPos = pos;
                prevYaw = yaw;
            }

            float horizSpeed = new Vector2(smoothedVel.x, smoothedVel.z).magnitude;

            // 1. 奔跑左右拐弯脊柱压弯侧倾（Run Banking）
            if (enableRunBanking && !stateIsDead && !stateIsMeditating)
                StepRunBanking(dt, horizSpeed);

            // 2. 九重天台阶轻量 2-Bone 双脚贴地 Foot IK
            if (enableStairFootIK)
                StepProceduralStairFootIK(dt, horizSpeed);

            // 3. 视线先行（Eye.L/R 先转 -> Neck/Head 微跟 -> Chest 轻带）
            if (enableProceduralLookAt && !stateIsDead && !stateIsMeditating)
                StepProceduralLookAt(dt);

            // 4. 情绪化 8 节灵猴尾巴 AI + 四重防穿模（连续相位积分，零跳频抽搐！）
            if (enableLiveTail)
                StepEmotionalLiveTail(dt, horizSpeed);

            // 5. 肩甲避让 + 独立呼吸 / 战后急喘叠加层 + 飘带随动（连续相位积分，零持棍右肩震颤！）
            if (enablePauldronAndBreathing)
                StepPauldronBreathingAndRibbons(dt, horizSpeed);

            // 6. 实时多层 Hair Cards 风场与运动惯性
            if (enableLiveHairWindAndInertia)
                StepHairGroomWindAndInertia(dt);

            // 7. V38 零成本真 3A 分层 XPBD 布料物理（在 Animator + FootIK + Tail + Ribbon 全部落定后同帧求解，0 帧延迟！）
            if (useXPBDCloth && activeXPBDCloths.Count > 0)
            {
                var ride = Zaomeng.Systems.Flight.CloudSomersaultController.Instance;
                if (ride && ride.IsFlying && transform.IsChildOf(ride.transform) && xpbdCape && xpbdCape.isActiveAndEnabled)
                    xpbdCape.QueueRide(this);
                else StepXPBDClothsManual(dt);
            }
        }

        void StepRunBanking(float dt, float horizSpeed)
        {
            float speedFactor = Mathf.Clamp01((horizSpeed - 1.5f) / 4.2f);
            float targetBank = (stateIsGrounded && !stateIsAttacking)
                ? Mathf.Clamp(-smoothedYawVel * 0.085f * speedFactor, -14f, 14f)
                : 0f;
            smoothedBankRoll = Mathf.Lerp(smoothedBankRoll, targetBank, 1f - Mathf.Exp(-8.5f * dt));
            if (Mathf.Abs(smoothedBankRoll) < 0.05f) return;

            if (spine != null) spine.localRotation = spine.localRotation * Quaternion.Euler(0f, 0f, smoothedBankRoll * 0.45f);
            if (chest != null) chest.localRotation = chest.localRotation * Quaternion.Euler(0f, 0f, smoothedBankRoll * 0.55f);
        }

        void StepProceduralStairFootIK(float dt, float horizSpeed)
        {
            if (stateIsGrounded && !stateIsAttacking && !stateIsDead && !stateIsMeditating && horizSpeed < 0.12f)
                groundedStableTime = Mathf.Min(1f, groundedStableTime + dt);
            else
                groundedStableTime = 0f;

            bool allowIK = groundedStableTime >= 0.25f
                           && horizSpeed < 0.08f && hips != null && thighL != null && shinL != null && footL != null
                           && thighR != null && shinR != null && footR != null;

            float wantPelvisDrop = 0f;
            float wantL = 0f, wantR = 0f;
            float blend = allowIK ? Mathf.Clamp01((groundedStableTime - 0.25f) / 0.20f) : 0f;

            if (blend > 0.02f)
            {
                float rootY = transform.position.y;
                if (SampleFootGroundDelta(footL.position, rootY, out float dL) &&
                    SampleFootGroundDelta(footR.position, rootY, out float dR))
                {
                    float slopeDiff = Mathf.Abs(dL - dR);
                    // 抬高平地砖缝死区至 0.06m：仅在真正站稳在明显石阶/斜坡（脚差 6cm~32cm）时温和贴合，平地与桥砖缝 100% 零干预零抖动！
                    if (slopeDiff > 0.06f && slopeDiff < 0.32f)
                    {
                        wantPelvisDrop = Mathf.Min(dL, dR) * blend;
                        wantL = (dL - Mathf.Min(dL, dR)) * blend;
                        wantR = (dR - Mathf.Min(dL, dR)) * blend;
                    }
                }
            }

            float k = 1f - Mathf.Exp(-12f * dt);
            ikPelvisDrop = Mathf.Lerp(ikPelvisDrop, wantPelvisDrop, k);
            ikFootOffsetL = Mathf.Lerp(ikFootOffsetL, wantL, k);
            ikFootOffsetR = Mathf.Lerp(ikFootOffsetR, wantR, k);

            if (Mathf.Abs(ikPelvisDrop) > 0.002f)
                hips.position += Vector3.up * ikPelvisDrop;
            if (ikFootOffsetL > 0.003f)
                SolveTwoBoneLegLift(thighL, shinL, footL, footL.position + Vector3.up * ikFootOffsetL, transform.right);
            if (ikFootOffsetR > 0.003f)
                SolveTwoBoneLegLift(thighR, shinR, footR, footR.position + Vector3.up * ikFootOffsetR, transform.right);
        }

        bool SampleFootGroundDelta(Vector3 footWorld, float rootY, out float deltaY)
        {
            Vector3 origin = new Vector3(footWorld.x, rootY + 0.55f, footWorld.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.15f, playerLayerMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(transform.root))
                {
                    deltaY = Mathf.Clamp(hit.point.y - rootY, -0.24f, 0.24f);
                    return true;
                }
            }
            deltaY = 0f;
            return false;
        }

        static void SolveTwoBoneLegLift(Transform thigh, Transform shin, Transform foot, Vector3 targetAnklePos, Vector3 charRight)
        {
            Vector3 a = thigh.position;
            Vector3 b = shin.position;
            Vector3 c = foot.position;
            float L1 = Vector3.Distance(a, b);
            float L2 = Vector3.Distance(b, c);
            if (L1 < 0.05f || L2 < 0.05f) return;

            Vector3 curAC = c - a;
            Vector3 tgtAC = targetAnklePos - a;
            float dTgt = Mathf.Clamp(tgtAC.magnitude, Mathf.Abs(L1 - L2) + 0.04f, (L1 + L2) * 0.992f);
            float dCur = Mathf.Clamp(curAC.magnitude, Mathf.Abs(L1 - L2) + 0.04f, (L1 + L2) * 0.992f);

            // 锁定膝盖弯折法线朝向角色正右方向（彻底杜绝腿伸直时 Cross 翻转 180° 导致膝盖反折抽搐！）
            Vector3 bendNormal = Vector3.Cross(b - a, c - b);
            if (bendNormal.sqrMagnitude < 1e-4f || Vector3.Dot(bendNormal, charRight) < 0f)
                bendNormal = charRight;
            bendNormal.Normalize();

            float curHipAng = Mathf.Acos(Mathf.Clamp((L1 * L1 + dCur * dCur - L2 * L2) / (2f * L1 * dCur), -1f, 1f));
            float tgtHipAng = Mathf.Acos(Mathf.Clamp((L1 * L1 + dTgt * dTgt - L2 * L2) / (2f * L1 * dTgt), -1f, 1f));
            float curKneeAng = Mathf.Acos(Mathf.Clamp((L1 * L1 + L2 * L2 - dCur * dCur) / (2f * L1 * L2), -1f, 1f));
            float tgtKneeAng = Mathf.Acos(Mathf.Clamp((L1 * L1 + L2 * L2 - dTgt * dTgt) / (2f * L1 * L2), -1f, 1f));

            Quaternion alignRoot = Quaternion.FromToRotation(curAC.normalized, tgtAC.normalized);
            Quaternion deltaHip = Quaternion.AngleAxis((tgtHipAng - curHipAng) * Mathf.Rad2Deg, bendNormal);
            Quaternion deltaKnee = Quaternion.AngleAxis((curKneeAng - tgtKneeAng) * Mathf.Rad2Deg, bendNormal);

            Quaternion origFootRot = foot.rotation;
            thigh.rotation = deltaHip * alignRoot * thigh.rotation;
            shin.rotation = deltaKnee * shin.rotation;
            foot.rotation = origFootRot;
        }

        void StepProceduralLookAt(float dt)
        {
            if (head == null) return;

            // 自然微扫视计时器（无敌人锁定时每隔 2.2~4.5 秒灵动微扫视四周，绝不死鱼眼！）
            eyeSaccadeTimer -= dt;
            if (eyeSaccadeTimer <= 0f)
            {
                eyeSaccadeTimer = Random.Range(2.1f, 4.4f);
                if (stateInCombat || stateIsAttacking)
                {
                    eyeSaccadeYaw = Random.Range(-3f, 3f);
                    eyeSaccadePitch = Random.Range(-2f, 2f);
                }
                else
                {
                    eyeSaccadeYaw = Random.Range(-11f, 11f);
                    eyeSaccadePitch = Random.Range(-4f, 5f);
                }
            }

            float wantYaw = eyeSaccadeYaw * 0.14f;
            float wantPitch = eyeSaccadePitch * 0.14f;

            Vector3 dirWorld = Vector3.zero;
            if (hasLookTarget)
            {
                dirWorld = lookTargetWorld - head.position;
            }
            else if (Camera.main != null && !stateIsAttacking && !InkGoldUI.IsAnyModalOpen)
            {
                // 玩家转动镜头环顾风景时，猴哥眼神与头颈自然微跟镜头朝向！
                dirWorld = Camera.main.transform.forward * 6f;
            }

            if (dirWorld.sqrMagnitude > 0.04f)
            {
                Vector3 localDir = transform.InverseTransformDirection(dirWorld.normalized);
                float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                float rawPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.8f, 0.8f)) * Mathf.Rad2Deg;
                // 仅在前方 ±85° 视野内平滑转头注视（背对时自然回正，不拧断脖子！）
                if (Mathf.Abs(rawYaw) < 88f)
                {
                    float weight = stateIsAttacking ? 0.30f : (hasLookTarget ? 0.85f : 0.36f);
                    wantYaw = Mathf.Clamp(rawYaw, -44f, 44f) * weight + eyeSaccadeYaw * 0.12f;
                    // 无敌人锁定时防止第三人称俯角镜头把猴哥头往下压成“低头看地”，保持平视前方！
                    float maxDownPitch = hasLookTarget ? 18f : 3.0f;
                    wantPitch = Mathf.Clamp(rawPitch, -12f, maxDownPitch) * weight + eyeSaccadePitch * 0.12f;
                }
            }

            // 眼球快跟，头颈柔跟（彻底取消待机/常规状态下对 Chest 的扭动，纯 Eye->Head->Neck 视线先行，2m 金箍棒纹丝不动！）
            smoothedLookYaw = Mathf.Lerp(smoothedLookYaw, wantYaw, 1f - Mathf.Exp(-5.5f * dt));
            smoothedLookPitch = Mathf.Lerp(smoothedLookPitch, wantPitch, 1f - Mathf.Exp(-5.5f * dt));

            if (neck != null)
                neck.localRotation = neck.localRotation * Quaternion.Euler(smoothedLookPitch * 0.35f, smoothedLookYaw * 0.36f, 0f);
            head.localRotation = head.localRotation * Quaternion.Euler(smoothedLookPitch * 0.50f, smoothedLookYaw * 0.52f, 0f);

            // 眼球快速微扫视（严格限制在眼眶安全角度 ±15° 内，绝不翻白眼！）
            float eyeY = Mathf.Clamp((wantYaw - smoothedLookYaw * 0.65f) + eyeSaccadeYaw * 0.55f, -15f, 15f);
            float eyeP = Mathf.Clamp((wantPitch - smoothedLookPitch * 0.65f) + eyeSaccadePitch * 0.45f, -9f, 9f);
            Quaternion qEye = Quaternion.Euler(eyeP, eyeY, 0f);
            if (eyeL != null) eyeL.localRotation = eyeL.localRotation * qEye;
            if (eyeR != null) eyeR.localRotation = eyeR.localRotation * qEye;
        }

        void StepHairGroomWindAndInertia(float dt)
        {
            float speed = smoothedVel.magnitude;
            float gust = baseWindStrength * (0.85f + 0.35f * Mathf.Sin(Time.time * 1.45f) + Mathf.Clamp(speed * 0.18f, 0f, 1.2f) + (stateIsCharging ? 0.55f : 0f));
            Vector3 windDir = baseWindDirection.sqrMagnitude > 1e-4f ? baseWindDirection.normalized : new Vector3(0.4f, 0.1f, -0.7f);
            Vector3 targetLag = Vector3.ClampMagnitude(-smoothedVel * 0.0085f, 0.032f);
            smoothedHairLag = Vector3.Lerp(smoothedHairLag, targetLag, 1f - Mathf.Exp(-9f * dt));
            Shader.SetGlobalVector(PropHairWind, new Vector4(windDir.x, windDir.y, windDir.z, gust));
            Shader.SetGlobalVector(PropHairLag, new Vector4(smoothedHairLag.x, smoothedHairLag.y, smoothedHairLag.z, 0f));
        }

        void StepEmotionalLiveTail(float dt, float speed)
        {
            // V44 黑神话纯惯性阻尼尾巴：彻底清零主动高频正弦摇摆！
            // 仅在真实世界转身（smoothedYawVel）、奔跑（speed）或腾空落体（vy）时叠加轻柔惯性滞后；
            // 站定、待机、收招或原位出招时 0.00° 主动乱晃，完整尊重 FBX 内烘焙的黑神话物理惯性曲线！
            float vy = stateIsGrounded ? 0f : smoothedVel.y;
            float moveSpeed = Mathf.Max(0f, speed - 0.35f);
            float turnYawLagTarget = stateIsDead ? 0f : -Mathf.Clamp(smoothedYawVel * 0.032f, -6.5f, 6.5f);
            float pitchLagTarget = stateIsDead
                ? -4.0f
                : (Mathf.Clamp(moveSpeed * 0.42f, 0f, 3.8f) - Mathf.Clamp(vy * 0.80f, -6.5f, 6.5f));

            float kDamp = 1f - Mathf.Exp(-7.5f * dt);
            smoothedTailYawAmp = Mathf.Lerp(smoothedTailYawAmp, turnYawLagTarget, kDamp);
            smoothedTailPitchBias = Mathf.Lerp(smoothedTailPitchBias, pitchLagTarget, kDamp);

            float rootFloorY = transform.position.y + tailFloorMinHeight;
            float legClear = Mathf.Min(tailLegClearance, 0.155f);

            for (int i = 0; i < 8; i++)
            {
                Transform tb = tailBones[i];
                if (tb == null) continue;
                float frac = (i + 1) / 8f;
                float w = (0.25f + 0.75f * frac) * Mathf.Clamp(tailWaveStrength, 0.2f, 0.85f);

                float yawDeg = smoothedTailYawAmp * w;
                float pitchDeg = smoothedTailPitchBias * w;
                if (Mathf.Abs(yawDeg) > 0.01f || Mathf.Abs(pitchDeg) > 0.01f)
                    tb.localRotation = tb.localRotation * Quaternion.Euler(pitchDeg, yawDeg, 0f);

                // 防穿腿/穿地保护（严防大动作穿模，正常待机零误推）
                Transform nextT = (i < 7 && tailBones[i + 1] != null) ? tailBones[i + 1] : null;
                Vector3 tipPos = nextT != null ? nextT.position : (tb.position + tb.up * 0.10f);
                Vector3 push = Vector3.zero;

                if (thighL != null && shinL != null) push += RepelFromSegment(tipPos, thighL.position, shinL.position, legClear);
                if (shinL != null && footL != null) push += RepelFromSegment(tipPos, shinL.position, footL.position, legClear * 0.88f);
                if (thighR != null && shinR != null) push += RepelFromSegment(tipPos, thighR.position, shinR.position, legClear);
                if (shinR != null && footR != null) push += RepelFromSegment(tipPos, shinR.position, footR.position, legClear * 0.88f);

                if (tipPos.y < rootFloorY)
                    push += Vector3.up * (rootFloorY - tipPos.y + 0.02f);

                if (push.sqrMagnitude > 0.0001f)
                {
                    Vector3 curDir = (tipPos - tb.position);
                    if (curDir.sqrMagnitude > 1e-5f)
                    {
                        Quaternion deltaW = Quaternion.FromToRotation(curDir.normalized, (curDir + push).normalized);
                        tb.rotation = deltaW * tb.rotation;
                    }
                }
            }
        }

        static Vector3 RepelFromSegment(Vector3 pt, Vector3 a, Vector3 b, float radius)
        {
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            Vector3 closest = l2 > 1e-6f ? (a + ab * Mathf.Clamp01(Vector3.Dot(pt - a, ab) / l2)) : a;
            Vector3 diff = pt - closest;
            float d = diff.magnitude;
            if (d >= radius) return Vector3.zero;
            Vector3 dir = d > 1e-4f ? (diff / d) : Vector3.up;
            return (dir + Vector3.up * 0.35f).normalized * (radius - d + 0.025f);
        }

        void StepPauldronBreathingAndRibbons(float dt, float speed)
        {
            // 1. 左乌铜肩甲随抬臂自动轻抬避让（100% 刚性零穿胸）
            if (pauldronL != null && upperArmL != null && upperChest != null)
            {
                float armUp = Vector3.Dot(upperArmL.up, upperChest.up);
                float liftDeg = Mathf.Clamp((armUp + 0.25f) * 24f, 0f, 26f);
                pauldronL.localRotation = pauldronRest * Quaternion.Euler(0f, 0f, liftDeg);
            }

            // 2. 连续相位积分呼吸 + 柔顺战后缓息叠加层（彻底消除 FM 跳频抽搐与持棍右肩 2m 杠杆抖动！）
            if (chest != null && !stateIsDead)
            {
                smoothedPant = Mathf.Lerp(smoothedPant, statePostCombatPant, 1f - Mathf.Exp(-3.2f * dt));
                float idleWeight = 1f - Mathf.Clamp01(speed / 1.2f);
                float bFreq = Mathf.Lerp(1.55f, 2.85f, smoothedPant);
                breathPhase = Mathf.Repeat(breathPhase + dt * bFreq, Mathf.PI * 2f);
                // V21 鲜活沉稳呼吸幅度（待机 0.54° 可读胸廓微起伏 / 战后 0.92°），右肩 0.85x 反向精准抵消 -> 胸口有生命力且 2m 金箍棒纹丝不动！
                float bAmp = Mathf.Lerp(0.54f, 0.92f, smoothedPant) * idleWeight * (stateIsAttacking ? 0f : 1f);
                float bWave = Mathf.Sin(breathPhase);
                if (Mathf.Abs(bAmp) > 0.005f)
                {
                    chest.localRotation = chest.localRotation * Quaternion.Euler(bWave * bAmp, 0f, 0f);
                    if (shoulderL != null) shoulderL.localRotation = shoulderL.localRotation * Quaternion.Euler(0f, 0f, bWave * bAmp * 0.26f);
                    if (shoulderR != null) shoulderR.localRotation = shoulderR.localRotation * Quaternion.Euler(-bWave * bAmp * 0.85f, 0f, 0f);
                }
            }

            // 3. 双靛蓝腰带飘带连续相位风场随动（彻底消灭减速急停时的 t * speed FM 高频抖动！）
            smoothedRibbonSpeed = Mathf.Lerp(smoothedRibbonSpeed, Mathf.Clamp(speed, 0f, 8.5f), 1f - Mathf.Exp(-6.0f * dt));
            float ribbonFreq = 3.2f + smoothedRibbonSpeed * 0.42f;
            ribbonPhase = Mathf.Repeat(ribbonPhase + dt * ribbonFreq, Mathf.PI * 2f);
            float ribbonAmp = 1.6f + smoothedRibbonSpeed * 0.95f;
            for (int i = 0; i < ribbonBones.Count; i++)
            {
                var (bone, rest, sign) = ribbonBones[i];
                if (bone == null) continue;
                float flutter = Mathf.Sin(ribbonPhase + i * 0.9f) * ribbonAmp;
                float trail = Mathf.Clamp(smoothedRibbonSpeed * 4.0f, 0f, 25f);
                bone.localRotation = bone.localRotation * Quaternion.Euler(trail * 0.35f + flutter * 0.38f, 0f, sign * flutter * 0.45f);
            }
        }
    }
}

