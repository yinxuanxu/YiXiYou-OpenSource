using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 猴哥的金箍棒：运行时用基本体拼出来（金箍 + 暗红棍身），挂在右手骨上，
    /// 并根据 TravelCombat 的动作阶段摆动右臂，做出挥棍的弧线。
    /// 不做骨骼动画，纯程序化，所以不需要额外美术资源。
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class StaffVisual : MonoBehaviour
    {
        [Header("尺寸")]
        public float length = 1.75f;
        public float radius = 0.032f;
        public float capLength = 0.12f;
        public float capRadius = 0.042f;
        [Tooltip("红色纹带的圈数")]
        public int bandCount = 6;
        public float bandHeight = 0.075f;

        [Header("配色（参考图：通体金 + 红色云纹）")]
        public Color shaftColor = new Color(0.86f, 0.62f, 0.18f);
        public Color goldColor = new Color(0.98f, 0.82f, 0.36f);
        public Color bandColor = new Color(0.62f, 0.10f, 0.09f);

        [Header("握持姿态")]
        [Tooltip("棍子相对右手的位置偏移")]
        public Vector3 gripOffset = new Vector3(0f, -0.05f, 0f);
        [Tooltip("静止时棍子的朝向（相对手掌）")]
        public Vector3 idleEuler = new Vector3(0f, 0f, 24f);

        [Header("挥击幅度（度）")]
        public float windupAngle = 40f;
        public float strikeAngle = 85f;
        public float followAngle = 20f;

        TravelCombat combat;
        Transform hand;
        Transform leftHand, rightIndex, leftIndex;
        [System.Serializable] sealed class StaffSample { public Vector3 grip, axis; }
        [System.Serializable] sealed class StaffTrack { public StaffSample[] samples; }
        [System.Serializable] sealed class StaffTrackSet { public StaffTrack[] tracks; }
        StaffTrackSet authoredStaff;
        bool hasStaffPose;
        Vector3 lastStaffGrip, lastStaffAxis;

        Transform leftArm, hips, spine, spine1, spine2, neck, head, headTop;
        readonly Vector3[] clearanceCenters = new Vector3[7];
        readonly float[] clearanceRadii = { .125f, .126f, .142f, .132f, .057f, .057f, .151f };
        readonly Vector3[] gripSearchAxes = { Vector3.right, Vector3.forward, Vector3.up };
        Transform staffRoot;
        Transform armR;
        Quaternion armBase;
        Quaternion staffBaseWorld;
        bool ready;

        void Start()
        {
            combat = GetComponent<TravelCombat>();
            if (combat == null) combat = GetComponentInParent<TravelCombat>();
            var asset = Resources.Load<TextAsset>("WukongComboV24/StaffTracks");
            if (asset != null) authoredStaff = JsonUtility.FromJson<StaffTrackSet>(asset.text);
            BuildAndAttach();
        }

        void BuildAndAttach()
        {
            // 找右手骨
            foreach (var tr in GetComponentsInChildren<Transform>())
            {
                string n = tr.name.ToLower().Replace(" ", "");
                if (hand == null && n.EndsWith("righthand")) hand = tr;
                if (armR == null && n.EndsWith("rightarm")) armR = tr;
                if (n.EndsWith(":leftarm")) leftArm = tr;
                if (n.EndsWith(":hips")) hips = tr;
                if (n.EndsWith(":spine")) spine = tr;
                if (n.EndsWith(":spine1")) spine1 = tr;
                if (n.EndsWith(":spine2")) spine2 = tr;
                if (n.EndsWith(":neck")) neck = tr;
                if (n.EndsWith(":head")) head = tr;
                if (n.EndsWith(":headtop_end")) headTop = tr;
                if (leftHand == null && n.EndsWith("lefthand")) leftHand = tr;
                if (rightIndex == null && n.EndsWith("righthandindex1")) rightIndex = tr;
                if (leftIndex == null && n.EndsWith("lefthandindex1")) leftIndex = tr;
            }
            if (hand == null)
            {
                Debug.LogWarning("[Staff] 没找到右手骨，金箍棒不显示");
                return;
            }
            if (armR != null) armBase = armR.rotation;

            // 用程序化圆柱 + 贴图重建（避免 FBX 材质链路问题）
            var root = new GameObject("JinGuBang");
            root.transform.SetParent(hand, false);
            staffRoot = root.transform;

            var tex = Resources.Load<Texture2D>("staff_tex");
            Material mShaft = MakeMat(Color.white, 0.45f, 0.2f, new Color(0.10f, 0.08f, 0.03f));
            if (tex != null) mShaft.mainTexture = tex;
            else Debug.LogWarning("[Staff] 贴图 staff_tex 未加载");
            Material mGold = MakeMat(new Color(0.98f, 0.80f, 0.32f), 0.35f, 0.2f, new Color(0.18f, 0.13f, 0.04f));

            // 握点：手心对准棍身靠下的位置（约 30% 处），这样棍子主要向上延伸，不会插进身体
            float gripShift = length * 0.30f;

            // 棍身（带纹理）
            var shaftGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaftGo.name = "Shaft";
            Strip(shaftGo);
            shaftGo.transform.SetParent(root.transform, false);
            shaftGo.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            shaftGo.transform.localPosition = new Vector3(0f, gripShift, 0f);
            shaftGo.GetComponent<MeshRenderer>().sharedMaterial = mShaft;

            // 两端：端箍 + 三道细环 + 圆头（参考图的端部样式）
            for (int s2 = -1; s2 <= 1; s2 += 2)
            {
                float tipY = gripShift + s2 * (length * 0.5f);

                // 端箍（略粗）
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = "Collar" + (s2 > 0 ? "Top" : "Bottom");
                Strip(cap);
                cap.transform.SetParent(root.transform, false);
                cap.transform.localScale = new Vector3(capRadius * 2f, capLength * 0.5f, capRadius * 2f);
                cap.transform.localPosition = new Vector3(0f, tipY - s2 * capLength * 0.5f, 0f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = mGold;

                // 圆头
                var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                knob.name = "Knob" + (s2 > 0 ? "Top" : "Bottom");
                Strip(knob);
                knob.transform.SetParent(root.transform, false);
                knob.transform.localScale = Vector3.one * capRadius * 2.0f;
                knob.transform.localPosition = new Vector3(0f, tipY, 0f);
                knob.GetComponent<MeshRenderer>().sharedMaterial = mGold;

                // 三道细金环
                for (int r = 0; r < 3; r++)
                {
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "Ring" + (s2 > 0 ? "Top" : "Bottom") + r;
                    Strip(ring);
                    ring.transform.SetParent(root.transform, false);
                    float rr = radius * 1.18f;
                    ring.transform.localScale = new Vector3(rr * 2f, 0.011f, rr * 2f);
                    ring.transform.localPosition = new Vector3(0f, tipY - s2 * (capLength + 0.05f + r * 0.075f), 0f);
                    ring.GetComponent<MeshRenderer>().sharedMaterial = mGold;
                }
            }

            // 手骨缩放补偿
            Vector3 hs = hand.lossyScale;
            root.transform.localScale = new Vector3(
                Mathf.Approximately(hs.x, 0f) ? 1f : 1f / hs.x,
                Mathf.Approximately(hs.y, 0f) ? 1f : 1f / hs.y,
                Mathf.Approximately(hs.z, 0f) ? 1f : 1f / hs.z) * 1.15f;

            root.transform.localPosition = gripOffset;
            root.transform.localRotation = Quaternion.Euler(idleEuler);
            staffBaseWorld = root.transform.rotation;

            ready = true;
        }

        // Run after clip sampling and its entry/exit blends. Resolve the weapon as
        // one rigid capsule, then put both wrists on the corrected grip targets.
        void KeepStaffClear(ref Vector3 grip, ref Vector3 direction, float spacing, float worldLength,
                            Vector3 animatedRight, Vector3 animatedLeft, bool useTrack)
        {
            if (!hips || !spine || !spine1 || !spine2 || !neck || !head || !headTop || !leftArm)
                return;
            Transform rightElbow = hand.parent;
            Transform leftElbow = leftHand.parent;
            if (!rightElbow || !leftElbow || rightElbow.parent != armR || leftElbow.parent != leftArm)
                return;

            Vector3 shoulderSide = (armR.position-leftArm.position).normalized;
            Vector3 torsoUp = Vector3.ProjectOnPlane(neck.position-hips.position, shoulderSide).normalized;
            Vector3 torsoForward = Vector3.Cross(shoulderSide, torsoUp);
            float scale = Vector3.Distance(head.position, headTop.position) / .27f;
            if (scale < .001f) return;
            clearanceCenters[0] = Vector3.Lerp(hips.position, spine.position, .35f);
            clearanceCenters[1] = Vector3.Lerp(spine.position, spine1.position, .60f);
            clearanceCenters[2] = Vector3.Lerp(spine1.position, spine2.position, .70f);
            clearanceCenters[3] = Vector3.Lerp(spine2.position, neck.position, .35f);
            clearanceCenters[4] = leftArm.position;
            clearanceCenters[5] = armR.position;
            clearanceCenters[6] = Vector3.Lerp(head.position, headTop.position, .44f);
            float rodRadius = capRadius * staffRoot.TransformVector(Vector3.right).magnitude;
            float butt = worldLength * .25f;
            float tip = worldLength * .75f;
            float clearance = StaffClearance(grip, direction, butt, tip, scale, rodRadius);
            if (clearance >= .012f * scale && !useTrack) return;

            Vector3 authoredGrip = grip;
            Vector3 authoredAxis = direction;
            Vector3 animatedAxis = (animatedLeft - animatedRight).normalized;
            Quaternion toTrack = Quaternion.FromToRotation(animatedAxis, direction);
            Vector3 rightPalmOffset = toTrack * (animatedRight - hand.position);
            Vector3 leftPalmOffset = toTrack * (animatedLeft - leftHand.position);
            float rightReach = Vector3.Distance(armR.position, rightElbow.position) +
                               Vector3.Distance(rightElbow.position, hand.position) - .002f * scale;
            float leftReach = Vector3.Distance(leftArm.position, leftElbow.position) +
                              Vector3.Distance(leftElbow.position, leftHand.position) - .002f * scale;

            Vector3 ReachableOffset(Vector3 center, Vector3 axis, Vector3 offset,
                                    Transform shoulder, float reach)
            {
                Vector3 rotated = Quaternion.FromToRotation(authoredAxis, axis) * offset;
                Vector3 toGrip = center - shoulder.position;
                if ((toGrip - rotated).sqrMagnitude <= reach * reach) return rotated;
                float along = Vector3.Dot(rotated, axis);
                Vector3 radial = Vector3.ProjectOnPlane(rotated, axis);
                Vector3 towardGrip = Vector3.ProjectOnPlane(toGrip, axis);
                if (towardGrip.sqrMagnitude < 1e-8f) return rotated;
                float angle = Vector3.SignedAngle(radial, towardGrip, axis);
                return axis * along + Quaternion.AngleAxis(Mathf.Clamp(angle, -65f, 65f), axis) * radial;
            }

            float maxTurn = Mathf.Clamp(29f * Time.deltaTime, .045f, .56f);
            float minimumDot = Mathf.Cos(maxTurn);
            Vector3 LimitTurn(Vector3 axis)
            {
                if (!hasStaffPose || Vector3.Dot(lastStaffAxis, axis) >= minimumDot) return axis;
                return Vector3.RotateTowards(lastStaffAxis, axis, maxTurn, 0f).normalized;
            }

            float Score(Vector3 candidate, Vector3 axis)
            {
                Vector3 front = candidate + axis * spacing;
                Vector3 backOffset = ReachableOffset(candidate, axis, rightPalmOffset, armR, rightReach);
                Vector3 frontOffset = ReachableOffset(front, axis, leftPalmOffset, leftArm, leftReach);
                float rightError = Mathf.Max(0, Vector3.Distance(armR.position, candidate - backOffset) - rightReach);
                float leftError = Mathf.Max(0, Vector3.Distance(leftArm.position, front - frontOffset) - leftReach);
                float backDepth = Mathf.Max(0, .025f * scale - Vector3.Dot(candidate - backOffset - armR.position, torsoForward));
                float frontDepth = Mathf.Max(0, .025f * scale - Vector3.Dot(front - frontOffset - leftArm.position, torsoForward));
                float deficit = Mathf.Max(0, .012f * scale -
                    StaffClearance(candidate, axis, butt, tip, scale, rodRadius));
                float pitchError = Mathf.Max(0, Mathf.Abs(axis.y - authoredAxis.y) - .16f);
                return (candidate - authoredGrip).sqrMagnitude
                    + 1.2f * scale * scale * pitchError * pitchError
                    + .085f * scale * scale * (axis - authoredAxis).sqrMagnitude
                    + (hasStaffPose ? .34f * scale * scale * (axis - lastStaffAxis).sqrMagnitude : 0f)
                    + 650f * (backDepth * backDepth + frontDepth * frontDepth)
                    + 2400f * (rightError * rightError + leftError * leftError)
                    + 2400f * deficit * deficit;
            }

            float Optimize(ref Vector3 position, ref Vector3 axisNow)
            {
                float best = Score(position, axisNow);
                for (float step = .08f; step >= .0012f; step *= .5f)
                {
                    for (int pass = 0; pass < 6; pass++)
                    {
                        Vector3 nextPosition = position, nextAxis = axisNow;
                        float startScore = best;
                        foreach (Vector3 basis in gripSearchAxes)
                        {
                            for (int sign = -1; sign <= 1; sign += 2)
                            {
                                Vector3 moved = position + basis * (sign * step * scale);
                                Vector3 turned = LimitTurn((axisNow + basis * (sign * step * 4f)).normalized);
                                float moveScore = Score(moved, axisNow);
                                if (moveScore < best)
                                {
                                    best = moveScore;
                                    nextPosition = moved;
                                    nextAxis = axisNow;
                                }
                                float turnScore = Score(position, turned);
                                if (turnScore < best)
                                {
                                    best = turnScore;
                                    nextPosition = position;
                                    nextAxis = turned;
                                }
                            }
                        }
                        if (startScore - best < 1e-8f) break;
                        position = nextPosition;
                        axisNow = nextAxis;
                    }
                }

                return best;
            }

            Vector3 position = grip, axisNow = LimitTurn(direction);
            float chosen = Optimize(ref position, ref axisNow);
            if (hasStaffPose)
            {
                Vector3 candidate = lastStaffGrip;
                Vector3 axis = lastStaffAxis;
                float cost = Optimize(ref candidate, ref axis);
                if (cost < chosen)
                {
                    chosen = cost;
                    position = candidate;
                    axisNow = axis;
                }
            }
            if (chosen > .012f * scale * scale)
            {
                // Near a shoulder the feasible path can lie on either side of
                // the limb. Try both sides of the authored direction.
                for (int turnDegrees = 30; turnDegrees <= 60; turnDegrees += 30)
                {
                    foreach (Vector3 basis in gripSearchAxes)
                    {
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            Vector3 candidate = authoredGrip;
                            Vector3 axis = LimitTurn(Quaternion.AngleAxis(sign * turnDegrees, basis) * authoredAxis);
                            float cost = Optimize(ref candidate, ref axis);
                            if (cost < chosen)
                            {
                                chosen = cost;
                                position = candidate;
                                axisNow = axis;
                            }
                        }
                    }
                    if (chosen <= .012f * scale * scale) break;
                }
            }

            Quaternion rotation = Quaternion.FromToRotation(authoredAxis, axisNow);
            Vector3 frontGrip = position + axisNow * spacing;
            Vector3 backWrist = ReachableOffset(position, axisNow, rightPalmOffset, armR, rightReach);
            Vector3 frontWrist = ReachableOffset(frontGrip, axisNow, leftPalmOffset, leftArm, leftReach);
            SolveStaffArm(armR, rightElbow, hand, position - backWrist, torsoForward + shoulderSide * .65f - torsoUp * .55f,
                Quaternion.FromToRotation(rotation * rightPalmOffset, backWrist) * rotation * toTrack);
            SolveStaffArm(leftArm, leftElbow, leftHand, frontGrip - frontWrist, torsoForward - shoulderSide * .65f - torsoUp * .55f,
                Quaternion.FromToRotation(rotation * leftPalmOffset, frontWrist) * rotation * toTrack);
            grip = position;
            direction = axisNow;
        }

        float StaffClearance(Vector3 grip, Vector3 direction, float butt, float tip, float scale, float radius)
        {
            float distance = float.PositiveInfinity;
            for (int i = 0; i < clearanceCenters.Length; i++)
            {
                Vector3 delta = clearanceCenters[i] - grip;
                float along = Mathf.Clamp(Vector3.Dot(delta, direction), -butt, tip);
                distance = Mathf.Min(distance, (delta-direction*along).magnitude - clearanceRadii[i]*scale - radius);
            }
            return distance;
        }

        internal static void SolveStaffArm(Transform shoulder, Transform elbow, Transform wrist,
                                  Vector3 target, Vector3 elbowGuide, Quaternion gripRotation)
        {
            Vector3 start = shoulder.position;
            Vector3 delta = target - start;
            if (delta.sqrMagnitude < 1e-8f) return;
            Vector3 axis = delta.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(elbowGuide, axis);
            if (pole.sqrMagnitude < 1e-8f)
                pole = Vector3.ProjectOnPlane(elbow.position - start, axis);
            float upper = Vector3.Distance(start, elbow.position);
            float lower = Vector3.Distance(elbow.position, wrist.position);
            float reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper-lower)+.0001f, upper+lower-.0001f);
            float along = (upper*upper - lower*lower + reach*reach) / (2f*reach);
            Vector3 joint = start + axis*along +
                pole.normalized * Mathf.Sqrt(Mathf.Max(0, upper*upper-along*along));
            Quaternion wristRotation = gripRotation * wrist.rotation;
            shoulder.rotation = Quaternion.FromToRotation(elbow.position-start, joint-start) * shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(wrist.position-elbow.position,
                start + axis*reach-elbow.position) * elbow.rotation;
            wrist.rotation = wristRotation;
        }

        static void Strip(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        static Material MakeMat(Color c, float smooth, float metal, Color? emission = null)
        {
            return RuntimeMaterials.CreateInstanceLit(c, 1f - smooth, metal, emission);
        }

        bool SampleStaffTrack(float phase, out Vector3 grip, out Vector3 axis, out float spacing)
        {
            grip = axis = Vector3.zero;
            spacing = 0f;
            if (authoredStaff?.tracks == null || combat.ComboIndex >= authoredStaff.tracks.Length
                || !hips || !neck || !head || !headTop || !leftArm) return false;

            StaffSample[] samples = authoredStaff.tracks[combat.ComboIndex].samples;
            if (samples == null || samples.Length < 2) return false;
            float frame = phase * (samples.Length - 1);
            int before = Mathf.Min(Mathf.FloorToInt(frame), samples.Length - 2);
            float alpha = frame - before;
            Vector3 localGrip = Vector3.Lerp(samples[before].grip, samples[before + 1].grip, alpha);
            Vector3 localAxis = Vector3.Slerp(samples[before].axis, samples[before + 1].axis, alpha);

            Vector3 side = (armR.position - leftArm.position).normalized;
            Vector3 up = Vector3.ProjectOnPlane(neck.position - hips.position, side).normalized;
            Vector3 forward = Vector3.Cross(side, up);
            float scale = Vector3.Distance(head.position, headTop.position) / .27f;
            grip = hips.position + scale * (localGrip.x * side + localGrip.y * up + localGrip.z * forward);
            axis = (localAxis.x * side + localAxis.y * up + localAxis.z * forward).normalized;
            spacing = .155f * scale;
            if (hasStaffPose)
            {
                float dt = Mathf.Min(Time.deltaTime, .05f);
                axis = Vector3.RotateTowards(lastStaffAxis, axis, 26f * dt, 0f);
                grip = Vector3.MoveTowards(lastStaffGrip, grip, 7f * scale * dt);
            }
            return true;
        }

        public Vector3 AttackTip => staffRoot
            ? staffRoot.TransformPoint(Vector3.up * (.8f * length))
            : transform.position + transform.forward;

        void LateUpdate()
        {
            if (!ready || combat == null || armR == null) return;

            int action = combat.CurrentAction;
            float p = combat.ActionPhase01;

            if (combat.UsesAuthoredSweep && leftHand != null && rightIndex != null && leftIndex != null)
            {
                Vector3 rightGrip = Vector3.Lerp(hand.position, rightIndex.position, 0.58f);
                Vector3 leftGrip = Vector3.Lerp(leftHand.position, leftIndex.position, 0.58f);
                if (combat.ComboIndex < 2)
                {
                    Vector3 towardsLongEnd = rightGrip - leftGrip;
                    if (towardsLongEnd.sqrMagnitude > 0.0001f)
                    {
                        Vector3 direction = towardsLongEnd.normalized;
                        staffRoot.rotation = Quaternion.FromToRotation(staffRoot.up, direction) * staffRoot.rotation;
                        float worldLength = length * staffRoot.TransformVector(Vector3.up).magnitude;
                        // The short cap is at -0.20L in staff space. Leave a short tail behind the left palm.
                        staffRoot.position = leftGrip + direction * (0.11f * worldLength);
                        hasStaffPose = false;
                        return;
                    }
                }
                Vector3 axis = leftGrip - rightGrip;
                if (axis.sqrMagnitude > 0.0001f)
                {
                    Vector3 animatedRight = rightGrip;
                    Vector3 animatedLeft = leftGrip;
                    float spacing = axis.magnitude;
                    axis.Normalize();
                    bool useTrack = SampleStaffTrack(p, out Vector3 trackGrip, out Vector3 trackAxis, out float trackSpacing);
                    if (useTrack)
                    {
                        rightGrip = trackGrip;
                        axis = trackAxis;
                        spacing = trackSpacing;
                    }
                    float worldLength = length * staffRoot.TransformVector(Vector3.up).magnitude;
                    KeepStaffClear(ref rightGrip, ref axis, spacing, worldLength, animatedRight, animatedLeft, useTrack);
                    hasStaffPose = useTrack;
                    lastStaffGrip = rightGrip;
                    lastStaffAxis = axis;
                    staffRoot.rotation = Quaternion.FromToRotation(staffRoot.up, axis) * staffRoot.rotation;
                    // Choke up toward the butt during the two-handed sweep so the
                    // short end clears the shoulder as the staff turns forward.
                    // Geometry is centered at local +0.30L. Place the rear hand at 25%
                    // of the complete weapon, including the hand-scale compensation.
                    staffRoot.position = rightGrip - axis.normalized * (worldLength * 0.05f);
                    return;
                }
            }

            hasStaffPose = false;
            if (TravelCombat.IsNormalAttack(action))
            {
                ApplyNormalSwing(action, p);
                return;
            }

            float angle = 0f;      // 绕角色上方的水平挥击角
            float tilt = 0f;       // 下压角

            switch (action)
            {
                case 4: // 烈焰闪：直刺
                    angle = -70f * Mathf.Sin(p * Mathf.PI);
                    tilt = -25f * Mathf.Sin(p * Mathf.PI);
                    break;

                case 5: // 火眼金睛：横举蓄力
                    angle = -25f;
                    tilt = -35f * Mathf.Sin(p * Mathf.PI);
                    break;

                case 6: // 烈焰风暴：绕身横扫
                    angle = Mathf.Lerp(0f, 360f, Mathf.Clamp01(p));
                    break;

                case 7: // 七十二斩：连续小斜劈
                    angle = Mathf.Sin(p * Mathf.PI * 4f) * 55f;
                    tilt = -12f;
                    break;

                case 8: // 火魔斩：举棍下劈
                    tilt = Mathf.Lerp(-40f, 60f, Mathf.Clamp01(p * 1.6f));
                    angle = 0f;
                    break;

                case 9: // 筋斗云：横持前冲
                    angle = 70f;
                    tilt = -10f;
                    break;
            }

            // 关键：Animator 每帧会覆写骨骼，写手臂没用；改成直接摆棍子（棍子不受动画驱动）
            Transform basis = (combat.travel != null && combat.travel.visualPivot != null)
                ? combat.travel.visualPivot : transform;

            // 手臂已经由 WukongPose 驱动，棍子只需要一点点"手腕"补偿，避免动作翻倍
            const float wristScale = 0.3f;
            angle *= wristScale;
            tilt *= wristScale;

            if (action == 0)
            {
                // 待机/移动：握在手心，斜举（柔软回正）
                Vector3 carryDir = (Vector3.up * 0.72f + basis.right * 0.50f + basis.forward * 0.12f).normalized;
                Quaternion target = Quaternion.FromToRotation(staffRoot.up, carryDir) * staffRoot.rotation;
                staffRoot.rotation = Quaternion.Slerp(staffRoot.rotation, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
                staffRoot.position = Vector3.Lerp(staffRoot.position, hand.position, 1f - Mathf.Exp(-16f * Time.deltaTime));
            }
            else
            {
                Quaternion swing = Quaternion.AngleAxis(angle, basis.up) * Quaternion.AngleAxis(tilt, basis.right);
                staffRoot.rotation = swing * staffBaseWorld;
                staffRoot.position = hand.position;
            }
        }

        void ApplyNormalSwing(int action, float phase)
        {
            float yaw, elevation;
            switch (action)
            {
                case 1:
                    yaw = TravelCombat.SampleAttack(phase, action, 60f, -110f, 12f, 68f);
                    elevation = TravelCombat.SampleAttack(phase, action, 54f, 15f, 4f, 30f);
                    break;
                case 2:
                    yaw = TravelCombat.SampleAttack(phase, action, 68f, 110f, -12f, -62f);
                    elevation = TravelCombat.SampleAttack(phase, action, 30f, -36f, 26f, 42f);
                    break;
                case 3:
                    yaw = TravelCombat.SampleAttack(phase, action, -62f, -142f, 14f, 54f);
                    elevation = TravelCombat.SampleAttack(phase, action, 42f, 2f, -12f, 48f);
                    break;
                default:
                    yaw = TravelCombat.SampleAttack(phase, action, 54f, 0f, 0f, 60f);
                    elevation = TravelCombat.SampleAttack(phase, action, 48f, 132f, -34f, 54f);
                    break;
            }

            Vector3 horizontal = Quaternion.AngleAxis(yaw, Vector3.up) * combat.AttackFacing;
            float radians = elevation * Mathf.Deg2Rad;
            Vector3 direction = horizontal * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
            staffRoot.rotation = Quaternion.FromToRotation(staffRoot.up, direction) * staffRoot.rotation;
            staffRoot.position = hand.position;
        }
    }
}



