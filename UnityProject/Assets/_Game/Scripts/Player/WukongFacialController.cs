using System.Linq;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 悟空（档位 2）四层动作 × 表情实时联动控制器：
    ///   Layer 0: 生理自律层（自然随机眨眼、双眨、眼睑随眼球俯仰联动；发力/聚力时自动抑制眨眼）
    ///   Layer 1: 视线追踪层（Eye.R/L 独立眼球骨，锁定敌人 > 眼先于头转向 > 待机扫视与瞟镜头）
    ///   Layer 2: 动作状态情绪层（待机/奔跑/落地/E烈焰闪/Q火眼金睛/R烈焰风暴/F七十二斩/T火魔斩/G筋斗云）
    ///   Layer 3: 战斗瞬时脉冲层（重砸四拍“蓄力→怒吼→顿帧咬牙→收势坏笑”、普攻发力、受击瞬态痛呼）
    /// 同步驱动 WukongNativeVisual 下的 visual（移动/技能）与 attackVisual（原生连招）双套骨架与 18 个 BlendShapes。
    /// </summary>
    [DefaultExecutionOrder(140)]
    public sealed class WukongFacialController : MonoBehaviour
    {
        [Header("Layer 0 · 生理自律")]
        [SerializeField] float blinkIntervalMin = 2.6f;
        [SerializeField] float blinkIntervalMax = 5.2f;
        [SerializeField] float blinkDuration = 0.15f;
        [Range(0f, 1f)] [SerializeField] float doubleBlinkChance = 0.22f;

        [Header("Layer 1 · 视线与镜头互动转头")]
        [SerializeField] float maxEyeYaw = 20f;
        [SerializeField] float maxEyePitch = 13f;
        [SerializeField] float eyeTrackSpeed = 16f;
        [SerializeField] float maxHeadYaw = 46f;
        [SerializeField] float maxHeadPitch = 20f;
        [SerializeField] float maxNeckYaw = 16f;
        [SerializeField] float maxNeckPitch = 8f;
        [SerializeField] float headTrackSpeed = 6.5f;
        [SerializeField] float cameraInteractMaxYaw = 122f;
        [SerializeField] float cameraInteractMaxDist = 16f;
        [SerializeField] bool enableCameraLookAt = true;

        [Header("平滑速率")]
        [SerializeField] float blendRiseSpeed = 14f;
        [SerializeField] float blendFallSpeed = 8f;

        sealed class FacialRig
        {
            public Transform root;
            public Transform neck, head, eyeR, eyeL, jaw;
            public Quaternion eyeRLocalRest, eyeLLocalRest, jawLocalRest;
            public SkinnedMeshRenderer faceSmr;
            public SkinnedMeshRenderer browSmr;

            public int iBlinkR = -1, iBlinkL = -1, iRelax = -1, iSquintR = -1, iSquintL = -1;
            public int iLookUp = -1, iLookDown = -1;
            public int iBrowFurrow = -1, iBrowRaise = -1;
            public int iSmile = -1, iSmirkR = -1, iSmirkL = -1, iFierce = -1, iPout = -1;
            public int iJawOpen = -1, iMouthA = -1, iMouthO = -1, iMouthE = -1;
            public int iBrowMeshFurrow = -1, iBrowMeshRaise = -1;

            public bool Valid => faceSmr != null && head != null;
        }

        // BlendShape 实时状态（0..1）
        struct FacialState
        {
            public float blinkR, blinkL, relax, squintR, squintL, lookUp, lookDown;
            public float browFurrow, browRaise;
            public float smile, smirkR, smirkL, fierce, pout;
            public float jawOpen, mouthA, mouthO, mouthE;
            public float eyeYaw, eyePitch, jawDeg;
            public float neckYaw, neckPitch, headYaw, headPitch, headTilt;
        }

        FacialRig locomotionRig;
        FacialRig attackRig;
        TravelCombat combat;
        Motor3D motor;
        Damageable health;
        LockOnSystem lockOn;
        Animator motionSource;

        FacialState cur;
        float nextBlinkAt;
        float blinkStartAt = -10f;
        bool pendingDoubleBlink;
        bool wasCombatTense;
        bool wasGrounded = true;
        float landPulseUntil = -10f;
        float hurtStartedAt = -10f;
        float smirkAfterCombatUntil = -10f;

        // Layer 1 待机微扫视与镜头互动注视状态
        float nextSaccadeAt;
        float idleSaccadeYaw, idleSaccadePitch;
        bool cameraEngaged;
        float cameraContactTimer;
        Vector3 prevRootPos, smoothedVel;
        bool hasPrevPos;

        // 外部剧情/预览覆盖模式（空字符串 = 正常四层游戏联动）
        string previewPreset;

        void Awake()
        {
            combat = GetComponent<TravelCombat>();
            motor = GetComponent<Motor3D>();
            health = GetComponent<Damageable>();
            lockOn = GetComponent<LockOnSystem>();
            motionSource = GetComponentInChildren<Animator>();
            nextBlinkAt = Time.time + Random.Range(1.2f, 2.8f);
            nextSaccadeAt = Time.time + Random.Range(1.5f, 3.0f);
        }

        void OnEnable()
        {
            if (health != null) health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        /// <summary>由 WukongNativeVisual.Start 在实例化双套模型后调用。</summary>
        public void BindRigs(GameObject locomotionRoot, GameObject attackRoot)
        {
            locomotionRig = BuildRig(locomotionRoot);
            attackRig = BuildRig(attackRoot);
        }

        /// <summary>供 QA 截屏或剧情系统直接预览指定表情预设（传 null/空字符串 恢复实时联动）。</summary>
        public void SetPreviewPreset(string presetName)
        {
            previewPreset = presetName;
            if (!string.IsNullOrEmpty(presetName))
            {
                var st = BuildPresetState(presetName);
                cur = st;
                ApplyToRig(locomotionRig, cur);
                ApplyToRig(attackRig, cur);
            }
        }

        /// <summary>静态工具：直接在任意单个 Wukong_Tier2 实例上应用预设表情（供 Editor 离屏验收用）。</summary>
        public static void ApplyPreviewStatic(GameObject root, string presetName)
        {
            var rig = BuildRig(root);
            if (rig == null || !rig.Valid) return;
            var st = BuildPresetState(presetName);
            ApplyToRig(rig, st);
        }

        void OnDamaged(DamageInfo info)
        {
            hurtStartedAt = Time.time;
        }

        void LateUpdate()
        {
            if (locomotionRig == null && attackRig == null)
            {
                // 兜底自动查找（以防单独挂在模型上使用）
                var native = transform.Find("Wukong Native");
                var atk = transform.Find("Wukong Native Attack");
                if (native || atk) BindRigs(native ? native.gameObject : null, atk ? atk.gameObject : null);
                else BindRigs(gameObject, null);
            }

            if (!string.IsNullOrEmpty(previewPreset))
            {
                ApplyToRig(locomotionRig, cur);
                ApplyToRig(attackRig, cur);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (hasPrevPos)
            {
                Vector3 instVel = (transform.position - prevRootPos) / dt;
                smoothedVel = Vector3.Lerp(smoothedVel, instVel, 1f - Mathf.Exp(-14f * dt));
            }
            prevRootPos = transform.position;
            hasPrevPos = true;

            FacialState target = EvaluateFourLayers(dt);

            // 平滑过渡：情绪平滑阻尼，眨眼与受击脉冲保持凌厉响应
            cur.blinkR = target.blinkR;
            cur.blinkL = target.blinkL;
            cur.relax = SmoothVal(cur.relax, target.relax, dt);
            cur.squintR = SmoothVal(cur.squintR, target.squintR, dt);
            cur.squintL = SmoothVal(cur.squintL, target.squintL, dt);
            cur.lookUp = SmoothVal(cur.lookUp, target.lookUp, dt);
            cur.lookDown = SmoothVal(cur.lookDown, target.lookDown, dt);
            cur.browFurrow = SmoothVal(cur.browFurrow, target.browFurrow, dt);
            cur.browRaise = SmoothVal(cur.browRaise, target.browRaise, dt);
            cur.smile = SmoothVal(cur.smile, target.smile, dt);
            cur.smirkR = SmoothVal(cur.smirkR, target.smirkR, dt);
            cur.smirkL = SmoothVal(cur.smirkL, target.smirkL, dt);
            cur.fierce = SmoothVal(cur.fierce, target.fierce, dt);
            cur.pout = SmoothVal(cur.pout, target.pout, dt);
            cur.jawOpen = SmoothVal(cur.jawOpen, target.jawOpen, dt);
            cur.mouthA = SmoothVal(cur.mouthA, target.mouthA, dt);
            cur.mouthO = SmoothVal(cur.mouthO, target.mouthO, dt);
            cur.mouthE = SmoothVal(cur.mouthE, target.mouthE, dt);

            float headK = 1f - Mathf.Exp(-headTrackSpeed * dt);
            float neckK = 1f - Mathf.Exp(-(headTrackSpeed * 0.85f) * dt);
            cur.neckYaw = Mathf.Lerp(cur.neckYaw, target.neckYaw, neckK);
            cur.neckPitch = Mathf.Lerp(cur.neckPitch, target.neckPitch, neckK);
            cur.headYaw = Mathf.Lerp(cur.headYaw, target.headYaw, headK);
            cur.headPitch = Mathf.Lerp(cur.headPitch, target.headPitch, headK);
            cur.headTilt = Mathf.Lerp(cur.headTilt, target.headTilt, headK);

            float eyeK = 1f - Mathf.Exp(-eyeTrackSpeed * dt);
            cur.eyeYaw = Mathf.Lerp(cur.eyeYaw, target.eyeYaw, eyeK);
            cur.eyePitch = Mathf.Lerp(cur.eyePitch, target.eyePitch, eyeK);

            // 防冲突规则：下颌骨角度严格由当前实际张口形态键派生，保证下唇/下牙/舌头 100% 永不错位
            cur.jawDeg = Mathf.Max(
                cur.jawOpen * 21.0f,
                Mathf.Max(cur.mouthA * 13.5f, Mathf.Max(cur.mouthO * 10.5f, cur.mouthE * 4.5f)));

            bool attackActive = attackRig != null && attackRig.root != null && attackRig.root.gameObject.activeInHierarchy;
            ApplyToRig(locomotionRig, cur, !attackActive);
            ApplyToRig(attackRig, cur, attackActive);
        }

        FacialState EvaluateFourLayers(float dt)
        {
            var s = new FacialState();
            float now = Time.time;

            // 读取当前运动与战斗上下文
            float speed = motionSource ? motionSource.GetFloat("Speed") : 0f;
            bool grounded = motor == null || motor.IsGrounded;
            if (grounded && !wasGrounded) landPulseUntil = now + 0.16f;
            wasGrounded = grounded;

            bool attacking = combat != null && combat.IsAttacking;
            int act = attacking ? combat.CurrentAction : 0;
            float phase = attacking ? combat.ActionPhase01 : 0f;

            // ----------------------------------------------------------
            // Layer 2: 动作状态情绪底色（Idle / Run / Land / Skills）
            // ----------------------------------------------------------
            bool suppressBlink = false;

            if (!attacking)
            {
                if (now < landPulseUntil)
                {
                    s.browFurrow = 0.45f;
                    s.pout = 0.30f;
                    s.squintR = s.squintL = 0.30f;
                }
                else if (speed > 0.30f)
                {
                    float runW = Mathf.InverseLerp(0.30f, 1.0f, speed);
                    s.browFurrow = 0.30f * runW;
                    s.squintR = s.squintL = 0.22f * runW;
                    s.smirkR = 0.32f * runW;
                    s.relax = 0.35f * (1f - runW);
                }
                else
                {
                    // 待机放松 + 齐天大圣自信微扬
                    s.relax = 0.65f;
                    s.smirkR = now < smirkAfterCombatUntil ? 0.85f : 0.20f;
                    if (now < smirkAfterCombatUntil) s.browRaise = 0.25f;
                }
            }
            else
            {
                // ----------------------------------------------------------
                // Layer 3: 战斗动作与技能精确分拍脉冲
                // ----------------------------------------------------------
                if (act == TravelCombat.FinisherAction) // 火魔重砸四拍联动！
                {
                    if (phase < 0.24f) // 1/4 起势蓄力
                    {
                        suppressBlink = true;
                        s.browFurrow = 0.88f;
                        s.fierce = 0.85f;
                        s.squintR = s.squintL = 0.42f;
                    }
                    else if (phase < 0.52f) // 2/4 腾空下劈怒吼
                    {
                        suppressBlink = true;
                        float r = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.34f, phase));
                        s.browFurrow = 1.0f;
                        s.jawOpen = r;
                        s.fierce = 0.45f;
                        s.squintR = s.squintL = 0.38f;
                    }
                    else if (phase < 0.72f) // 3/4 砸地顿帧咬牙震慑
                    {
                        suppressBlink = true;
                        s.browFurrow = 1.0f;
                        s.jawOpen = 0.16f;
                        s.fierce = 1.0f;
                        s.squintR = s.squintL = 0.78f;
                    }
                    else // 4/4 起身收势 → 桀骜坏笑
                    {
                        float rec = Mathf.InverseLerp(0.72f, 0.92f, phase);
                        s.smirkR = 0.90f * rec;
                        s.browRaise = 0.28f * rec;
                        s.squintR = 0.30f * rec;
                        s.relax = 0.45f * rec;
                        smirkAfterCombatUntil = now + 0.9f;
                    }
                }
                else if (act == 5) // Q 火眼金睛：强制锁闭眨眼 + 双目圆睁 + 压眉！
                {
                    suppressBlink = true;
                    s.lookUp = 0.58f;
                    s.browFurrow = 0.95f;
                    s.fierce = 0.72f;
                }
                else if (act == 9) // G 筋斗云：御风畅快阳光露齿笑！
                {
                    s.mouthE = 0.95f;
                    s.browRaise = 0.28f;
                    s.squintR = s.squintL = 0.48f;
                }
                else if (act == 8) // T 火魔斩：腾空九连斩 → 落地重劈怒吼
                {
                    suppressBlink = phase < 0.82f;
                    s.browFurrow = 0.95f;
                    if (phase < 0.45f)
                    {
                        s.fierce = 0.85f;
                        s.squintR = s.squintL = 0.45f;
                    }
                    else if (phase < 0.78f)
                    {
                        s.jawOpen = 0.92f;
                        s.fierce = 0.45f;
                        s.squintR = s.squintL = 0.40f;
                    }
                    else
                    {
                        s.jawOpen = 0.18f;
                        s.fierce = 1.0f;
                        s.squintR = s.squintL = 0.75f;
                    }
                }
                else if (act == 4) // E 烈焰闪：疾风轻狂
                {
                    suppressBlink = true;
                    s.browFurrow = 0.60f;
                    s.squintR = s.squintL = 0.55f;
                    s.smirkR = 0.48f;
                }
                else if (act == 6 || act == 7) // R 烈焰风暴 / F 七十二斩
                {
                    suppressBlink = true;
                    s.browFurrow = 0.90f;
                    s.fierce = 0.78f;
                    s.jawOpen = 0.52f * Mathf.Sin(Mathf.PI * phase);
                    s.squintR = s.squintL = 0.48f;
                }
                else // 普攻 1/2/3/戳刺
                {
                    suppressBlink = phase < 0.70f;
                    s.browFurrow = 0.78f;
                    s.fierce = 0.80f;
                    s.squintR = s.squintL = 0.42f;
                    if (act == 3 || act == TravelCombat.ThrustAction)
                        s.jawOpen = 0.35f * Mathf.Sin(Mathf.PI * phase);
                }
            }

            // 战斗紧张结束瞬间补一次自然眨眼释放张力
            if (wasCombatTense && !suppressBlink)
            {
                blinkStartAt = now;
                nextBlinkAt = now + Random.Range(blinkIntervalMin, blinkIntervalMax);
            }
            wasCombatTense = suppressBlink;

            // 最高优先级瞬态：受击痛呼 → 快速咬牙回神（0.45s 总时长）
            float hurtAge = now - hurtStartedAt;
            if (hurtAge >= 0f && hurtAge < 0.45f)
            {
                if (hurtAge < 0.22f)
                {
                    float w = Mathf.Sin(Mathf.PI * (hurtAge / 0.22f));
                    s.blinkR = s.blinkL = Mathf.Max(s.blinkR, 0.92f * w);
                    s.squintR = s.squintL = Mathf.Max(s.squintR, 0.85f * w);
                    s.browFurrow = Mathf.Max(s.browFurrow, 0.95f * w);
                    s.mouthA = Mathf.Max(s.mouthA, 0.68f * w);
                    suppressBlink = true;
                }
                else
                {
                    float w = 1f - Mathf.InverseLerp(0.22f, 0.45f, hurtAge);
                    s.browFurrow = Mathf.Max(s.browFurrow, 0.88f * w);
                    s.fierce = Mathf.Max(s.fierce, 0.90f * w);
                    s.squintR = s.squintL = Mathf.Max(s.squintR, 0.55f * w);
                }
            }

            // ----------------------------------------------------------
            // Layer 0: 自然生理自律眨眼（受 suppressBlink 控制）
            // ----------------------------------------------------------
            if (!suppressBlink && now >= nextBlinkAt)
            {
                blinkStartAt = now;
                if (pendingDoubleBlink)
                {
                    pendingDoubleBlink = false;
                    nextBlinkAt = now + Random.Range(blinkIntervalMin, blinkIntervalMax);
                }
                else if (Random.value < doubleBlinkChance)
                {
                    pendingDoubleBlink = true;
                    nextBlinkAt = now + blinkDuration + 0.14f;
                }
                else
                {
                    nextBlinkAt = now + Random.Range(blinkIntervalMin, blinkIntervalMax);
                }
            }

            float bAge = now - blinkStartAt;
            if (bAge >= 0f && bAge < blinkDuration && !suppressBlink)
            {
                float u = bAge / blinkDuration;
                float bVal = u < 0.38f
                    ? Mathf.SmoothStep(0f, 1f, u / 0.38f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.62f);
                s.blinkR = Mathf.Max(s.blinkR, bVal);
                s.blinkL = Mathf.Max(s.blinkL, bVal);
            }

            // ----------------------------------------------------------
            // Layer 1: 视线与镜头互动转头（锁定敌人 > 玩家镜头互动注视 > 奔跑前瞻/待机扫视）
            // ----------------------------------------------------------
            EvaluateEyeGaze(now, dt, attacking, hurtAge >= 0f && hurtAge < 0.45f, speed, ref s);

            // 防冲突规则：眨眼时抑制眼睑上下随动偏移
            float bOpen = 1f - Mathf.Max(s.blinkR, s.blinkL);
            s.lookUp *= bOpen;
            s.lookDown *= bOpen;
            s.relax *= bOpen;

            return s;
        }

        void EvaluateEyeGaze(float now, float dt, bool attacking, bool hurting, float speed, ref FacialState s)
        {
            bool attackActive = attackRig != null && attackRig.root && attackRig.root.gameObject.activeInHierarchy;
            FacialRig activeRig = attackActive ? attackRig : locomotionRig;
            Transform activeHead = activeRig != null ? activeRig.head : null;
            if (!activeHead) return;

            // 自然微扫视节拍（即使注视镜头也会保留极轻微的活人眼神呼吸微动，绝不呆滞）
            if (now >= nextSaccadeAt)
            {
                nextSaccadeAt = now + Random.Range(1.8f, 3.6f);
                idleSaccadeYaw = Random.Range(-9f, 9f);
                idleSaccadePitch = Random.Range(-4.5f, 4.5f);
            }

            // 关键修复：Player 根节点 transform 本身不旋转，必须直接用当前帧原生动画更新后的真实鼻尖朝向（eyeMid - head）作为角色正前方！
            Vector3 eyeMidRef = (activeRig.eyeL && activeRig.eyeR)
                ? (activeRig.eyeL.position + activeRig.eyeR.position) * 0.5f
                : (activeHead.position + (activeRig.root ? activeRig.root.forward : transform.forward) * 0.05f);
            Vector3 bodyFwd = Vector3.ProjectOnPlane(eyeMidRef - activeHead.position, Vector3.up);
            if (bodyFwd.sqrMagnitude < 1e-6f)
                bodyFwd = activeRig.root ? Vector3.ProjectOnPlane(activeRig.root.forward, Vector3.up) : transform.forward;
            if (bodyFwd.sqrMagnitude < 1e-6f) bodyFwd = Vector3.forward;
            bodyFwd.Normalize();
            Vector3 bodyRight = Vector3.Cross(Vector3.up, bodyFwd).normalized;

            Vector3 desiredWorldDir = Vector3.zero;
            bool hasWorldTarget = false;
            float headWeight = 0f;
            bool lookingAtPlayerCam = false;

            // 优先级 1：战斗锁定目标（头+颈+眼紧盯敌人）
            if (lockOn != null && lockOn.IsLocked && lockOn.CurrentTarget != null)
            {
                desiredWorldDir = (lockOn.CurrentTarget.position + Vector3.up * 1.15f) - activeHead.position;
                hasWorldTarget = desiredWorldDir.sqrMagnitude > 0.04f;
                headWeight = (attacking || hurting) ? 0.25f : 0.85f;
                cameraEngaged = false;
            }
            // 优先级 2：出招/受击瞬态（头部完全让位给原生动作，仅眼球锁定攻击朝向）
            else if (attacking || hurting)
            {
                if (attacking && combat != null && combat.AttackFacing.sqrMagnitude > 0.01f)
                {
                    desiredWorldDir = combat.AttackFacing;
                    hasWorldTarget = true;
                }
                headWeight = 0f;
                cameraEngaged = false;
            }
            // 优先级 3：奔跑/移动状态（专注直视前方跑路，绝不偏头看一边；急转弯时仅眼球微提前看弯道）
            else if (speed >= 0.25f)
            {
                cameraEngaged = false;
                headWeight = 0f;
                if (smoothedVel.sqrMagnitude > 0.25f)
                {
                    desiredWorldDir = smoothedVel;
                    desiredWorldDir.y *= 0.2f;
                    hasWorldTarget = desiredWorldDir.sqrMagnitude > 0.1f;
                }
            }
            // 优先级 4：待机站立时的玩家镜头互动注视（镜头转到猴哥前方/侧前方时，眼先于头自然转向玩家对视！）
            else
            {
                Camera cam = Camera.main;
                bool camInRange = false;
                if (enableCameraLookAt && cam != null)
                {
                    Vector3 toCam = cam.transform.position - activeHead.position;
                    float camDist = toCam.magnitude;
                    if (camDist > 0.25f && camDist < cameraInteractMaxDist)
                    {
                        Vector3 camDirN = toCam / camDist;
                        float camAbsYaw = Mathf.Abs(Mathf.Atan2(Vector3.Dot(camDirN, bodyRight), Vector3.Dot(camDirN, bodyFwd)) * Mathf.Rad2Deg);
                        // 滞回视锥（进入 <= 122°，退出 > 136°），避免镜头停在边缘时摇头抖动
                        float limitYaw = cameraEngaged ? (cameraInteractMaxYaw + 14f) : cameraInteractMaxYaw;
                        if (camAbsYaw <= limitYaw)
                        {
                            camInRange = true;
                            cameraEngaged = true;
                            lookingAtPlayerCam = true;
                            desiredWorldDir = toCam;
                            hasWorldTarget = true;
                            headWeight = Mathf.SmoothStep(1f, 0.42f, Mathf.InverseLerp(92f, cameraInteractMaxYaw + 10f, camAbsYaw));
                        }
                    }
                }
                if (!camInRange) cameraEngaged = false;
            }

            if (hasWorldTarget)
            {
                Vector3 dirN = desiredWorldDir.normalized;
                float rawYaw = Mathf.Atan2(Vector3.Dot(dirN, bodyRight), Vector3.Dot(dirN, bodyFwd)) * Mathf.Rad2Deg;
                float rawPitch = Mathf.Asin(Mathf.Clamp(dirN.y, -0.75f, 0.75f)) * Mathf.Rad2Deg;

                // 解剖级分配：颈部 25% + 头部 58%（带微倾头），眼球吃掉剩余实时残差（天然呈现“眼先于头、头随眼动”）
                float microYaw = lookingAtPlayerCam ? (idleSaccadeYaw * 0.14f) : 0f;
                float microPitch = lookingAtPlayerCam ? (idleSaccadePitch * 0.14f) : 0f;
                float totalYaw = rawYaw * Mathf.Clamp01(headWeight > 0.01f ? Mathf.Max(headWeight, 0.55f) : 1f);
                float totalPitch = rawPitch * Mathf.Clamp01(headWeight > 0.01f ? Mathf.Max(headWeight, 0.55f) : 1f);

                if (headWeight > 0.01f)
                {
                    s.neckYaw = Mathf.Clamp(rawYaw * 0.25f * headWeight, -maxNeckYaw, maxNeckYaw);
                    s.neckPitch = Mathf.Clamp(rawPitch * 0.25f * headWeight, -maxNeckPitch, maxNeckPitch);
                    s.headYaw = Mathf.Clamp(rawYaw * 0.58f * headWeight, -maxHeadYaw, maxHeadYaw);
                    s.headPitch = Mathf.Clamp(rawPitch * 0.52f * headWeight, -maxHeadPitch, maxHeadPitch);
                    // 侧头看玩家时略微俏皮倾头（±4.5°），更具灵动交互感
                    s.headTilt = lookingAtPlayerCam
                        ? Mathf.Clamp(-rawYaw * 0.055f * headWeight, -4.5f, 4.5f)
                        : 0f;
                }

                // 眼球追踪目标角度减去当前颈+头已经转过的真实角度 -> 镜头刚转过来瞬间眼球立刻先盯住玩家，头部随后平滑跟上！
                float residualYaw = (totalYaw - cur.neckYaw - cur.headYaw) + microYaw;
                float residualPitch = (totalPitch - cur.neckPitch - cur.headPitch) + microPitch;
                s.eyeYaw = Mathf.Clamp(residualYaw, -maxEyeYaw, maxEyeYaw);
                s.eyePitch = Mathf.Clamp(residualPitch, -maxEyePitch, maxEyePitch);
            }
            else
            {
                s.eyeYaw = Mathf.Clamp(idleSaccadeYaw, -maxEyeYaw, maxEyeYaw);
                s.eyePitch = Mathf.Clamp(idleSaccadePitch, -maxEyePitch, maxEyePitch);
            }

            // 待机与玩家稳定对视互动反馈（轻微挑眉 + 自信微扬嘴角，给玩家“他注意到我在看他”的活人感）
            if (lookingAtPlayerCam && headWeight > 0.55f && speed < 0.25f)
            {
                cameraContactTimer = Mathf.Min(cameraContactTimer + dt, 4f);
                float reactW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.85f, cameraContactTimer));
                s.smirkR = Mathf.Max(s.smirkR, 0.20f + 0.22f * reactW);
                s.browRaise = Mathf.Max(s.browRaise, 0.16f * reactW);
                s.smile = Mathf.Max(s.smile, 0.12f * reactW);
            }
            else
            {
                cameraContactTimer = Mathf.Max(0f, cameraContactTimer - dt * 2.5f);
            }

            // 眼睑自动随眼球俯仰（看上方微抬上睑，看下方轻压上睑）
            if (s.eyePitch > 2f)
                s.lookUp = Mathf.Max(s.lookUp, Mathf.InverseLerp(2f, maxEyePitch, s.eyePitch) * 0.55f);
            else if (s.eyePitch < -2f)
                s.lookDown = Mathf.Max(s.lookDown, Mathf.InverseLerp(-2f, -maxEyePitch, s.eyePitch) * 0.65f);
        }

        float SmoothVal(float current, float target, float dt)
        {
            float spd = target > current ? blendRiseSpeed : blendFallSpeed;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-spd * dt));
        }

        static FacialRig BuildRig(GameObject root)
        {
            if (!root) return null;
            var rig = new FacialRig { root = root.transform };
            var allT = root.GetComponentsInChildren<Transform>(true);
            rig.neck = allT.FirstOrDefault(t => t.name == "Neck");
            rig.head = allT.FirstOrDefault(t => t.name == "Head");
            rig.eyeR = allT.FirstOrDefault(t => t.name == "Eye.R");
            rig.eyeL = allT.FirstOrDefault(t => t.name == "Eye.L");
            rig.jaw = allT.FirstOrDefault(t => t.name == "Jaw");

            if (rig.head)
            {
                Quaternion hInv = Quaternion.Inverse(rig.head.rotation);
                if (rig.eyeR) rig.eyeRLocalRest = hInv * rig.eyeR.rotation;
                if (rig.eyeL) rig.eyeLLocalRest = hInv * rig.eyeL.rotation;
                if (rig.jaw) rig.jawLocalRest = hInv * rig.jaw.rotation;
            }

            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            rig.faceSmr = smrs.FirstOrDefault(r => r.sharedMesh && r.sharedMesh.blendShapeCount >= 10);
            rig.browSmr = smrs.FirstOrDefault(r => r != rig.faceSmr && r.sharedMesh && r.sharedMesh.GetBlendShapeIndex("BrowFurrow") >= 0);

            if (rig.faceSmr && rig.faceSmr.sharedMesh)
            {
                var m = rig.faceSmr.sharedMesh;
                rig.iBlinkR = m.GetBlendShapeIndex("EyeBlink_R");
                rig.iBlinkL = m.GetBlendShapeIndex("EyeBlink_L");
                rig.iRelax = m.GetBlendShapeIndex("EyeRelax");
                rig.iSquintR = m.GetBlendShapeIndex("EyeSquint_R");
                rig.iSquintL = m.GetBlendShapeIndex("EyeSquint_L");
                rig.iLookUp = m.GetBlendShapeIndex("EyeLookUp_Lids");
                rig.iLookDown = m.GetBlendShapeIndex("EyeLookDown_Lids");
                rig.iBrowFurrow = m.GetBlendShapeIndex("BrowFurrow");
                rig.iBrowRaise = m.GetBlendShapeIndex("BrowRaise");
                rig.iSmile = m.GetBlendShapeIndex("MouthSmile");
                rig.iSmirkR = m.GetBlendShapeIndex("MouthSmirk_R");
                rig.iSmirkL = m.GetBlendShapeIndex("MouthSmirk_L");
                rig.iFierce = m.GetBlendShapeIndex("MouthFierce");
                rig.iPout = m.GetBlendShapeIndex("MouthPout");
                rig.iJawOpen = m.GetBlendShapeIndex("JawOpen");
                rig.iMouthA = m.GetBlendShapeIndex("Mouth_A");
                rig.iMouthO = m.GetBlendShapeIndex("Mouth_O");
                rig.iMouthE = m.GetBlendShapeIndex("Mouth_E");
            }
            if (rig.browSmr && rig.browSmr.sharedMesh)
            {
                rig.iBrowMeshFurrow = rig.browSmr.sharedMesh.GetBlendShapeIndex("BrowFurrow");
                rig.iBrowMeshRaise = rig.browSmr.sharedMesh.GetBlendShapeIndex("BrowRaise");
            }
            return rig;
        }

        static void SetBS(SkinnedMeshRenderer smr, int idx, float val01)
        {
            if (smr && idx >= 0) smr.SetBlendShapeWeight(idx, Mathf.Clamp01(val01) * 100f);
        }

        static void ApplyToRig(FacialRig rig, in FacialState s, bool allowHeadLook = true)
        {
            if (rig == null || !rig.Valid) return;

            SetBS(rig.faceSmr, rig.iBlinkR, s.blinkR);
            SetBS(rig.faceSmr, rig.iBlinkL, s.blinkL);
            SetBS(rig.faceSmr, rig.iRelax, s.relax);
            SetBS(rig.faceSmr, rig.iSquintR, s.squintR);
            SetBS(rig.faceSmr, rig.iSquintL, s.squintL);
            SetBS(rig.faceSmr, rig.iLookUp, s.lookUp);
            SetBS(rig.faceSmr, rig.iLookDown, s.lookDown);
            SetBS(rig.faceSmr, rig.iBrowFurrow, s.browFurrow);
            SetBS(rig.faceSmr, rig.iBrowRaise, s.browRaise);
            SetBS(rig.faceSmr, rig.iSmile, s.smile);
            SetBS(rig.faceSmr, rig.iSmirkR, s.smirkR);
            SetBS(rig.faceSmr, rig.iSmirkL, s.smirkL);
            SetBS(rig.faceSmr, rig.iFierce, s.fierce);
            SetBS(rig.faceSmr, rig.iPout, s.pout);
            SetBS(rig.faceSmr, rig.iJawOpen, s.jawOpen);
            SetBS(rig.faceSmr, rig.iMouthA, s.mouthA);
            SetBS(rig.faceSmr, rig.iMouthO, s.mouthO);
            SetBS(rig.faceSmr, rig.iMouthE, s.mouthE);

            // 同步驱动 3D 物理真眉网格的压皱与挑眉！
            SetBS(rig.browSmr, rig.iBrowMeshFurrow, s.browFurrow);
            SetBS(rig.browSmr, rig.iBrowMeshRaise, s.browRaise);

            // 1) 互动颈部与头部追踪（叠加在当前帧原生动画姿态之上，仅对正在活跃更新的骨架施加，绝不跨帧累积）
            Transform h = rig.head;
            bool rigActive = allowHeadLook && rig.root != null && rig.root.gameObject.activeInHierarchy;
            if (rigActive && (Mathf.Abs(s.neckYaw) > 0.01f || Mathf.Abs(s.neckPitch) > 0.01f
                || Mathf.Abs(s.headYaw) > 0.01f || Mathf.Abs(s.headPitch) > 0.01f || Mathf.Abs(s.headTilt) > 0.01f))
            {
                Vector3 eyeMid = (rig.eyeL && rig.eyeR)
                    ? (rig.eyeL.position + rig.eyeR.position) * 0.5f
                    : (h.position + h.forward * 0.05f);
                Vector3 headFwd = Vector3.ProjectOnPlane(eyeMid - h.position, Vector3.up);
                if (headFwd.sqrMagnitude < 1e-6f) headFwd = rig.root.forward;
                headFwd.Normalize();
                Vector3 headRight = Vector3.Cross(Vector3.up, headFwd).normalized;

                if (rig.neck && (Mathf.Abs(s.neckYaw) > 0.01f || Mathf.Abs(s.neckPitch) > 0.01f))
                {
                    rig.neck.rotation = Quaternion.AngleAxis(s.neckYaw, Vector3.up)
                        * Quaternion.AngleAxis(-s.neckPitch, headRight)
                        * rig.neck.rotation;
                }

                if (Mathf.Abs(s.headYaw) > 0.01f || Mathf.Abs(s.headPitch) > 0.01f || Mathf.Abs(s.headTilt) > 0.01f)
                {
                    Vector3 eyeMidNow = (rig.eyeL && rig.eyeR)
                        ? (rig.eyeL.position + rig.eyeR.position) * 0.5f
                        : (h.position + headFwd * 0.05f);
                    Vector3 hFwdNow = Vector3.ProjectOnPlane(eyeMidNow - h.position, Vector3.up);
                    if (hFwdNow.sqrMagnitude < 1e-6f) hFwdNow = headFwd;
                    hFwdNow.Normalize();
                    Vector3 hRightNow = Vector3.Cross(Vector3.up, hFwdNow).normalized;

                    h.rotation = Quaternion.AngleAxis(s.headYaw, Vector3.up)
                        * Quaternion.AngleAxis(-s.headPitch, hRightNow)
                        * Quaternion.AngleAxis(s.headTilt, hFwdNow)
                        * h.rotation;
                }
            }

            // 2) 独立眼球骨与下颌骨：用更新后的头部世界朝向基（免疫 Blender/Unity 局部骨轴差异）
            Vector3 hUp = h.up;
            // 用眼距向量推导精确的头部右轴（左眼 - 右眼 或 head.right）
            Vector3 hRight = (rig.eyeL && rig.eyeR && (rig.eyeR.position - rig.eyeL.position).sqrMagnitude > 1e-6f)
                ? (rig.eyeR.position - rig.eyeL.position).normalized
                : h.right;
            // 确保 hRight 与 hUp 正交且指向猴哥自身右侧（屏幕左侧）
            hRight = Vector3.ProjectOnPlane(hRight, hUp).normalized;

            if (rig.eyeR)
            {
                Quaternion eyeDelta = Quaternion.AngleAxis(s.eyeYaw, hUp) * Quaternion.AngleAxis(-s.eyePitch, hRight);
                rig.eyeR.rotation = eyeDelta * (h.rotation * rig.eyeRLocalRest);
            }
            if (rig.eyeL)
            {
                Quaternion eyeDelta = Quaternion.AngleAxis(s.eyeYaw, hUp) * Quaternion.AngleAxis(-s.eyePitch, hRight);
                rig.eyeL.rotation = eyeDelta * (h.rotation * rig.eyeLLocalRest);
            }
            if (rig.jaw)
            {
                // 绕头部右轴向下张开下颌（同步下排牙齿与舌头）
                Quaternion jawDelta = Quaternion.AngleAxis(-s.jawDeg, hRight);
                rig.jaw.rotation = jawDelta * (h.rotation * rig.jawLocalRest);
            }
        }

        static FacialState BuildPresetState(string preset)
        {
            var s = new FacialState();
            switch (preset)
            {
                case "Neutral":
                    s.relax = 0.65f;
                    break;
                case "LookRightSmirk":
                    s.relax = 0.40f; s.smirkR = 0.92f; s.browRaise = 0.30f; s.squintR = 0.30f; s.eyeYaw = 12f;
                    break;
                case "BattleRoar":
                    s.browFurrow = 1.0f; s.jawOpen = 1.0f; s.fierce = 0.45f; s.squintR = s.squintL = 0.40f; s.jawDeg = 21.0f;
                    break;
                case "SunnyGrin":
                    s.mouthE = 1.0f; s.browRaise = 0.28f; s.squintR = s.squintL = 0.50f; s.jawDeg = 4.5f;
                    break;
                case "BlinkSmile":
                    s.blinkR = s.blinkL = 1.0f; s.smile = 0.85f;
                    break;
                case "EyeCharge":
                    s.lookUp = 0.58f; s.browFurrow = 0.95f; s.fierce = 0.72f;
                    break;
            }
            return s;
        }
    }
}
