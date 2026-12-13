using System;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级角色实时生命感与地形耦合系统（NineHeavenV4LivingIK）：
    /// 1. 双足台阶/斜坡解析 2-Bone Foot IK（双脚精准踩实高低石阶，绝不悬空穿模）；
    /// 2. 实时头部 + 胸腔注视追踪（Look-At IK，怪物与 NPC 会先转头盯住玩家，含呼吸微起伏）；
    /// 3. 方向性受击局部抖动（Additive Hit Flinch）+ 白金受击闪光 + 天兵盾反左臂震退；
    /// 4. 原地转身重心踩步（Anti-Slide Turn-in-Place）与高速追击/飞翔过弯压弯倾斜（Turn Banking）。
    /// [DefaultExecutionOrder(250)] 确保严格在 Animator 与 NineHeavenV4AnimDriver 之后求值！
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class NineHeavenV4LivingIK : MonoBehaviour
    {
        Transform visualRoot;
        string charId;
        bool isNpc;
        bool isBiped;
        bool isFlying;
        float charHeight = 1.9f;

        MythEnemyBase enemyAi;
        NineHeavenV4AnimDriver driver;
        NineHeavenV4NpcProps npcProps;
        NineHeavenV4BonePoseKeeper poseKeeper;
        Transform cachedPlayer;

        // 骨骼缓存
        Transform hips, spine2, neck, head;
        Transform leftUpLeg, leftLeg, leftFoot;
        Transform rightUpLeg, rightLeg, rightFoot;
        Transform leftArm, leftForeArm, leftHand;
        Transform twoHandGripTarget;
        float smoothedGripWeight;
        bool supportsTwoHandGrip;
        SkinnedMeshRenderer[] bodyRenderers;
        MaterialPropertyBlock flashMpb;
        static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        // 平滑状态
        float lookWeight;
        float smoothedYawDeg;
        float smoothedPitchDeg;
        float breathSeed;

        // 地形 Foot IK & 防滑步锁脚（Foot Locking）状态
        float smoothedPelvisDrop;
        float smoothedFootLOffset;
        float smoothedFootROffset;
        bool footIkActiveThisFrame;
        bool footLLocked, footRLocked;
        Vector3 lockedFootLWS, lockedFootRWS;
        float footLWeight, footRWeight;
        int footLockPinCount;

        // 原地转身防滑步 & 过弯压弯
        float prevWorldYaw;
        float turnStepPhase;
        float smoothedBankDeg;
        Vector3 prevWorldPos;

        // 方向性受击局部弹簧抖动 & 白金受击闪光 & 举盾震退
        float flinchTimer;
        Vector3 flinchAxisLocal;
        float flinchAmpDeg;
        float shieldRecoilTimer;
        float hitFlashUntil;
        Color hitFlashColor = new Color(0.95f, 0.88f, 0.72f);
        Color baseEmissionColor = Color.black;

        public bool FootIkEngaged => footIkActiveThisFrame;
        public float CurrentLookWeight => lookWeight;
        public bool IsFlinching => flinchTimer > 0.001f || shieldRecoilTimer > 0.001f;
        public bool LeftHandGripReady => supportsTwoHandGrip && twoHandGripTarget != null;
        public int FootLockPinCount => footLockPinCount;

        public void Configure(Transform visRoot, string cid, float heightMeters, bool npc, bool flying, MythEnemyBase ai, NineHeavenV4AnimDriver drv, Color baseEmission = default, Transform mountedRightWeapon = null)
        {
            visualRoot = visRoot;
            charId = cid;
            charHeight = Mathf.Max(heightMeters, 0.8f);
            isNpc = npc;
            isFlying = flying;
            enemyAi = ai;
            driver = drv;
            baseEmissionColor = baseEmission;
            breathSeed = UnityEngine.Random.Range(0f, 6.28f);
            prevWorldYaw = transform.eulerAngles.y;
            prevWorldPos = transform.position;

            hips = FindBone(visRoot, "Hips") ?? FindBone(visRoot, "Pelvis");
            spine2 = FindBone(visRoot, "Spine2") ?? FindBone(visRoot, "Chest") ?? FindBone(visRoot, "Spine");
            neck = FindBone(visRoot, "Neck") ?? FindBone(visRoot, "Neck1");
            head = FindBone(visRoot, "Head");

            leftUpLeg = FindBone(visRoot, "LeftUpLeg");
            leftLeg = FindBone(visRoot, "LeftLeg");
            leftFoot = FindBone(visRoot, "LeftFoot");
            rightUpLeg = FindBone(visRoot, "RightUpLeg");
            rightLeg = FindBone(visRoot, "RightLeg");
            rightFoot = FindBone(visRoot, "RightFoot");
            leftArm = FindBone(visRoot, "LeftArm");
            leftForeArm = FindBone(visRoot, "LeftForeArm");
            leftHand = FindBone(visRoot, "LeftHand");

            isBiped = leftUpLeg != null && leftLeg != null && leftFoot != null
                   && rightUpLeg != null && rightLeg != null && rightFoot != null;

            // 双手重兵器（宣花斧 / 古石长刀）左手 2-Bone Arm IK 副握点绑定（严禁误绑到持圆盾的 03_CelestialGuard 左臂！）
            supportsTwoHandGrip = (cid == "01_Julingshen" || cid == "02_StoneConstruct")
                               && leftArm != null && leftForeArm != null && leftHand != null
                               && mountedRightWeapon != null;
            if (supportsTwoHandGrip)
                SetupTwoHandGripTarget(mountedRightWeapon);

            bodyRenderers = visRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            flashMpb = new MaterialPropertyBlock();
            if (isNpc) npcProps = GetComponent<NineHeavenV4NpcProps>();
            if (Application.isPlaying)
                poseKeeper = NineHeavenV4BonePoseKeeper.GetOrAdd(visRoot);
        }

        bool GuardBone(Transform bone)
        {
            if (bone == null) return false;
            if (!Application.isPlaying) return true;
            if (poseKeeper == null && visualRoot != null)
                poseKeeper = NineHeavenV4BonePoseKeeper.GetOrAdd(visualRoot);
            return poseKeeper != null && poseKeeper.RecordBeforeModify(bone);
        }

        void SetupTwoHandGripTarget(Transform mountedRightWeapon)
        {
            var mf = mountedRightWeapon.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { supportsTwoHandGrip = false; return; }
            Transform pivot = mountedRightWeapon.Find("GripPivot") ?? mountedRightWeapon;
            var existing = pivot.Find("LeftHand_GripTarget");
            if (existing != null) { twoHandGripTarget = existing; return; }

            var verts = mf.sharedMesh.vertices;
            Matrix4x4 m2p = pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            float minY = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = m2p.MultiplyPoint3x4(verts[i]).y;
                if (y < minY) minY = y;
            }
            // GripPivot 原点为右手主握点，巨灵神宣花巨斧副手握在下方皮革缠柄区（54% 处）；石傀长刀在 38% 处！
            float frac = charId == "01_Julingshen" ? 0.54f : 0.38f;
            var go = new GameObject("LeftHand_GripTarget");
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = new Vector3(0f, minY * frac, 0f);
            twoHandGripTarget = go.transform;
        }

        /// <summary>触发方向性局部受击歪身 + 0.10s 白金受击微闪（不打断霸体招式，打击肉感立竿见影！）。</summary>
        public void TriggerHitFlinch(DamageInfo info, bool wasShieldBlocked = false)
        {
            if (wasShieldBlocked)
            {
                shieldRecoilTimer = 0.24f;
                hitFlashUntil = Time.time + 0.08f;
                hitFlashColor = new Color(1.1f, 0.88f, 0.35f);
                return;
            }

            Vector3 fromHit = (info.source != null ? (transform.position - info.source.transform.position)
                                                   : (transform.position - info.hitPoint));
            fromHit.y = 0f;
            if (fromHit.sqrMagnitude < 0.001f) fromHit = -transform.forward;
            fromHit.Normalize();

            float dotR = Vector3.Dot(transform.right, fromHit);
            float dotF = Vector3.Dot(transform.forward, fromHit);

            // 从左侧挨打 -> 躯干与头向右后甩；正面挨打 -> 向后仰
            flinchAxisLocal = new Vector3(-dotF * 0.9f, -dotR * 0.65f, -dotR * 0.75f).normalized;
            flinchAmpDeg = info.heavy ? 24f : 14f;
            flinchTimer = info.heavy ? 0.28f : 0.20f;

            hitFlashUntil = Time.time + (info.heavy ? 0.11f : 0.08f);
            hitFlashColor = info.heavy ? new Color(1.15f, 0.92f, 0.52f) : new Color(0.85f, 0.80f, 0.72f);
        }

        /// <summary>供编辑器预览截图强制运行一帧台阶 Foot IK + 头部注视 + 双手武器左手握柄 IK，方便视觉验收。</summary>
        public void EvaluatePreviewIK(Vector3 lookTargetWS, bool runFootIk, bool runLeftHandIk = false)
        {
            if (runFootIk && isBiped)
            {
                smoothedPelvisDrop = 0f;
                smoothedFootLOffset = 0f;
                smoothedFootROffset = 0f;
                ApplyBipedStairFootIK(1f, immediate: true);
            }
            if (runLeftHandIk && supportsTwoHandGrip)
            {
                smoothedGripWeight = 0.96f;
                ApplyTwoHandLeftGripIK("Idle", 1.0f, immediate: true);
            }
            if (lookTargetWS.sqrMagnitude > 1e-4f)
                ApplyHeadLookAt(lookTargetWS, 1f, immediate: true);
        }

        void LateUpdate()
        {
            if (visualRoot == null) return;
            if (enemyAi != null && enemyAi.IsDead)
            {
                ClearHitFlash();
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.04f);
            float scaledDt = Time.deltaTime;

            // 1. 计算移动与角速度（驱动原地转身防滑步 & 高速过弯压弯）
            Vector3 curPos = transform.position;
            Vector3 planarDelta = curPos - prevWorldPos; planarDelta.y = 0f;
            float planarSpeed = scaledDt > 0.0005f ? planarDelta.magnitude / scaledDt : 0f;
            prevWorldPos = curPos;

            float curYaw = transform.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(prevWorldYaw, curYaw);
            float turnRate = scaledDt > 0.0005f ? yawDelta / scaledDt : 0f;
            prevWorldYaw = curYaw;

            string clip = driver != null ? driver.CurrentClipName : "";
            bool inHeavyAttack = clip == "HeavyAxeChop" || clip == "AxeSweep" || clip == "HeavySmash"
                || clip == "HalberdSlash" || clip == "HalberdThrust" || clip == "TwoHitSlash"
                || clip == "FireWingWhirlwind" || clip == "ThunderStomp" || clip == "DiveStingAttack"
                || clip == "WakeUp" || clip == "Death" || clip == "StatueSleep_Idle";

            // 2. 双足台阶/斜坡 2-Bone Foot IK + 支撑脚防滑步锁死（Foot Locking）
            footIkActiveThisFrame = false;
            if (isBiped && !isFlying && !inHeavyAttack)
            {
                float ikW = planarSpeed < 4.5f ? 1f : Mathf.InverseLerp(7.5f, 4.5f, planarSpeed);
                if (ikW > 0.05f)
                    ApplyBipedStairFootIK(ikW, immediate: false, dt: dt);
                ApplyAntiSlideFootLocking(clip, planarSpeed, dt);
            }
            else
            {
                footLLocked = false; footRLocked = false;
                footLWeight = 0f; footRWeight = 0f;
            }

            // 3. 原地转身防滑步重心起伏 + 高速追击/冲锋压弯
            ApplyTurnInPlaceAndBanking(planarSpeed, turnRate, inHeavyAttack, dt);

            // 4. 实时头部/胸腔注视追踪 + 玩家绕背时 NPC 端庄转身（绝不出现 180° 恐怖拧脖！）+ 呼吸微生命感
            var player = ResolvePlayer();
            if (player != null)
            {
                bool busyCrafting = isNpc && npcProps != null && npcProps.CurrentWorkWeight > 0.55f;
                float maxDist = isNpc ? (busyCrafting ? 6.5f : 14f) : 22f;
                float d = Vector3.Distance(transform.position, player.position);
                bool wantLook = !inHeavyAttack && d <= maxDist && (isNpc || clip != "StatueSleep_Idle");
                if (isNpc && !busyCrafting && wantLook && d <= 6.8f && planarSpeed < 0.25f)
                {
                    Vector3 flatToPlayer = player.position - transform.position;
                    flatToPlayer.y = 0f;
                    if (flatToPlayer.sqrMagnitude > 0.04f)
                    {
                        float absAngle = Vector3.Angle(transform.forward, flatToPlayer.normalized);
                        if (absAngle > 55f)
                        {
                            Quaternion targetBodyRot = Quaternion.LookRotation(flatToPlayer.normalized, Vector3.up);
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetBodyRot, 95f * dt);
                        }
                    }
                }
                float targetW = wantLook ? 1f : 0f;
                lookWeight = Mathf.MoveTowards(lookWeight, targetW, dt * 4.5f);
                if (lookWeight > 0.01f)
                    ApplyHeadLookAt(player.position + Vector3.up * 1.55f, lookWeight, immediate: false, dt: dt);
            }
            ApplyIdleMicroLife(clip, dt);

            // 5. 双手重兵器左手 2-Bone Arm IK 锁柄（巨灵神宣花斧 / 石傀长刀大幅挥砍不脱手！）
            if (supportsTwoHandGrip)
                ApplyTwoHandLeftGripIK(clip, dt);

            // 6. 方向性受击局部弹簧抖动 + 盾反左臂震退 + 白金闪光
            ApplyHitFlinchAndFlash(dt);
        }

        void ApplyTwoHandLeftGripIK(string clip, float dt, bool immediate = false)
        {
            if (twoHandGripTarget == null || leftArm == null || leftForeArm == null || leftHand == null) return;
            bool disallowed = clip == "Death" || clip == "Hit" || clip == "HitLeft" || clip == "HitRight"
                           || clip == "AxeBreakStagger" || clip == "ParriedStagger" || clip == "ExecutedVictim"
                           || clip == "StatueSleep_Idle" || clip == "WakeUp" || clip == "Phase2Charge";

            Vector3 shoulder = leftArm.position;
            Vector3 elbow = leftForeArm.position;
            Vector3 hand = leftHand.position;
            // 动态滑柄追踪：沿副握点上下 ±16% 皮革缠柄区寻找最贴合左臂自然长度的握点，杜绝僵硬拉肩或空握悬空！
            Transform pivot = twoHandGripTarget.parent;
            Vector3 target = twoHandGripTarget.position;
            if (pivot != null)
            {
                Vector3 gripMin = pivot.TransformPoint(twoHandGripTarget.localPosition * 0.76f);
                Vector3 gripMax = pivot.TransformPoint(twoHandGripTarget.localPosition * 1.24f);
                Vector3 seg = gripMax - gripMin;
                float segLenSq = seg.sqrMagnitude;
                if (segLenSq > 1e-5f)
                {
                    float projT = Mathf.Clamp01(Vector3.Dot(hand - gripMin, seg) / segLenSq);
                    target = Vector3.Lerp(target, gripMin + seg * projT, 0.45f);
                }
            }

            float len1 = Vector3.Distance(shoulder, elbow);
            float len2 = Vector3.Distance(elbow, hand);
            float maxArmReach = (len1 + len2) * 0.985f;
            float distShoulderToTarget = Vector3.Distance(shoulder, target);
            float distHandToTarget = Vector3.Distance(hand, target);

            // 仅当副握点处于左臂物理可达范围且动画左手已在合理持械区间时平滑锁死，绝不硬拉扭断肩膀！
            bool canGrip = !disallowed && distShoulderToTarget <= maxArmReach * 1.03f && distHandToTarget <= charHeight * 0.48f;
            float desiredW = canGrip ? 0.96f : 0f;
            smoothedGripWeight = immediate ? desiredW : Mathf.MoveTowards(smoothedGripWeight, desiredW, dt * 9.5f);
            if (smoothedGripWeight < 0.02f) return;

            Vector3 blendedTarget = Vector3.Lerp(hand, target, smoothedGripWeight);
            Vector3 elbowPole = (-transform.right * 0.65f - transform.forward * 0.55f - Vector3.up * 0.35f).normalized;
            SolveTwoBoneLegIK(leftArm, leftForeArm, leftHand, blendedTarget, elbowPole);
        }

        void ApplyBipedStairFootIK(float weight, bool immediate, float dt = 0.016f)
        {
            if (hips == null || leftFoot == null || rightFoot == null) return;

            float baseY = transform.position.y;
            float maxReach = Mathf.Clamp(charHeight * 0.16f, 0.22f, 0.45f);
            bool hitL = ProbeFootGround(leftFoot.position, baseY, maxReach, out float groundL);
            bool hitR = ProbeFootGround(rightFoot.position, baseY, maxReach, out float groundR);
            if (!hitL && !hitR) return;

            float offL = hitL ? Mathf.Clamp(groundL - baseY, -maxReach, maxReach) : 0f;
            float offR = hitR ? Mathf.Clamp(groundR - baseY, -maxReach, maxReach) : 0f;
            // 仅在存在真实台阶高差（> 2cm）时介入，平地零扰动
            if (Mathf.Abs(offL) < 0.02f && Mathf.Abs(offR) < 0.02f)
            {
                if (!immediate)
                {
                    smoothedPelvisDrop = Mathf.Lerp(smoothedPelvisDrop, 0f, dt * 10f);
                    smoothedFootLOffset = Mathf.Lerp(smoothedFootLOffset, 0f, dt * 12f);
                    smoothedFootROffset = Mathf.Lerp(smoothedFootROffset, 0f, dt * 12f);
                }
                return;
            }

            float wantPelvisDrop = Mathf.Min(offL, offR);
            float rate = immediate ? 1f : Mathf.Clamp01(dt * 12f);
            smoothedPelvisDrop = Mathf.Lerp(smoothedPelvisDrop, wantPelvisDrop, rate);
            smoothedFootLOffset = Mathf.Lerp(smoothedFootLOffset, offL, rate);
            smoothedFootROffset = Mathf.Lerp(smoothedFootROffset, offR, rate);

            // 1) 骨盆跟随较低一脚下沉，确保低脚不拉直悬空（先登记还原保护，防未驱动动画帧或暂停时无限下沉）
            if (GuardBone(hips))
                hips.position += Vector3.up * (smoothedPelvisDrop * weight);

            // 2) 解析 2-Bone IK 将高脚精准抬放至上层石阶表面
            float liftL = (smoothedFootLOffset - smoothedPelvisDrop) * weight;
            float liftR = (smoothedFootROffset - smoothedPelvisDrop) * weight;
            if (Mathf.Abs(liftL) > 0.015f)
                SolveTwoBoneLegIK(leftUpLeg, leftLeg, leftFoot, leftFoot.position + Vector3.up * liftL, transform.forward);
            if (Mathf.Abs(liftR) > 0.015f)
                SolveTwoBoneLegIK(rightUpLeg, rightLeg, rightFoot, rightFoot.position + Vector3.up * liftR, transform.forward);

            footIkActiveThisFrame = true;
        }

        bool ProbeFootGround(Vector3 footPosWS, float refY, float maxRange, out float groundY)
        {
            groundY = refY;
            Vector3 rayOrigin = new Vector3(footPosWS.x, refY + maxRange + 0.45f, footPosWS.z);
            var hits = Physics.RaycastAll(rayOrigin, Vector3.down, maxRange * 2.2f + 0.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var tr = hits[i].transform;
                if (tr == null || tr == transform || tr.IsChildOf(transform)) continue;
                if (tr.GetComponentInParent<MythEnemyBase>() != null ||
                    tr.GetComponentInParent<TravelController>() != null ||
                    tr.GetComponentInParent<NpcInteractable>() != null)
                    continue;
                if (hits[i].point.y > best) { best = hits[i].point.y; found = true; }
            }
            if (found) groundY = best;
            return found;
        }

        /// <summary>
        /// 3A 防滑步锁脚系统（Analytical Foot Locking）：
        /// 监测行走/巡逻/奔跑时的支撑脚着地瞬间，将其世界坐标锚定在石板落点并通过 2-Bone Leg IK 死锁，
        /// 直到该脚抬离地面进入摆动相或超出自然步幅上限才丝滑释放，显著根治启停与加减速滑步！
        /// </summary>
        void ApplyAntiSlideFootLocking(string clip, float planarSpeed, float dt)
        {
            bool isLoco = clip == "Walk" || clip == "Run" || clip == "PatrolWalk";
            if (!isLoco || planarSpeed < 0.12f || planarSpeed > 8.5f)
            {
                footLLocked = false; footRLocked = false;
                footLWeight = Mathf.MoveTowards(footLWeight, 0f, dt * 10f);
                footRWeight = Mathf.MoveTowards(footRWeight, 0f, dt * 10f);
                return;
            }

            UpdateSingleFootLock(leftUpLeg, leftLeg, leftFoot, ref footLLocked, ref lockedFootLWS, ref footLWeight, dt);
            UpdateSingleFootLock(rightUpLeg, rightLeg, rightFoot, ref footRLocked, ref lockedFootRWS, ref footRWeight, dt);
        }

        void UpdateSingleFootLock(Transform upLeg, Transform leg, Transform foot, ref bool locked, ref Vector3 lockedPosWS, ref float weight, float dt)
        {
            if (upLeg == null || leg == null || foot == null) return;
            Vector3 fPos = foot.position;
            float baseY = transform.position.y;
            float footRelY = fPos.y - baseY;
            float plantThresh = charHeight * 0.11f;
            float liftThresh = charHeight * 0.15f;

            float len1 = Vector3.Distance(upLeg.position, leg.position);
            float len2 = Vector3.Distance(leg.position, fPos);
            float maxLegReach = (len1 + len2) * 0.94f;
            float maxStrideSlip = charHeight * 0.28f;

            if (!locked)
            {
                if (footRelY <= plantThresh)
                {
                    locked = true;
                    lockedPosWS = fPos;
                    footLockPinCount++;
                }
            }
            else
            {
                float hipToLock = Vector3.Distance(upLeg.position, lockedPosWS);
                float drift = Vector3.Distance(new Vector3(fPos.x, 0f, fPos.z), new Vector3(lockedPosWS.x, 0f, lockedPosWS.z));
                if (footRelY >= liftThresh || hipToLock > maxLegReach || drift > maxStrideSlip)
                    locked = false;
            }

            weight = Mathf.MoveTowards(weight, locked ? 0.85f : 0f, dt * (locked ? 16f : 12f));
            if (weight > 0.02f)
            {
                Vector3 pinTarget = Vector3.Lerp(fPos, new Vector3(lockedPosWS.x, fPos.y, lockedPosWS.z), weight);
                SolveTwoBoneLegIK(upLeg, leg, foot, pinTarget, transform.forward);
            }
        }

        void SolveTwoBoneLegIK(Transform upper, Transform lower, Transform foot, Vector3 targetWS, Vector3 poleFwdWS)
        {
            if (!GuardBone(upper) || !GuardBone(lower)) return;
            Vector3 pA = upper.position;
            Vector3 pB = lower.position;
            Vector3 pC = foot.position;
            float len1 = Vector3.Distance(pA, pB);
            float len2 = Vector3.Distance(pB, pC);
            if (len1 < 0.01f || len2 < 0.01f) return;

            Vector3 toTarget = targetWS - pA;
            float dist = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(len1 - len2) + 0.01f, (len1 + len2) * 0.995f);
            Vector3 dirT = toTarget.normalized;

            // 余弦定理求精确膝角
            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float angA = Mathf.Acos(cosA);

            // 膝盖极向量始终朝角色正前方弯曲（绝不反关节！）
            Vector3 pole = Vector3.ProjectOnPlane(poleFwdWS, dirT);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(pB - pA, dirT);
            pole.Normalize();

            Vector3 desiredKnee = pA + (dirT * Mathf.Cos(angA) + pole * Mathf.Sin(angA)) * len1;
            Quaternion rotUpper = Quaternion.FromToRotation((pB - pA).normalized, (desiredKnee - pA).normalized);
            upper.rotation = rotUpper * upper.rotation;

            Vector3 newB = lower.position;
            Vector3 newC = foot.position;
            Quaternion rotLower = Quaternion.FromToRotation((newC - newB).normalized, (targetWS - newB).normalized);
            lower.rotation = rotLower * lower.rotation;
        }

        void ApplyTurnInPlaceAndBanking(float planarSpeed, float turnRateDeg, bool inHeavyAttack, float dt)
        {
            if (inHeavyAttack || hips == null) return;

            // 1) 原地转身防滑步：转体速率 > 35°/s 且未大步移动时，自动叠加双腿交替微抬踏步与重心横移
            if (isBiped && planarSpeed < 0.45f && Mathf.Abs(turnRateDeg) > 35f)
            {
                float intensity = Mathf.Clamp01((Mathf.Abs(turnRateDeg) - 35f) / 140f);
                turnStepPhase += dt * (7.5f + intensity * 4.5f);
                float step = Mathf.Sin(turnStepPhase);
                if (leftUpLeg != null && GuardBone(leftUpLeg)) leftUpLeg.localRotation *= Quaternion.Euler(-Mathf.Max(0f, step) * 14f * intensity, 0f, 0f);
                if (leftLeg != null && GuardBone(leftLeg)) leftLeg.localRotation *= Quaternion.Euler(Mathf.Max(0f, step) * 24f * intensity, 0f, 0f);
                if (rightUpLeg != null && GuardBone(rightUpLeg)) rightUpLeg.localRotation *= Quaternion.Euler(-Mathf.Max(0f, -step) * 14f * intensity, 0f, 0f);
                if (rightLeg != null && GuardBone(rightLeg)) rightLeg.localRotation *= Quaternion.Euler(Mathf.Max(0f, -step) * 24f * intensity, 0f, 0f);
                if (GuardBone(hips))
                    hips.position += Vector3.up * (Mathf.Abs(step) * 0.03f * charHeight * 0.5f * intensity);
            }

            // 2) 高速移动/飞翔转弯压弯倾斜（Turn Banking）
            float wantBank = planarSpeed > 1.8f ? Mathf.Clamp(-turnRateDeg * 0.07f, -12f, 12f) : 0f;
            smoothedBankDeg = Mathf.Lerp(smoothedBankDeg, wantBank, dt * 6f);
            if (Mathf.Abs(smoothedBankDeg) > 0.2f && spine2 != null && GuardBone(spine2))
            {
                spine2.rotation = Quaternion.AngleAxis(smoothedBankDeg, transform.forward) * spine2.rotation;
            }
        }

        void ApplyHeadLookAt(Vector3 targetWS, float weight, bool immediate, float dt = 0.016f)
        {
            if (head == null) return;
            Vector3 toTarget = targetWS - head.position;
            if (toTarget.sqrMagnitude < 0.04f) return;

            Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
            float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.9f, 0.9f)) * Mathf.Rad2Deg;

            // 严控水平颈部转角 <= ±55°：超出 72° 后平滑回正（配合 NPC 全身转身），杜绝恐怖 180° 反拧与瞬跳！
            float absYaw = Mathf.Abs(yaw);
            float behindFade = 1f - Mathf.SmoothStep(68f, 108f, absYaw);
            yaw = Mathf.Clamp(yaw, -52f, 52f) * behindFade;
            pitch = Mathf.Clamp(pitch, -18f, 18f) * behindFade;

            float lerpK = immediate ? 1f : Mathf.Clamp01(dt * 6.0f);
            smoothedYawDeg = Mathf.Lerp(smoothedYawDeg, yaw, lerpK);
            smoothedPitchDeg = Mathf.Lerp(smoothedPitchDeg, pitch, lerpK);

            float y = smoothedYawDeg * weight;
            float p = smoothedPitchDeg * weight;

            // 先登记骨骼还原保护（独立文件 NineHeavenV4BonePoseKeeper.cs 在 Update(-50) 自动归位），
            // 若未能拿到有效 poseKeeper 宁可不叠加也绝不让头骨裸奔累乘！同时叠加解剖硬限幅，100% 杜绝头部倒翻！
            if (spine2 != null && GuardBone(spine2))
            {
                spine2.rotation = Quaternion.AngleAxis(y * 0.24f, Vector3.up) * spine2.rotation;
                poseKeeper?.ClampRotationDeviation(spine2, 34f);
            }
            if (neck != null && GuardBone(neck))
            {
                neck.rotation = Quaternion.AngleAxis(y * 0.32f, Vector3.up) * Quaternion.AngleAxis(p * 0.35f, transform.right) * neck.rotation;
                poseKeeper?.ClampRotationDeviation(neck, 36f);
            }
            if (GuardBone(head))
            {
                head.rotation = Quaternion.AngleAxis(y * 0.44f, Vector3.up) * Quaternion.AngleAxis(p * 0.65f, transform.right) * head.rotation;
                poseKeeper?.ClampRotationDeviation(head, 56f);
            }
        }

        void ApplyIdleMicroLife(string clip, float dt)
        {
            float t = Time.unscaledTime + breathSeed;
            // Boss 蓄力咆哮胸腔震颤（弥补无下颌骨时的威慑呼吸感！）
            if (clip == "Phase2Charge" && spine2 != null)
            {
                float roarTremor = Mathf.Sin(t * 28f) * 2.2f;
                if (GuardBone(spine2))
                {
                    spine2.rotation = Quaternion.AngleAxis(-8f + roarTremor, transform.right) * spine2.rotation;
                    poseKeeper?.ClampRotationDeviation(spine2, 34f);
                }
                if (head != null && GuardBone(head))
                {
                    head.rotation = Quaternion.AngleAxis(-10f + roarTremor * 1.3f, transform.right) * head.rotation;
                    poseKeeper?.ClampRotationDeviation(head, 56f);
                }
                return;
            }
            if (clip != "Idle" && clip != "TalkGesture") return;
            float breath = Mathf.Sin(t * 2.0f);
            if (spine2 != null && GuardBone(spine2))
            {
                spine2.rotation = Quaternion.AngleAxis(breath * 1.8f, transform.right) * spine2.rotation;
                poseKeeper?.ClampRotationDeviation(spine2, 34f);
            }
            if (clip == "TalkGesture" && head != null && GuardBone(head))
            {
                // NPC 对话微幅点头与语调偏头，摆脱站桩蜡像感
                float nod = Mathf.Sin(t * 3.1f) * 4.5f + Mathf.Sin(t * 1.4f) * 2.5f;
                float tilt = Mathf.Cos(t * 1.8f) * 4.0f;
                head.rotation = Quaternion.AngleAxis(nod, transform.right) * Quaternion.AngleAxis(tilt, transform.forward) * head.rotation;
                poseKeeper?.ClampRotationDeviation(head, 56f);
            }
            else if (head != null && lookWeight < 0.25f && GuardBone(head))
            {
                // 无人靠近时自然微幅环顾
                float glance = Mathf.Sin(t * 0.55f) * 9f;
                head.rotation = Quaternion.AngleAxis(glance, Vector3.up) * head.rotation;
                poseKeeper?.ClampRotationDeviation(head, 56f);
            }
        }

        void ApplyHitFlinchAndFlash(float dt)
        {
            // 1) 方向性局部躯干/头受击弹簧抖动
            if (flinchTimer > 0f)
            {
                flinchTimer = Mathf.Max(0f, flinchTimer - dt);
                float env = Mathf.Sin(Mathf.Clamp01(flinchTimer / 0.24f) * Mathf.PI);
                float ang = flinchAmpDeg * env;
                Quaternion qWorld = Quaternion.AngleAxis(ang, transform.TransformDirection(flinchAxisLocal));
                if (spine2 != null && GuardBone(spine2)) { spine2.rotation = qWorld * spine2.rotation; poseKeeper?.ClampRotationDeviation(spine2, 42f); }
                if (head != null && GuardBone(head)) { head.rotation = Quaternion.AngleAxis(ang * 0.7f, transform.TransformDirection(flinchAxisLocal)) * head.rotation; poseKeeper?.ClampRotationDeviation(head, 56f); }
            }

            // 2) 天兵举盾格挡左小臂震退反馈
            if (shieldRecoilTimer > 0f && leftForeArm != null && GuardBone(leftForeArm))
            {
                shieldRecoilTimer = Mathf.Max(0f, shieldRecoilTimer - dt);
                float kick = Mathf.Sin(Mathf.Clamp01(shieldRecoilTimer / 0.24f) * Mathf.PI);
                leftForeArm.localRotation *= Quaternion.Euler(-28f * kick, 14f * kick, 0f);
            }

            // 3) 0.09s 白金受击瞬间高亮闪光（零破坏原有元素自发光）
            if (bodyRenderers != null && flashMpb != null)
            {
                if (Time.time < hitFlashUntil)
                {
                    float k = Mathf.Clamp01((hitFlashUntil - Time.time) / 0.10f);
                    Color c = baseEmissionColor + hitFlashColor * (k * 0.78f);
                    for (int i = 0; i < bodyRenderers.Length; i++)
                    {
                        var r = bodyRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(flashMpb);
                        flashMpb.SetColor(PropEmissionColor, c);
                        r.SetPropertyBlock(flashMpb);
                    }
                }
                else if (hitFlashUntil > 0f)
                {
                    ClearHitFlash();
                    hitFlashUntil = -1f;
                }
            }
        }

        void ClearHitFlash()
        {
            if (bodyRenderers == null || flashMpb == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(flashMpb);
                flashMpb.SetColor(PropEmissionColor, baseEmissionColor);
                r.SetPropertyBlock(flashMpb);
            }
        }

        Transform ResolvePlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        static Transform FindBone(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindBone(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
