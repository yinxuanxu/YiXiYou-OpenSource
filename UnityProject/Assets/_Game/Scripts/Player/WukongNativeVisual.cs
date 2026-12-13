using System.Linq;
using UnityEngine;

namespace Zaomeng
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(TravelCombat))]
    public sealed class WukongNativeVisual : MonoBehaviour
    {
        [SerializeField] Animator motionSource;
        [SerializeField] GameObject model;
        [SerializeField] AnimationClip horizontalSweep;
        [SerializeField] AnimationClip risingSweep;
        AnimationClip spinSweep, forwardThrust, heavySmash;
        public bool HasSpinSweep => isActiveAndEnabled && attackVisual && spinSweep;
        public bool HasHeavySmash => isActiveAndEnabled && attackVisual && heavySmash;
        public bool HasForwardThrust => isActiveAndEnabled && attackVisual && forwardThrust;
        Transform attackPelvis;
        TrailRenderer[] swingTrails;
        TrailRenderer smashImpactTrail;
        int trailAction;
        static readonly Vector2[] SwingTrailWindows =
        {
            new Vector2(.20f, .68f), new Vector2(.14f, .75f),
            new Vector2(.20f, .79f), new Vector2(.08f, .48f),
            new Vector2(32f / 142f, 45f / 142f)
        };
        AnimationClip sampledTravelClip;
        Vector3 travelStartPelvis, previousAuthoredTravel;
        float travelFloorOffset;
        Vector3 spinLateralAxis;
        const float SpinLateralTravelMultiplier = 0.45f;

        static readonly string[] NativeNames =
        {
            "Pelvis", "Spine", "Chest", "Neck", "Head",
            "Clavicle.正X", "UpperArm.正X", "Forearm.正X", "正X·掌",
            "Clavicle.负X", "UpperArm.负X", "Forearm.负X", "负X·掌",
            "Thigh.正X", "Shin.正X", "Foot.正X", "Toe.正X",
            "Thigh.负X", "Shin.负X", "Foot.负X", "Toe.负X"
        };
        static readonly HumanBodyBones[] HumanBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
        };

        TravelCombat combat;
        GameObject visual, attackVisual;
        Transform attackLeftToe, attackRightToe, idleLeftToe, idleRightToe;
        Transform attackThighL, attackShinL, attackFootL;
        Transform attackThighR, attackShinR, attackFootR;
        Transform[] nativeBones, animatedTransforms;
        (Transform attack, Transform locomotion)[] recoveryBones;
        Transform attackGrip, attackStaff;
        Transform attackTail1, attackTail2, attackTail3;
        Vector3 attackTailPos1, attackTailPos2, attackTailPos3;
        Quaternion attackTailRot1, attackTailRot2, attackTailRot3;
        Renderer[] locomotionRenderers;
        bool[] locomotionRenderingOff;
        float recoveryBlend;
        Animator nativeAnimator;
        bool wasAttacking;
        CharacterController capsule;
        Motor3D motor;
        float idleGroundWeight;
        float smoothedRootYCorr;
        float smoothedLeftFootLift, smoothedRightFootLift;
        Avatar calibratedAvatar;
        Vector3[] restPositions;
        Quaternion[] restRotations;
        Renderer[] sourceRenderers, nativeRenderers;
        Transform staff, grip;
        Vector3 staffOffset;
        Quaternion staffRotation;
        Vector3 staffAxisInGrip;
        bool hasBindArm;
        Quaternion bindUpperLocal, bindForearmLocal, bindHandLocal;
        Vector3 palmGripLocal, staffAxisLocal, staffCenterLocal;
        float staffWorldLength;
        (Renderer renderer, int slot, MaterialPropertyBlock original)[] eyeSlots;
        MaterialPropertyBlock redEye;
        bool eyesLit;
        WukongClothFollow clothFollow;
        internal bool ClothFollowEnabled { get; set; } = true;

        // 自然手部握棒/轻握拳骨骼缓存（解决 T-Pose 五指张开僵直问题）
        struct FingerChain
        {
            public Transform j1, j2, j3;
            public Quaternion r1, r2, r3;
            public Vector3 curlAxisLocal1, curlAxisLocal2, curlAxisLocal3;
        }
        FingerChain[] rightFingers, leftFingers;
        FingerChain rightThumb, leftThumb;
        bool hasHandChains;

        void Start()
        {
            if (!motionSource || !motionSource.isHuman || !model || !horizontalSweep || !risingSweep)
                return;
            combat = GetComponent<TravelCombat>();
            capsule = GetComponent<CharacterController>();
            motor = GetComponent<Motor3D>();
            // Keep the humanoid controller as the source of locomotion and other existing moves.
            visual = Instantiate(model, motionSource.transform, false);
            visual.name = "Wukong Native";
            nativeAnimator = visual.GetComponent<Animator>();
            if (nativeAnimator) nativeAnimator.enabled = false;
            animatedTransforms = visual.GetComponentsInChildren<Transform>(true);
            nativeRenderers = visual.GetComponentsInChildren<Renderer>(true);
            sourceRenderers = motionSource.GetComponentsInChildren<Renderer>(true)
                .Except(nativeRenderers).ToArray();

            var oldBody = sourceRenderers.OfType<SkinnedMeshRenderer>().FirstOrDefault();
            var newBody = nativeRenderers.OfType<SkinnedMeshRenderer>()
                .OrderByDescending(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0).FirstOrDefault();
            if (oldBody && newBody && newBody.bounds.size.y > 0.01f)
                visual.transform.localScale *= oldBody.bounds.size.y / newBody.bounds.size.y;

            restPositions = animatedTransforms.Select(t => t.localPosition).ToArray();
            restRotations = animatedTransforms.Select(t => t.localRotation).ToArray();
            nativeBones = NativeNames.Select(n => animatedTransforms.First(t => t.name == n)).ToArray();
            var cloth = new[] { "Scarf.01", "Scarf.02", "Sash.01", "Sash.02" }
                .Select(n => animatedTransforms.FirstOrDefault(t => t.name == n)).ToArray();
            if (cloth.All(t => t))
            {
                Transform FindB(string bn) => animatedTransforms.FirstOrDefault(t => t.name == bn);
                clothFollow = new WukongClothFollow(
                    transform, nativeBones[0],
                    cloth[0], cloth[1], cloth[2], cloth[3],
                    FindB("Tassel.R"), FindB("Tassel.L"),
                    FindB("Skirt.正X"), FindB("Skirt.负X"),
                    FindB("Tail.01"), FindB("Tail.02"), FindB("Tail.03"));
            }
            InitHandGripChains();

            // Extract exact zero-twist bindpose local rotations for the right arm from the skinned mesh.
            if (newBody && newBody.sharedMesh && newBody.sharedMesh.bindposes.Length == newBody.bones.Length)
            {
                var bones = newBody.bones;
                var binds = newBody.sharedMesh.bindposes;
                int iClav = System.Array.IndexOf(bones, nativeBones[9]);
                int iUp = System.Array.IndexOf(bones, nativeBones[10]);
                int iLo = System.Array.IndexOf(bones, nativeBones[11]);
                int iHd = System.Array.IndexOf(bones, nativeBones[12]);
                if (iClav >= 0 && iUp >= 0 && iLo >= 0 && iHd >= 0)
                {
                    bindUpperLocal = (binds[iClav] * binds[iUp].inverse).rotation;
                    bindForearmLocal = (binds[iUp] * binds[iLo].inverse).rotation;
                    bindHandLocal = (binds[iLo] * binds[iHd].inverse).rotation;
                    hasBindArm = true;
                }
            }

            CalibrateAvatar(newBody);

            staff = animatedTransforms.FirstOrDefault(t => t.name == "JinGuBang");
            grip = nativeBones[12];
            if (staff && grip)
            {
                staffOffset = grip.InverseTransformPoint(staff.position);
                staffRotation = Quaternion.Inverse(grip.rotation) * staff.rotation;
                var shaft = staff.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name.StartsWith("Shaft"));
                if (shaft && shaft.sharedMesh)
                {
                    var b = shaft.sharedMesh.bounds;
                    var size = b.size;
                    Vector3 axis = size.x > size.y && size.x > size.z ? Vector3.right
                        : size.y > size.z ? Vector3.up : Vector3.forward;
                    Vector3 worldAxis = shaft.transform.TransformDirection(axis).normalized;
                    Vector3 worldCenter = shaft.transform.TransformPoint(b.center);
                    staffAxisInGrip = grip.InverseTransformDirection(worldAxis).normalized;
                    staffAxisLocal = staff.InverseTransformDirection(worldAxis).normalized;
                    staffCenterLocal = staff.InverseTransformPoint(worldCenter);
                    float halfLen = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 0.5f;
                    staffWorldLength = Vector3.Distance(
                        shaft.transform.TransformPoint(b.center - axis * halfLen),
                        shaft.transform.TransformPoint(b.center + axis * halfLen));
                    Transform mid1 = grip.Find("负X·中指1");
                    Vector3 refPt = mid1 ? mid1.position : grip.position;
                    Vector3 closestOnShaft = worldCenter + worldAxis * Vector3.Dot(refPt - worldCenter, worldAxis);
                    palmGripLocal = grip.InverseTransformPoint(closestOnShaft);
                }
            }
            if (!nativeAnimator) nativeAnimator = visual.AddComponent<Animator>();
            nativeAnimator.avatar = calibratedAvatar;
            nativeAnimator.runtimeAnimatorController = motionSource.runtimeAnimatorController;
            nativeAnimator.applyRootMotion = false;
            nativeAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            nativeAnimator.enabled = true;
            nativeAnimator.Rebind();
            foreach (var skin in nativeRenderers.OfType<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            attackVisual = Instantiate(model, motionSource.transform, false);
            attackVisual.name = "Wukong Native Attack";
            attackVisual.transform.localScale = visual.transform.localScale;
            var attackAnimator = attackVisual.GetComponent<Animator>();
            if (attackAnimator) Destroy(attackAnimator);
            var attackBones = attackVisual.GetComponentsInChildren<Transform>();
            attackGrip = attackBones.First(t => t.name == NativeNames[12]);
            attackStaff = attackBones.FirstOrDefault(t => t.name == "JinGuBang");
            // Both rigs are instances of the same prefab. Pair bones by hierarchy order.
            recoveryBones = attackVisual.GetComponentsInChildren<Transform>(true).Zip(animatedTransforms,
                (a, b) => (attack:a, locomotion:b))
                .Where(pair => pair.attack != attackVisual.transform
                    && (!attackStaff || !pair.attack.IsChildOf(attackStaff)))
                .ToArray();
            idleLeftToe = animatedTransforms.First(t => t.name == "Toe.正X");
            idleRightToe = animatedTransforms.First(t => t.name == "Toe.负X");
            attackLeftToe = attackBones.First(t => t.name == "Toe.正X");
            attackRightToe = attackBones.First(t => t.name == "Toe.负X");
            attackThighL = attackBones.FirstOrDefault(t => t.name == "Thigh.正X");
            attackShinL = attackBones.FirstOrDefault(t => t.name == "Shin.正X");
            attackFootL = attackBones.FirstOrDefault(t => t.name == "Foot.正X");
            attackThighR = attackBones.FirstOrDefault(t => t.name == "Thigh.负X");
            attackShinR = attackBones.FirstOrDefault(t => t.name == "Shin.负X");
            attackFootR = attackBones.FirstOrDefault(t => t.name == "Foot.负X");
            attackPelvis = attackBones.First(t => t.name == "Pelvis");
            attackTail1 = attackBones.FirstOrDefault(t => t.name == "Tail.01");
            attackTail2 = attackBones.FirstOrDefault(t => t.name == "Tail.02");
            attackTail3 = attackBones.FirstOrDefault(t => t.name == "Tail.03");
            if (attackTail1) { attackTailPos1 = attackTail1.localPosition; attackTailRot1 = attackTail1.localRotation; }
            if (attackTail2) { attackTailPos2 = attackTail2.localPosition; attackTailRot2 = attackTail2.localRotation; }
            if (attackTail3) { attackTailPos3 = attackTail3.localPosition; attackTailRot3 = attackTail3.localRotation; }
            spinSweep = Resources.LoadAll<AnimationClip>("WukongNativeCombo/SpinSweep")
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.length > 0f);
            forwardThrust = Resources.LoadAll<AnimationClip>("WukongNativeCombo/ForwardThrust")
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.length > 0f);
            heavySmash = Resources.LoadAll<AnimationClip>("WukongNativeCombo/HeavySmash")
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.length > 0f);
            WukongVolumeSkin.Attach(visual);
            WukongVolumeSkin.Attach(attackVisual);
            var facial = GetComponent<WukongFacialController>();
            if (facial) facial.BindRigs(visual, attackVisual);
            locomotionRenderers = visual.GetComponentsInChildren<Renderer>(true);
            locomotionRenderingOff = locomotionRenderers.Select(r => r.forceRenderingOff).ToArray();
            redEye = new MaterialPropertyBlock();
            eyeSlots = visual.GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials.Select((m, i) => (renderer:r, material:m, slot:i)))
                .Where(x => x.material && x.material.name == "Wukong_Eye")
                .Select(x => {
                    var original = new MaterialPropertyBlock();
                    x.renderer.GetPropertyBlock(original,x.slot);
                    return (x.renderer,x.slot,original);
                }).ToArray();
            var attackShaft = attackVisual.GetComponentsInChildren<MeshFilter>()
                .FirstOrDefault(f => f.name.StartsWith("Shaft") && f.sharedMesh);
            if (attackShaft && staffWorldLength > 0f)
            {
                Bounds bounds = attackShaft.sharedMesh.bounds;
                Vector3 extent = bounds.extents;
                Vector3 tip = extent.x > extent.y && extent.x > extent.z ? Vector3.right * extent.x
                    : extent.y > extent.z ? Vector3.up * extent.y : Vector3.forward * extent.z;
                swingTrails = new[] {
                    Vfx.CreateStaffTrail(attackShaft.transform, bounds.center + tip, staffWorldLength),
                    Vfx.CreateStaffTrail(attackShaft.transform, bounds.center - tip, staffWorldLength)
                };
            }
            attackVisual.SetActive(false);
            motionSource.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var renderer in sourceRenderers)
            {
                renderer.forceRenderingOff = true;
                if (renderer is SkinnedMeshRenderer s) s.updateWhenOffscreen = false;
            }

            // StaffVisual creates its weapon at runtime. The native model carries its own staff.
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "JinGuBang" && !t.IsChildOf(visual.transform) && !t.IsChildOf(attackVisual.transform))
                    foreach (var renderer in t.GetComponentsInChildren<Renderer>(true))
                        renderer.forceRenderingOff = true;
        }

        void CalibrateAvatar(SkinnedMeshRenderer body)
        {
            // AvatarBuilder uses the transforms of the reference pose. Build in model space from the exact symmetrical T-pose bindpose.
            Transform root = visual.transform;
            Transform parent = root.parent;
            Vector3 position = root.localPosition, scale = root.localScale;
            Quaternion rotation = root.localRotation;
            root.SetParent(null, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.localScale = Vector3.one;
            try
            {
                if (body && body.sharedMesh && body.sharedMesh.bindposes.Length == body.bones.Length)
                {
                    var bones = body.bones;
                    var binds = body.sharedMesh.bindposes;
                    Matrix4x4 meshToModel = body.transform.localToWorldMatrix;
                    // Restore every skinned bone in hierarchy order to its exact zero-twist T-pose bindpose (feet flat on ground).
                    for (int i = 0; i < animatedTransforms.Length; i++)
                    {
                        int bIdx = System.Array.IndexOf(bones, animatedTransforms[i]);
                        if (bIdx < 0) continue;
                        Matrix4x4 worldBind = meshToModel * binds[bIdx].inverse;
                        animatedTransforms[i].SetPositionAndRotation(worldBind.GetColumn(3), worldBind.rotation);
                    }
                }
                else
                {
                    Aim(0, 2, Vector3.up);
                    Aim(2, 4, Vector3.up);
                    for (int side = 0; side < 2; side++)
                    {
                        int arm = 6 + side * 4, leg = 13 + side * 4;
                        Vector3 outward = side == 0 ? Vector3.left : Vector3.right;
                        Aim(arm, arm + 1, outward);
                        Aim(arm + 1, arm + 2, outward);
                        var palm = nativeBones[arm + 2];
                        var knuckle = palm.Find(side == 0 ? "正X·中指1" : "负X·中指1");
                        if (knuckle) palm.rotation = Quaternion.FromToRotation(knuckle.position - palm.position, outward) * palm.rotation;
                        Aim(leg, leg + 1, Vector3.down);
                        Aim(leg + 1, leg + 2, Vector3.down);
                    }
                }
                var mapping = NativeNames.Select((name, i) => new HumanBone {
                    boneName = name, humanName = HumanTrait.BoneName[(int)HumanBones[i]],
                    limit = new HumanLimit { useDefaultValues = true }
                }).ToArray();
                calibratedAvatar = AvatarBuilder.BuildHumanAvatar(visual, new HumanDescription {
                    human = mapping, skeleton = animatedTransforms.Select(t => new SkeletonBone {
                        name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                    }).ToArray(), upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f,
                    lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f
                });
            }
            finally
            {
                root.SetParent(parent, false);
                root.localScale = scale;
                root.SetLocalPositionAndRotation(position, rotation);
                for (int i = 0; i < animatedTransforms.Length; i++)
                    animatedTransforms[i].SetLocalPositionAndRotation(restPositions[i], restRotations[i]);
            }
        }

        void Aim(int from, int to, Vector3 direction)
        {
            var t = nativeBones[from];
            t.rotation = Quaternion.FromToRotation(nativeBones[to].position - t.position, direction) * t.rotation;
        }

        float GroundSurfaceHeight()
        {
            var bounds = capsule.bounds;
            if (SampleWalkableGround(bounds.center, bounds.min.y, out float y, out _))
                return y;
            return bounds.min.y;
        }

        bool SampleWalkableGround(Vector3 worldXZ, float refFloorY, out float groundY, out Vector3 groundNormal, float maxStepUp = 0.48f)
        {
            float castStartOffset = Mathf.Max(0.65f, maxStepUp + 0.25f);
            Vector3 origin = new Vector3(worldXZ.x, refFloorY + castStartOffset, worldXZ.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, castStartOffset + 0.75f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            Vector3 bestN = Vector3.up;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform == null || h.transform.IsChildOf(transform)) continue;
                if (h.normal.y <= 0.55f) continue;
                if (h.point.y > refFloorY + maxStepUp) continue;
                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    bestN = h.normal;
                    found = true;
                }
            }
            groundY = found ? bestY : refFloorY;
            groundNormal = bestN;
            return found;
        }

        void LateUpdate()
        {
            if (!visual) return;
            nativeAnimator.SetFloat("Speed", motionSource.GetFloat("Speed"));
            bool groundedRecovery = motor && motor.IsGrounded && (Time.time - combat.FireLandingTime < .18f
                || Time.time < combat.AerialSmashSettleUntil || combat.IsAerialSmash);
            nativeAnimator.SetBool("InAir", !groundedRecovery && motionSource.GetBool("InAir"));
            nativeAnimator.speed = motionSource.speed;
            bool storm = combat.IsAttacking && combat.CurrentAction == 6;
            bool gaze = combat.IsAttacking && combat.CurrentAction == 5;
            if (gaze || eyesLit)
            {
                foreach (var eye in eyeSlots)
                {
                    if (gaze)
                    {
                        eye.renderer.GetPropertyBlock(redEye, eye.slot);
                        redEye.SetColor("_Color", new Color(1f,.08f,.025f));
                        float glow = Mathf.Lerp(.35f,1.45f,Mathf.Sin(Mathf.PI * combat.ActionPhase01));
                        redEye.SetColor("_EmissionColor", new Color(glow,.018f,.006f));
                        eye.renderer.SetPropertyBlock(redEye, eye.slot);
                    }
                    else eye.renderer.SetPropertyBlock(eye.original.isEmpty ? null : eye.original, eye.slot);
                }
                eyesLit = gaze;
            }
            AnimationClip attack = combat.CurrentAction == 1 ? horizontalSweep
                : combat.CurrentAction == 2 ? risingSweep
                : combat.CurrentAction == 3 || storm ? spinSweep
                : combat.CurrentAction == TravelCombat.ThrustAction ? forwardThrust
                : combat.CurrentAction == TravelCombat.FinisherAction ? heavySmash : null;
            if (combat.IsAttacking && attack)
            {
                if (!wasAttacking)
                {
                    SetLocomotionVisible(false);
                    attackVisual.SetActive(true);
                    wasAttacking = true;
                }
                var root = attackVisual.transform;
                if (attack == heavySmash && swingTrails != null && !smashImpactTrail)
                {
                    attack.SampleAnimation(attackVisual, attack.length * TravelCombat.NativeSmashImpactPhase);
                    smashImpactTrail = swingTrails[0].transform.position.y < swingTrails[1].transform.position.y
                        ? swingTrails[0] : swingTrails[1];
                }
                root.localPosition = restPositions[0];
                bool usesAuthoredTravel = !combat.IsAerialSmash
                    && (attack == spinSweep || attack == forwardThrust || attack == heavySmash);
                if (usesAuthoredTravel && sampledTravelClip != attack)
                {
                    attack.SampleAnimation(attackVisual, 0f);
                    travelStartPelvis = root.InverseTransformPoint(attackPelvis.position);
                    previousAuthoredTravel = Vector3.zero;
                    if (attack == spinSweep)
                        spinLateralAxis = Vector3.Cross(Vector3.up, combat.AttackFacing).normalized;
                    travelFloorOffset = capsule && capsule.enabled
                        ? GroundSurfaceHeight() + 0.025f * root.lossyScale.y
                            - Mathf.Min(attackLeftToe.position.y, attackRightToe.position.y)
                        : 0f;
                }
                sampledTravelClip = usesAuthoredTravel ? attack : null;
                attack.SampleAnimation(attackVisual, combat.ActionPhase01 * attack.length);
                // Preserve relocated Tail.01/02/03 bindpose positions so legacy clips never displace the tail bones!
                if (attackTail1) { attackTail1.localPosition = attackTailPos1; attackTail1.localRotation = attackTailRot1; }
                if (attackTail2) { attackTail2.localPosition = attackTailPos2; attackTail2.localRotation = attackTailRot2; }
                if (attackTail3) { attackTail3.localPosition = attackTailPos3; attackTail3.localRotation = attackTailRot3; }
                if (usesAuthoredTravel && capsule && capsule.enabled)
                {
                    // Let the controller collide with the level along the authored footwork.
                    // Subtract the sampled travel from the visual so it moves only once.
                    Vector3 travel = Vector3.ProjectOnPlane(root.TransformVector(
                        root.InverseTransformPoint(attackPelvis.position) - travelStartPelvis), Vector3.up);
                    Vector3 controllerTravel = attack == spinSweep
                        ? travel - Vector3.Project(travel, spinLateralAxis) * (1f - SpinLateralTravelMultiplier)
                        : travel;
                    Vector3 delta = controllerTravel - previousAuthoredTravel;
                    if (!storm && delta.sqrMagnitude > 1e-10f) capsule.Move(delta);
                    previousAuthoredTravel = controllerTravel;
                    root.position += Vector3.up * travelFloorOffset - travel;
                }
                else if (capsule && capsule.enabled)
                {
                    float toe = Mathf.Min(attackLeftToe.position.y, attackRightToe.position.y);
                    float floor = combat.IsAerialSmash && !motor.IsGrounded
                        ? capsule.bounds.min.y : GroundSurfaceHeight();
                    root.position += Vector3.up * (floor + 0.025f * root.lossyScale.y - toe);
                }
                // 楼梯打斗双腿防穿模贴地：实测双脚各自所在台阶高度，自动抬升/屈膝防前脚或弓步腿陷进高台阶！
                if (capsule && capsule.enabled && (!combat.IsAerialSmash || motor.IsGrounded))
                    ApplyAttackStairFootIK(root);
                BlendSmashRecovery(attack == heavySmash);
                if (storm && swingTrails != null)
                {
                    foreach (var trail in swingTrails)
                        trail.emitting = combat.ActionPhase01 > .12f && combat.ActionPhase01 < .86f;
                }
                else UpdateSwingTrails();
                return;
            }
            if (wasAttacking)
            {
                trailAction = 0;
                if (swingTrails != null)
                    foreach (var trail in swingTrails) { trail.emitting = false; trail.Clear(); }
                sampledTravelClip = null;
                attackVisual.SetActive(false);
                SetLocomotionVisible(true);
                wasAttacking = false;
            }
            recoveryBlend = 0f;
            ApplySkillMotion();
            UpdateCarryPose();
            ApplyNaturalHandPoses();
            AlignIdleSoles(groundedRecovery);
            UpdateClothFollow();
        }

        void InitHandGripChains()
        {
            Transform FindB(string bn) => animatedTransforms.FirstOrDefault(t => t.name == bn);
            FingerChain BuildChain(string prefix, string finger, Vector3 worldCurlAxis, bool isThumb)
            {
                var c = new FingerChain
                {
                    j1 = FindB($"{prefix}·{finger}1"),
                    j2 = FindB($"{prefix}·{finger}2"),
                    j3 = FindB($"{prefix}·{finger}3")
                };
                if (!c.j1) return c;
                c.r1 = c.j1.localRotation;
                if (c.j2) c.r2 = c.j2.localRotation;
                if (c.j3) c.r3 = c.j3.localRotation;

                // 计算从骨段指向下一骨段的向量，自动校验旋转轴方向确保 100% 向掌心内扣（绝不反折！）
                Vector3 palmDown = -visual.transform.up; // T-Pose 中双掌心均朝下 (-Y)
                Vector3 boneDir = c.j2 ? (c.j2.position - c.j1.position).normalized : (prefix == "负X" ? -visual.transform.right : visual.transform.right);
                Vector3 testAxis = worldCurlAxis.normalized;
                if (isThumb)
                {
                    // 拇指向掌心下方+手指内侧合拢
                    Vector3 inwardDir = (palmDown * 0.75f + (prefix == "负X" ? -visual.transform.forward : -visual.transform.forward) * 0.35f).normalized;
                    if (Vector3.Dot(Quaternion.AngleAxis(30f, testAxis) * boneDir, inwardDir) < Vector3.Dot(Quaternion.AngleAxis(-30f, testAxis) * boneDir, inwardDir))
                        testAxis = -testAxis;
                }
                else
                {
                    if (Vector3.Dot(Quaternion.AngleAxis(30f, testAxis) * boneDir, palmDown) < Vector3.Dot(Quaternion.AngleAxis(-30f, testAxis) * boneDir, palmDown))
                        testAxis = -testAxis;
                }
                c.curlAxisLocal1 = c.j1.parent ? c.j1.parent.InverseTransformDirection(testAxis).normalized : Vector3.forward;
                c.curlAxisLocal2 = c.j2 && c.j2.parent ? c.j2.parent.InverseTransformDirection(testAxis).normalized : Vector3.forward;
                c.curlAxisLocal3 = c.j3 && c.j3.parent ? c.j3.parent.InverseTransformDirection(testAxis).normalized : Vector3.forward;
                return c;
            }

            Transform rIdx = FindB("负X·食指1"), rPnk = FindB("负X·小指1");
            Transform lIdx = FindB("正X·食指1"), lPnk = FindB("正X·小指1");
            if (!rIdx || !rPnk || !lIdx || !lPnk) return;

            Vector3 rAxis = (rIdx.position - rPnk.position).normalized;
            Vector3 lAxis = (lIdx.position - lPnk.position).normalized;
            string[] fNames = { "食指", "中指", "无名指", "小指" };
            rightFingers = fNames.Select(f => BuildChain("负X", f, rAxis, false)).ToArray();
            leftFingers = fNames.Select(f => BuildChain("正X", f, lAxis, false)).ToArray();
            rightThumb = BuildChain("负X", "拇指", visual.transform.right + visual.transform.forward * 0.45f, true);
            leftThumb = BuildChain("正X", "拇指", -visual.transform.right + visual.transform.forward * 0.45f, true);
            hasHandChains = true;
        }

        static void ApplyFingerCurl(in FingerChain c, float a1, float a2, float a3)
        {
            if (c.j1) c.j1.localRotation = Quaternion.AngleAxis(a1, c.curlAxisLocal1) * c.r1;
            if (c.j2) c.j2.localRotation = Quaternion.AngleAxis(a2, c.curlAxisLocal2) * c.r2;
            if (c.j3) c.j3.localRotation = Quaternion.AngleAxis(a3, c.curlAxisLocal3) * c.r3;
        }

        void ApplyNaturalHandPoses()
        {
            if (!hasHandChains) return;
            // 右手（负X）：紧握金箍棒的自然抓握（四指递进扣紧棍身 + 拇指扣压）
            for (int i = 0; i < rightFingers.Length; i++)
            {
                float step = i * 4f;
                ApplyFingerCurl(rightFingers[i], 72f + step, 80f + step * 0.6f, 58f);
            }
            ApplyFingerCurl(rightThumb, 40f, 44f, 28f);

            // 左手（正X）：自然微握拳（待机即有自然武者弧度，奔跑时收紧握拳）
            float runW = nativeAnimator ? Mathf.Clamp01(nativeAnimator.GetFloat("Speed")) : 0f;
            float baseL = Mathf.Lerp(42f, 64f, runW);
            for (int i = 0; i < leftFingers.Length; i++)
            {
                float step = i * 5f;
                ApplyFingerCurl(leftFingers[i], baseL + step, baseL * 1.15f + step * 0.5f, baseL * 0.85f);
            }
            ApplyFingerCurl(leftThumb, Mathf.Lerp(24f, 36f, runW), Mathf.Lerp(26f, 38f, runW), 18f);
        }

        void UpdateClothFollow()
        {
            if (!ClothFollowEnabled || clothFollow == null) return;
            Vector3 right = Vector3.ProjectOnPlane(nativeBones[10].position - nativeBones[6].position, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            clothFollow.Step(Time.deltaTime, right, forward, staff, staffCenterLocal, staffAxisLocal, staffWorldLength);
        }

        void SetLocomotionVisible(bool visible)
        {
            for (int i = 0; i < locomotionRenderers.Length; i++)
                locomotionRenderers[i].forceRenderingOff = !visible || locomotionRenderingOff[i];
        }

        void BlendSmashRecovery(bool isSmash)
        {
            if (!isSmash || !motor || !motor.IsGrounded)
            {
                recoveryBlend = 0f;
                return;
            }

            if (combat.CanMoveDuringSmashRecovery
                && (recoveryBlend > 0f || (combat.travel && combat.travel.MoveRequested)))
                recoveryBlend = Mathf.MoveTowards(recoveryBlend, 1f, Time.deltaTime / .24f);

            // Settle into the actual idle stance before switching visible rigs.
            float idleBlend = combat.IsAerialSmash ? combat.AerialSmashRecovery
                : Mathf.InverseLerp(.83f, .97f, combat.ActionPhase01);
            float blend = Mathf.Max(recoveryBlend, idleBlend);
            if (blend <= 0f) return;
            float weight = Mathf.SmoothStep(0f, 1f, blend);
            UpdateCarryPose(recovering: true);
            ApplyNaturalHandPoses();
            AlignIdleSoles(combat.IsAerialSmash);
            UpdateClothFollow();
            Vector3 oldGripOffset = attackStaff ? attackGrip.InverseTransformPoint(attackStaff.position) : Vector3.zero;
            Quaternion oldGripRotation = attackStaff
                ? Quaternion.Inverse(attackGrip.rotation) * attackStaff.rotation : Quaternion.identity;

            var root = attackVisual.transform;
            root.position = Vector3.Lerp(root.position, visual.transform.position, weight);
            root.rotation = Quaternion.Slerp(root.rotation, visual.transform.rotation, weight);
            foreach (var pair in recoveryBones)
            {
                pair.attack.localPosition = Vector3.Lerp(pair.attack.localPosition, pair.locomotion.localPosition, weight);
                pair.attack.localRotation = Quaternion.Slerp(pair.attack.localRotation, pair.locomotion.localRotation, weight);
            }

            if (attackStaff && staff)
            {
                Vector3 offset = Vector3.Lerp(oldGripOffset, grip.InverseTransformPoint(staff.position), weight);
                Quaternion rotation = Quaternion.Slerp(oldGripRotation,
                    Quaternion.Inverse(grip.rotation) * staff.rotation, weight);
                attackStaff.SetPositionAndRotation(attackGrip.TransformPoint(offset), attackGrip.rotation * rotation);
            }
        }

        void UpdateSwingTrails()
        {
            if (swingTrails == null) return;
            Vector2 window = SwingTrailWindows[combat.ComboIndex];
            float phase = combat.ActionPhase01;
            bool smash = combat.CurrentAction == TravelCombat.FinisherAction && smashImpactTrail;
            foreach (var trail in swingTrails)
            {
                if (trailAction != combat.CurrentAction) trail.Clear();
                trail.emitting = (!smash || trail == smashImpactTrail) && phase >= window.x && phase <= window.y;
            }
            trailAction = combat.CurrentAction;
        }

        void AlignIdleSoles(bool fireLanded)
        {
            Transform root = visual.transform;
            root.localPosition = restPositions[0];
            if (!capsule || !capsule.enabled || !motor || !motor.IsGrounded)
            {
                idleGroundWeight = 0f;
                smoothedRootYCorr = Mathf.Lerp(smoothedRootYCorr, 0f, Time.deltaTime * 14f);
                smoothedLeftFootLift = Mathf.Lerp(smoothedLeftFootLift, 0f, Time.deltaTime * 14f);
                smoothedRightFootLift = Mathf.Lerp(smoothedRightFootLift, 0f, Time.deltaTime * 14f);
                return;
            }

            float dt = Mathf.Max(0.001f, Time.deltaTime);
            float speed = motionSource.GetFloat("Speed");
            float targetIkWeight = 1f - Mathf.InverseLerp(0.05f, 0.28f, speed);
            idleGroundWeight = fireLanded ? 1f : Mathf.MoveTowards(idleGroundWeight, targetIkWeight, dt * 10f);

            float refFloorY = capsule.bounds.min.y;
            float soleOffset = 0.020f * root.lossyScale.y;

            // 分别在左右脚掌与脚尖位置向下精准检测台阶高度（彻底解决站在楼梯上单脚/双脚悬空问题！）
            Transform lFoot = nativeBones[15], rFoot = nativeBones[19];
            bool hitL1 = SampleWalkableGround(lFoot.position, refFloorY, out float lFootY, out Vector3 lNorm);
            bool hitL2 = SampleWalkableGround(idleLeftToe.position, refFloorY, out float lToeY, out _);
            bool hitL = hitL1 || hitL2;
            float leftGroundY = (hitL1 && hitL2) ? Mathf.Max(lFootY, lToeY) : (hitL1 ? lFootY : (hitL2 ? lToeY : refFloorY));

            bool hitR1 = SampleWalkableGround(rFoot.position, refFloorY, out float rFootY, out Vector3 rNorm);
            bool hitR2 = SampleWalkableGround(idleRightToe.position, refFloorY, out float rToeY, out _);
            bool hitR = hitR1 || hitR2;
            float rightGroundY = (hitR1 && hitR2) ? Mathf.Max(rFootY, rToeY) : (hitR1 ? rFootY : (hitR2 ? rToeY : refFloorY));

            float centerGroundY = GroundSurfaceHeight();
            float targetSupportY = centerGroundY;
            if (hitL && hitR)
            {
                // 站在楼梯两级台阶之间时，将骨盆平滑下沉至较低那一级台阶，再由双腿 2-Bone IK 把高脚稳稳屈膝踩上高台阶！
                float diff = Mathf.Abs(leftGroundY - rightGroundY);
                if (diff <= 0.42f)
                    targetSupportY = Mathf.Min(leftGroundY, rightGroundY);
                else
                    targetSupportY = Mathf.Max(leftGroundY, rightGroundY); // 悬崖边缘防坠落
            }
            else if (hitL) targetSupportY = leftGroundY;
            else if (hitR) targetSupportY = rightGroundY;

            // 即使在走路/奔跑上楼梯时也保留柔和贴地权重，彻底杜绝上下台阶时整体浮空！
            float curMinSoleY = Mathf.Min(idleLeftToe.position.y, idleRightToe.position.y);
            float wantCorr = (targetSupportY + soleOffset) - curMinSoleY;
            if (!fireLanded) wantCorr = Mathf.Clamp(wantCorr, -0.42f, 0.24f);
            float groundApplyW = Mathf.Lerp(0.65f, 1.0f, idleGroundWeight);
            float targetRootCorr = wantCorr * groundApplyW;
            smoothedRootYCorr = fireLanded ? targetRootCorr : Mathf.Lerp(smoothedRootYCorr, targetRootCorr, 1f - Mathf.Exp(-18f * dt));
            root.position += Vector3.up * smoothedRootYCorr;

            // 站立/慢步时启用双腿解析 2-Bone Foot IK，让高台阶那条腿自然屈膝稳踩上阶、低台阶脚稳踩下阶！
            if (idleGroundWeight > 0.01f)
            {
                float wantLiftL = hitL ? Mathf.Clamp((leftGroundY + soleOffset) - idleLeftToe.position.y, -0.06f, 0.40f) : 0f;
                float wantLiftR = hitR ? Mathf.Clamp((rightGroundY + soleOffset) - idleRightToe.position.y, -0.06f, 0.40f) : 0f;
                float ikLerp = 1f - Mathf.Exp(-16f * dt);
                smoothedLeftFootLift = Mathf.Lerp(smoothedLeftFootLift, wantLiftL * idleGroundWeight, ikLerp);
                smoothedRightFootLift = Mathf.Lerp(smoothedRightFootLift, wantLiftR * idleGroundWeight, ikLerp);

                if (Mathf.Abs(smoothedLeftFootLift) > 0.003f)
                    SolveStairLegIK(nativeBones[13], nativeBones[14], lFoot, idleLeftToe, smoothedLeftFootLift, lNorm);
                if (Mathf.Abs(smoothedRightFootLift) > 0.003f)
                    SolveStairLegIK(nativeBones[17], nativeBones[18], rFoot, idleRightToe, smoothedRightFootLift, rNorm);
            }
            else
            {
                smoothedLeftFootLift = Mathf.Lerp(smoothedLeftFootLift, 0f, dt * 12f);
                smoothedRightFootLift = Mathf.Lerp(smoothedRightFootLift, 0f, dt * 12f);
            }
        }

        void SolveStairLegIK(Transform thigh, Transform shin, Transform foot, Transform toe, float liftY, Vector3 groundNormal)
        {
            if (!thigh || !shin || !foot || !toe) return;
            Vector3 hipPos = thigh.position;
            Vector3 kneePos = shin.position;
            Vector3 anklePos = foot.position;
            float upperLen = Vector3.Distance(hipPos, kneePos);
            float lowerLen = Vector3.Distance(kneePos, anklePos);
            if (upperLen < 0.05f || lowerLen < 0.05f) return;

            Quaternion savedFootRot = foot.rotation;
            Vector3 targetAnkle = anklePos + Vector3.up * liftY;
            Vector3 delta = targetAnkle - hipPos;
            float dist = delta.magnitude;
            if (dist < 1e-4f) return;

            float minReach = Mathf.Abs(upperLen - lowerLen) + 0.015f;
            float maxReach = (upperLen + lowerLen) * 0.992f;
            float reach = Mathf.Clamp(dist, minReach, maxReach);
            Vector3 axis = delta / dist;

            // 膝盖极向量严格朝向脚尖前方（保证膝盖只自然向前弯曲，绝不反折或内扣！）
            Vector3 kneeFwd = Vector3.ProjectOnPlane(toe.position - anklePos, Vector3.up);
            if (kneeFwd.sqrMagnitude < 1e-5f) kneeFwd = visual.transform.forward;
            Vector3 pole = Vector3.ProjectOnPlane(kneeFwd, axis);
            if (pole.sqrMagnitude < 1e-5f) pole = Vector3.ProjectOnPlane(kneePos - hipPos, axis);
            if (pole.sqrMagnitude < 1e-5f) return;

            float along = (upperLen * upperLen - lowerLen * lowerLen + reach * reach) / (2f * reach);
            float perp = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - along * along));
            Vector3 desiredKnee = hipPos + axis * along + pole.normalized * perp;
            Vector3 desiredAnkle = hipPos + axis * reach;

            thigh.rotation = Quaternion.FromToRotation(shin.position - hipPos, desiredKnee - hipPos) * thigh.rotation;
            shin.rotation = Quaternion.FromToRotation(foot.position - shin.position, desiredAnkle - shin.position) * shin.rotation;

            // 保持脚掌水平贴合台阶踏面（微微随地形法线倾斜）
            Quaternion slopeAlign = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, groundNormal), 0.5f);
            foot.rotation = slopeAlign * savedFootRot;
        }

        void ApplyAttackStairFootIK(Transform attackRoot)
        {
            if (!attackFootL || !attackFootR || !attackLeftToe || !attackRightToe) return;
            float refFloorY = capsule.bounds.min.y;
            float soleOffset = 0.024f * attackRoot.lossyScale.y;

            bool hitL1 = SampleWalkableGround(attackFootL.position, refFloorY, out float lFootY, out Vector3 lNorm, 0.85f);
            bool hitL2 = SampleWalkableGround(attackLeftToe.position, refFloorY, out float lToeY, out _, 0.85f);
            bool hitL = hitL1 || hitL2;
            float leftGroundY = (hitL1 && hitL2) ? Mathf.Max(lFootY, lToeY) : (hitL1 ? lFootY : (hitL2 ? lToeY : refFloorY));

            bool hitR1 = SampleWalkableGround(attackFootR.position, refFloorY, out float rFootY, out Vector3 rNorm, 0.85f);
            bool hitR2 = SampleWalkableGround(attackRightToe.position, refFloorY, out float rToeY, out _, 0.85f);
            bool hitR = hitR1 || hitR2;
            float rightGroundY = (hitR1 && hitR2) ? Mathf.Max(rFootY, rToeY) : (hitR1 ? rFootY : (hitR2 ? rToeY : refFloorY));

            // 1) 若前冲弓步冲上更高一级台阶，穿透深度超过单腿舒适屈膝上限（0.28m）时，先柔和抬升整体根节点防止大腿/小腿没入台阶！
            float penL = hitL ? ((leftGroundY + soleOffset) - Mathf.Min(attackLeftToe.position.y, attackFootL.position.y)) : 0f;
            float penR = hitR ? ((rightGroundY + soleOffset) - Mathf.Min(attackRightToe.position.y, attackFootR.position.y)) : 0f;
            float maxPen = Mathf.Max(penL, penR);
            const float maxComfortableKneeLift = 0.28f;
            if (maxPen > maxComfortableKneeLift)
            {
                float rootLift = Mathf.Min(maxPen - maxComfortableKneeLift, 0.55f);
                attackRoot.position += Vector3.up * rootLift;
            }

            // 2) 仅对穿透台阶的脚执行向上屈膝 2-Bone IK（腾空招式如重砸跃起时脚高于地面，pen <= 0，完全不干涉空中动作！）
            float liftL = hitL ? ((leftGroundY + soleOffset) - Mathf.Min(attackLeftToe.position.y, attackFootL.position.y)) : 0f;
            if (liftL > 0.004f)
                SolveStairLegIK(attackThighL, attackShinL, attackFootL, attackLeftToe, Mathf.Clamp(liftL, 0f, 0.42f), lNorm);

            float liftR = hitR ? ((rightGroundY + soleOffset) - Mathf.Min(attackRightToe.position.y, attackFootR.position.y)) : 0f;
            if (liftR > 0.004f)
                SolveStairLegIK(attackThighR, attackShinR, attackFootR, attackRightToe, Mathf.Clamp(liftR, 0f, 0.42f), rNorm);
        }

        void ApplySkillMotion()
        {
            if (!combat.IsAttacking || Time.deltaTime <= 0f) return;
            float p = combat.ActionPhase01;
            float weight = Mathf.Sin(Mathf.PI * p);
            float yaw, lean, lift;
            switch (combat.CurrentAction)
            {
                case 4: yaw = -12; lean = 24; lift = 22; break;
                case 5: yaw = -14; lean = -7; lift = 53; break;
                case 6: yaw = 48 * Mathf.Sin(6 * Mathf.PI * p); lean = 12; lift = 42; break;
                case 7: yaw = 34 * Mathf.Sin(2 * Mathf.PI * combat.seventyTwoHits * p); lean = 17; lift = 35; break;
                case 8: yaw = 28 * Mathf.Sin(12 * Mathf.PI * p); lean = Mathf.Lerp(-17, 25, p); lift = 55 - 24 * p; break;
                case 9: yaw = 18; lean = 23; lift = 30; break;
                default: return;
            }
            Vector3 right = (nativeBones[10].position - nativeBones[6].position).normalized;
            Vector3 ahead = Vector3.Cross(right, Vector3.up).normalized;
            Transform chest = nativeBones[2];
            chest.rotation = Quaternion.AngleAxis(yaw * weight, Vector3.up)
                * Quaternion.AngleAxis(lean * weight, right) * chest.rotation;
            nativeBones[10].rotation = Quaternion.AngleAxis(-lift * weight, right) * nativeBones[10].rotation;
            nativeBones[6].rotation = Quaternion.AngleAxis(-lift * .38f * weight, ahead) * nativeBones[6].rotation;
        }

        void UpdateCarryPose(bool recovering = false)
        {
            if (!staff || !grip) return;
            if (staffAxisInGrip.sqrMagnitude > 0.01f && (recovering || (!nativeAnimator.GetBool("InAir") && !combat.IsAttacking)))
            {
                var pelvis = nativeBones[0];
                var chest = nativeBones[2];
                var shoulder = nativeBones[10];
                var elbow = nativeBones[11];

                // Stable torso basis: right = leftShoulder->rightShoulder projected on XZ, forward = right x up.
                Vector3 outward = Vector3.ProjectOnPlane(shoulder.position - nativeBones[6].position, Vector3.up).normalized;
                if (outward.sqrMagnitude < 0.001f) outward = visual.transform.right;
                Vector3 forward = Vector3.Cross(outward, Vector3.up).normalized;

                float speed = Mathf.Clamp01(nativeAnimator.GetFloat("Speed"));
                var state = nativeAnimator.GetCurrentAnimatorStateInfo(0);
                float sway = Mathf.Sin(state.normalizedTime * Mathf.PI * 2f) * speed;

                // Reset right arm to its true zero-twist bindpose before IK so no 180-deg animator twist leaks into DQS.
                if (hasBindArm)
                {
                    shoulder.localRotation = bindUpperLocal;
                    elbow.localRotation = bindForearmLocal;
                    grip.localRotation = bindHandLocal;
                }

                float upperLen = Vector3.Distance(shoulder.position, elbow.position);
                float lowerLen = Vector3.Distance(elbow.position, grip.position);
                float armLength = upperLen + lowerLen;

                // Natural relaxed hanging arm beside/slightly behind right hip; extends back cleanly when running.
                Vector3 handTarget = shoulder.position + armLength *
                    (outward * (0.28f + 0.08f * speed)
                     - forward * (0.50f + 0.20f * speed + 0.05f * sway)
                     - Vector3.up * (0.78f - 0.14f * speed));

                // Diagonal back-carry staff axis: from right-low-back up-left behind the left shoulder.
                Vector3 carryAxis = (-outward * (0.68f - 0.04f * speed)
                                     - forward * (0.28f + 0.08f * speed)
                                     + Vector3.up * (0.82f - 0.20f * speed + 0.05f * sway)).normalized;

                // Solve twist-free two-bone IK from the clean bindpose starting point.
                SolveCleanCarryArm(shoulder, elbow, grip, upperLen, lowerLen,
                    handTarget, outward * 0.55f - forward * 0.80f - Vector3.up * 0.15f, carryAxis);

                // Exact palm grip world position.
                Vector3 palmWorld = grip.TransformPoint(palmGripLocal);

                // Back-surface clearance guard: keep the upper shaft cleanly behind chest/scarf and spine.
                Vector3 chestAnchor = chest.position - forward * 0.24f;
                float tChest = Vector3.Dot(chestAnchor - palmWorld, carryAxis);
                if (tChest > 0.05f)
                {
                    Vector3 onLine = palmWorld + carryAxis * tChest;
                    float forwardPenetration = Vector3.Dot(onLine - chestAnchor, forward);
                    if (forwardPenetration > 0f)
                    {
                        Vector3 clearedPoint = onLine - forward * (forwardPenetration + 0.01f);
                        carryAxis = (clearedPoint - palmWorld).normalized;
                    }
                }
                // Also ensure spine/waist clearance behind pelvis.
                Vector3 spineAnchor = Vector3.Lerp(pelvis.position, chest.position, 0.35f) - forward * 0.25f;
                float tSpine = Vector3.Dot(spineAnchor - palmWorld, carryAxis);
                if (tSpine > 0.02f)
                {
                    Vector3 onLine = palmWorld + carryAxis * tSpine;
                    float forwardPenetration = Vector3.Dot(onLine - spineAnchor, forward);
                    if (forwardPenetration > 0f)
                    {
                        Vector3 clearedPoint = onLine - forward * (forwardPenetration + 0.01f);
                        carryAxis = (clearedPoint - palmWorld).normalized;
                    }
                }

                // Place JinGuBang strictly through the palm grip along carryAxis.
                if (staffAxisLocal.sqrMagnitude > 0.01f && staffWorldLength > 0.1f)
                {
                    Quaternion baseStaffRot = grip.rotation * staffRotation;
                    Vector3 curStaffAxis = (baseStaffRot * staffAxisLocal).normalized;
                    if (Vector3.Dot(curStaffAxis, carryAxis) < 0f) curStaffAxis = -curStaffAxis;
                    staff.rotation = Quaternion.FromToRotation(curStaffAxis, carryAxis) * baseStaffRot;
                    Vector3 desiredCenter = palmWorld + carryAxis * (0.06f * staffWorldLength);
                    staff.position = desiredCenter - staff.TransformVector(staffCenterLocal);
                    return;
                }
            }
            staff.SetPositionAndRotation(grip.TransformPoint(staffOffset), grip.rotation * staffRotation);
        }

        void SolveCleanCarryArm(Transform shoulder, Transform elbow, Transform wrist,
                                float upper, float lower,
                                Vector3 target, Vector3 elbowGuide, Vector3 carryAxis)
        {
            Vector3 start = shoulder.position;
            Vector3 delta = target - start;
            if (delta.sqrMagnitude < 1e-8f) return;
            Vector3 axis = delta.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(elbowGuide, axis);
            if (pole.sqrMagnitude < 1e-8f)
                pole = Vector3.ProjectOnPlane(elbow.position - start, axis);
            float reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + 0.005f, (upper + lower) * 0.975f);
            float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
            Vector3 joint = start + axis * along +
                pole.normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));

            // 1) Shortest-arc swing of upper arm from clean bindpose (zero artificial twist).
            shoulder.rotation = Quaternion.FromToRotation(elbow.position - start, joint - start) * shoulder.rotation;

            // 2) Shortest-arc swing of forearm toward wrist target.
            Vector3 handPos = start + axis * reach;
            elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, handPos - elbow.position) * elbow.rotation;

            // 3) Gently align palm grip axis with carryAxis, sharing forearm pronation/supination
            //    and clamping wrist deviation to keep sleeve & wrist skinning 100% distortion-free.
            Vector3 curAxis = (wrist.rotation * staffAxisInGrip).normalized;
            Vector3 desiredAxis = Vector3.Dot(curAxis, carryAxis) >= 0f ? carryAxis : -carryAxis;
            Quaternion fullAlign = Quaternion.FromToRotation(curAxis, desiredAxis);

            // Split twist around the forearm bone axis so forearm shares half the roll smoothly.
            Vector3 forearmAxis = (wrist.position - elbow.position).normalized;
            fullAlign.ToAngleAxis(out float alignAngle, out Vector3 alignAxis);
            if (alignAngle > 180f) { alignAngle -= 360f; }
            if (Mathf.Abs(alignAngle) > 0.01f && alignAxis.sqrMagnitude > 0.001f)
            {
                float forearmRoll = Mathf.Clamp(alignAngle * Vector3.Dot(alignAxis.normalized, forearmAxis) * 0.5f, -40f, 40f);
                elbow.rotation = Quaternion.AngleAxis(forearmRoll, forearmAxis) * elbow.rotation;
            }

            // Recompute remaining alignment for wrist and clamp within comfortable anatomical range.
            curAxis = (wrist.rotation * staffAxisInGrip).normalized;
            desiredAxis = Vector3.Dot(curAxis, carryAxis) >= 0f ? carryAxis : -carryAxis;
            Quaternion wristAlign = Quaternion.FromToRotation(curAxis, desiredAxis);
            wristAlign.ToAngleAxis(out float wristAngle, out Vector3 wristAxis);
            if (wristAngle > 180f) wristAngle -= 360f;
            float clampedWrist = Mathf.Clamp(wristAngle, -50f, 50f);
            if (Mathf.Abs(clampedWrist) > 0.01f && wristAxis.sqrMagnitude > 0.001f)
                wrist.rotation = Quaternion.AngleAxis(clampedWrist, wristAxis) * wrist.rotation;
        }

        void OnDestroy()
        {
            if (calibratedAvatar) Destroy(calibratedAvatar);
            if (visual) Destroy(visual);
            if (attackVisual) Destroy(attackVisual);
            if (sourceRenderers != null)
                foreach (var renderer in sourceRenderers)
                    if (renderer) renderer.forceRenderingOff = false;
        }
    }
}
