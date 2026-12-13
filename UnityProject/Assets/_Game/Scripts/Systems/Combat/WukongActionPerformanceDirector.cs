using UnityEngine;
using Zaomeng.Systems.Flight;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》3A 全身 91 骨（兼 33 骨基线）叠加动作演出导演器（[DefaultExecutionOrder(130)]）：
    /// 严格运行于 WukongV4TailAndClothRuntime [115]、StaffFocusStanceSystem [120] 与 WukongV4CombatVfxRuntime [125] 之后：
    /// - 严格零抢权契约：在普通待机、走跑、常规五连轻击与蓄力劈棍期间，所有骨骼覆盖权重严格为 0.0f 并直接 return（零写入 1 度旋转），
    ///   绝不与会话 C 的 V13 原生丝滑动画弧线争抢骨骼；
    /// - 全部 7 项专属动作演出（筋斗云踏云而行 / 饮酒葫芦 / 移动棍花 / 矮岩攀檐 / 立棍踞顶 / 戳棍端刺 / 切手识破反冲）均配备对称 0.12s SmoothStep 淡入淡出，
    ///   彻底消除起手与收招突跳，并根治乘云期间空中走路破功。
    /// </summary>
    [DefaultExecutionOrder(130)]
    public sealed class WukongActionPerformanceDirector : MonoBehaviour
    {
        public const float BlendFadeDuration = 0.12f;
        const string GourdPrefabPrimary = "NineHeavenV4/NpcProps/NP09_WineGourd";
        const string GourdPrefabFallback = "NineHeavenV4/Props/Talisman_XuanhuaGourd";

        public static WukongActionPerformanceDirector Instance { get; private set; }

        /// <summary>调试/门禁可观测标志：普通待机/走跑/五连轻击/蓄力劈棍期间严格保持 false 与 0.0f。</summary>
        public bool IsWritingAnyBoneThisFrame { get; private set; }
        public float ActiveOverlayWeight { get; private set; }

        TravelController travel;
        TravelCombat combat;
        StaffFocusStanceSystem stance;
        GourdBrewSystem gourdSys;
        CloudSomersaultController cloudCtrl;

        static readonly int HashAnimSpeed = Animator.StringToHash("Speed");
        static readonly int HashAnimInAir = Animator.StringToHash("InAir");
        static readonly int HashAnimCloudRide = Animator.StringToHash("CloudRide");
        static readonly int HashAnimLocoSpeedMul = Animator.StringToHash("LocoSpeedMul");
        static readonly int HashStateLocomotionBlend = Animator.StringToHash("Locomotion_Blend");
        static readonly int PropWukongHairWind = Shader.PropertyToID("_WukongHairWind");
        static readonly int PropWukongHairLag = Shader.PropertyToID("_WukongHairLag");

        Animator cachedRigAnimator;
        bool animHasSpeed;
        bool animHasInAir;
        bool animHasCloudRide;
        static readonly int RideState = Animator.StringToHash("Base Layer.CloudRide");
        bool useAuthoredCloud, ridingAuthoredPose;
        Transform rideDeck;
        bool animHasLocoSpeedMul;
        bool animHasLocomotionBlend;

        // 动态层级发现的全身骨骼引用（零轴向假设，同时完美兼容 91 骨 V4 悟空与 33 骨基线悟空）
        Transform cachedRigRoot;
        Transform hips, spine, chest, upperChest, neck, head;
        Transform shoulderL, upperArmL, foreArmL, handL;
        Transform thumb01L, thumb02L;
        Transform idx01L, idx02L, idx03L;
        Transform mid01L, mid02L, mid03L;
        Transform ring01L, ring02L, ring03L;
        Transform pnk01L, pnk02L, pnk03L;
        Transform upperArmR, foreArmR, handR;
        Transform thighL, shinL, footL;
        Transform thighR, shinR, footR;
        Transform[] hairTuftBones;
        Cloth[] cachedHeroCloths;
        float[] cachedClothBaseDamping;
        bool wasCloudWindOverriding;
        Transform staffTransform;
        Vector3 staffSpinPerpAxis = Vector3.right;
        Vector3 staffLongLocalAxis = Vector3.forward;
        Quaternion staffRestLocalRot = Quaternion.identity;
        bool hasStaffRestRot;
        bool wasSpinningStaff;
        bool wasThrustAligningStaff;
        bool wasCloudAligningStaff;
        bool wasCloudFlying;
        bool cloudPrevBoost;
        float cloudBoostKick01;
        float cloudDashPose01;
        float cloudPrevHorizSpeed01;
        float cloudAccelSmooth;
        float cloudLivingTime;
        float cloudLeadBank;
        float cloudLagBank;
        float cloudPrevBank;
        float cloudSteerRateSmooth;
        float staffSpinAccumDeg;
        float nextBoneScanAt;

        // 真实 3D 雕刻酒葫芦手持道具与葫口灵雾粒子
        GameObject heldGourdObj;
        ParticleSystem gourdMistPs;
        Material gourdMistMat;
        bool gourdSpawnAttempted;
        float gourdMistTimer;
        float lastDrinkProgress01;
        Color lastDrinkTint = new Color(0.95f, 0.78f, 0.34f, 1f);
        float lastSeeThroughRecoil01;

        // 立棍势 3D 垂直撑地雕塑金箍棒（流金螺旋铭文 Shader + 棍底熔金火星）与视觉根节点抬升状态（100% 可逆）
        GameObject pillarStaffRoot;
        GameObject pillarGroundDecalObj;
        Transform pillarShaftTf;
        Transform pillarCapTopTf;
        Transform pillarCapBotTf;
        Material pillarShaftMat;
        Material pillarGoldMat;
        Material pillarFlameShellMat;
        Material pillarScorchDecalMat;
        ParticleSystem pillarBaseSparksPs;
        ParticleSystem pillarMidEmbersPs;
        Material pillarSparksMat;
        float pillarSparkEmitTimer;
        bool pillarUsesSculptedMesh;
        Transform pillarVisualRoot;
        Vector3 pillarVisualRestLocalPos;
        bool hasPillarVisualRestPos;
        bool pillarOffsetApplied;
        float lastPillarPerchH;
        float lastPillarSpinDeg;
        Renderer[] cachedStaffRenderers;
        bool staffHiddenForPillar;

        // 统一 0.12s 平滑过渡权重（彻底消除起手/收招弹跳）
        float cloudPoseWeight;
        float spinPoseWeight;
        float vaultPoseWeight;
        float pillarPoseWeight;
        float thrustPoseWeight;
        float drinkPoseWeight;
        float seeThroughPoseWeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            travel = GetComponent<TravelController>();
            combat = GetComponent<TravelCombat>();
            stance = GetComponent<StaffFocusStanceSystem>();
            gourdSys = GetComponent<GourdBrewSystem>();
            cloudCtrl = GetComponent<CloudSomersaultController>();
        }

        void OnDisable()
        {
            RestoreStaffSpinImmediately();
            RestoreThrustStaffImmediately();
            RestoreCloudStaffImmediately();
            RestoreCloudClothWindIfNeeded();
            RestorePillarPerchImmediately();
            SetHeldGourdVisible(false);
            cloudPoseWeight = 0f;
            if (ridingAuthoredPose && cachedRigAnimator != null && cachedRigAnimator.isActiveAndEnabled && animHasCloudRide)
                cachedRigAnimator.SetBool(HashAnimCloudRide, false);
            rideDeck = null;
            ridingAuthoredPose = false;
            wasCloudFlying = false;
            cloudPrevBoost = false;
            cloudBoostKick01 = 0f;
            cloudDashPose01 = 0f;
            cloudPrevHorizSpeed01 = 0f;
            cloudAccelSmooth = 0f;
            cloudLivingTime = 0f;
            cloudLeadBank = 0f;
            cloudLagBank = 0f;
            cloudPrevBank = 0f;
            cloudSteerRateSmooth = 0f;
            spinPoseWeight = 0f;
            vaultPoseWeight = 0f;
            pillarPoseWeight = 0f;
            thrustPoseWeight = 0f;
            drinkPoseWeight = 0f;
            seeThroughPoseWeight = 0f;
            IsWritingAnyBoneThisFrame = false;
            ActiveOverlayWeight = 0f;
        }

        void OnDestroy()
        {
            RestoreStaffSpinImmediately();
            RestoreThrustStaffImmediately();
            RestoreCloudStaffImmediately();
            RestoreCloudClothWindIfNeeded();
            RestorePillarPerchImmediately();
            if (heldGourdObj != null) Destroy(heldGourdObj);
            if (gourdMistMat != null) Destroy(gourdMistMat);
            if (pillarStaffRoot != null) Destroy(pillarStaffRoot);
            if (pillarGroundDecalObj != null) Destroy(pillarGroundDecalObj);
            if (pillarShaftMat != null) Destroy(pillarShaftMat);
            if (pillarGoldMat != null) Destroy(pillarGoldMat);
            if (pillarFlameShellMat != null) Destroy(pillarFlameShellMat);
            if (pillarScorchDecalMat != null) Destroy(pillarScorchDecalMat);
            if (pillarSparksMat != null) Destroy(pillarSparksMat);
            if (Instance == this) Instance = null;
        }

        void EnsureBonesCached()
        {
            if (handL != null && handR != null && head != null
                && handL.gameObject.activeInHierarchy
                && cachedRigRoot != null && cachedRigRoot.gameObject.activeInHierarchy
                && cachedRigAnimator != null && cachedRigAnimator.isActiveAndEnabled)
                return;
            if (Time.unscaledTime < nextBoneScanAt) return;
            nextBoneScanAt = Time.unscaledTime + 0.85f;

            // 优先扫描激活的 V4 91 骨根节点，否则回退扫描整棵角色树
            Transform searchRoot = transform;
            for (int i = 0; i < transform.childCount; i++)
            {
                var ch = transform.GetChild(i);
                if (ch != null && ch.gameObject.activeInHierarchy && ch.name.IndexOf("Wukong_V4", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    searchRoot = ch;
                    break;
                }
            }

            useAuthoredCloud = false;
            cachedRigRoot = searchRoot;
            cachedRigAnimator = searchRoot.GetComponentInChildren<Animator>(false);
            animHasSpeed = animHasInAir = animHasCloudRide = animHasLocoSpeedMul = animHasLocomotionBlend = false;
            if (cachedRigAnimator != null && cachedRigAnimator.runtimeAnimatorController != null)
            {
                var animParams = cachedRigAnimator.parameters;
                for (int i = 0; i < animParams.Length; i++)
                {
                    int h = animParams[i].nameHash;
                    if (h == HashAnimSpeed) animHasSpeed = true;
                    else if (h == HashAnimInAir) animHasInAir = true;
                    else if (h == HashAnimCloudRide) animHasCloudRide = true;
                    else if (h == HashAnimLocoSpeedMul) animHasLocoSpeedMul = true;
                }
                animHasLocomotionBlend = cachedRigAnimator.HasState(0, HashStateLocomotionBlend);
                useAuthoredCloud = animHasCloudRide && searchRoot.name == "Wukong_V4_Hero_Candidate"
                    && cachedRigAnimator.HasState(0, RideState);
            }
            hips = spine = chest = upperChest = neck = head = null;
            shoulderL = handL = handR = foreArmL = foreArmR = upperArmL = upperArmR = null;
            thumb01L = thumb02L = null;
            idx01L = idx02L = idx03L = mid01L = mid02L = mid03L = null;
            ring01L = ring02L = ring03L = pnk01L = pnk02L = pnk03L = null;
            footL = footR = shinL = shinR = thighL = thighR = null;
            hairTuftBones = null;
            cachedHeroCloths = null;
            cachedClothBaseDamping = null;
            wasCloudWindOverriding = false;
            staffTransform = null;
            hasStaffRestRot = false;

            var all = searchRoot.GetComponentsInChildren<Transform>(false);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null) continue;
                string n = tr.name;

                if (hips == null && (n == "Hips" || n.EndsWith(":Hips"))) hips = tr;
                else if (spine == null && (n == "Spine" || n.EndsWith(":Spine"))) spine = tr;
                else if (chest == null && (n == "Chest" || n.EndsWith(":Spine1"))) chest = tr;
                else if (upperChest == null && (n == "UpperChest" || n.EndsWith(":Spine2"))) upperChest = tr;
                else if (neck == null && (n == "Neck" || n.EndsWith(":Neck"))) neck = tr;
                else if (head == null && (n == "Head" || n.EndsWith(":Head"))) head = tr;
                else if (handL == null && (n == "Hand_L" || n.EndsWith("LeftHand"))) handL = tr;
                else if (shoulderL == null && (n == "Shoulder_L" || n.EndsWith("LeftShoulder"))) shoulderL = tr;
                else if (thumb01L == null && n == "Thumb_01_L") thumb01L = tr;
                else if (thumb02L == null && n == "Thumb_02_L") thumb02L = tr;
                else if (idx01L == null && n == "Index_01_L") idx01L = tr;
                else if (idx02L == null && n == "Index_02_L") idx02L = tr;
                else if (idx03L == null && n == "Index_03_L") idx03L = tr;
                else if (mid01L == null && n == "Middle_01_L") mid01L = tr;
                else if (mid02L == null && n == "Middle_02_L") mid02L = tr;
                else if (mid03L == null && n == "Middle_03_L") mid03L = tr;
                else if (ring01L == null && n == "Ring_01_L") ring01L = tr;
                else if (ring02L == null && n == "Ring_02_L") ring02L = tr;
                else if (ring03L == null && n == "Ring_03_L") ring03L = tr;
                else if (pnk01L == null && n == "Pinky_01_L") pnk01L = tr;
                else if (pnk02L == null && n == "Pinky_02_L") pnk02L = tr;
                else if (pnk03L == null && n == "Pinky_03_L") pnk03L = tr;
                else if (handR == null && (n == "Hand_R" || n.EndsWith("RightHand"))) handR = tr;
                else if (footL == null && (n == "Foot_L" || n.EndsWith("LeftFoot"))) footL = tr;
                else if (footR == null && (n == "Foot_R" || n.EndsWith("RightFoot"))) footR = tr;
                else if (staffTransform == null && (n == "JinGuBang" || n.IndexOf("Jingubang", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    staffTransform = tr;
            }

            // 按父子拓扑严格推导上臂/前臂/大小腿（零骨名猜测，100% 适配任何双足骨架）
            if (handL != null)
            {
                foreArmL = handL.parent;
                upperArmL = foreArmL != null ? foreArmL.parent : null;
            }
            if (handR != null)
            {
                foreArmR = handR.parent;
                upperArmR = foreArmR != null ? foreArmR.parent : null;
            }
            if (footL != null)
            {
                shinL = footL.parent;
                thighL = shinL != null ? shinL.parent : null;
            }
            if (footR != null)
            {
                shinR = footR.parent;
                thighR = shinR != null ? shinR.parent : null;
            }

            // 缓存 6 缕头毛发簇骨骼（HairTuft_01..06）与 3 层真物理 Cloth，用于筋斗云高空强气流飘拂（LateUpdate 0-GC！）
            int tuftCount = 0;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name.StartsWith("HairTuft_", System.StringComparison.Ordinal)) tuftCount++;
            if (tuftCount > 0)
            {
                hairTuftBones = new Transform[tuftCount];
                int k = 0;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].name.StartsWith("HairTuft_", System.StringComparison.Ordinal)) hairTuftBones[k++] = all[i];
            }
            cachedHeroCloths = searchRoot.GetComponentsInChildren<Cloth>(true);
            if (cachedHeroCloths != null && cachedHeroCloths.Length > 0)
            {
                cachedClothBaseDamping = new float[cachedHeroCloths.Length];
                for (int i = 0; i < cachedHeroCloths.Length; i++)
                    cachedClothBaseDamping[i] = cachedHeroCloths[i] != null ? cachedHeroCloths[i].damping : 0.28f;
            }

            if (staffTransform != null)
            {
                staffRestLocalRot = staffTransform.localRotation;
                hasStaffRestRot = true;
                cachedStaffRenderers = staffTransform.GetComponentsInChildren<Renderer>(true);
                DetectStaffPerpendicularSpinAxis(staffTransform);
            }
            else
            {
                cachedStaffRenderers = null;
            }
        }

        void DetectStaffPerpendicularSpinAxis(Transform staffTr)
        {
            staffSpinPerpAxis = Vector3.right;
            staffLongLocalAxis = Vector3.forward;
            var mf = staffTr.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return;
            Vector3 sz = mf.sharedMesh.bounds.size;
            if (sz.z >= sz.x && sz.z >= sz.y)
            {
                staffLongLocalAxis = Vector3.forward;
                staffSpinPerpAxis = Vector3.right;
            }
            else if (sz.y >= sz.x && sz.y >= sz.z)
            {
                staffLongLocalAxis = Vector3.up;
                staffSpinPerpAxis = Vector3.forward;
            }
            else
            {
                staffLongLocalAxis = Vector3.right;
                staffSpinPerpAxis = Vector3.up;
            }
        }

        void EnsureHeldGourdCreated()
        {
            if (gourdSpawnAttempted || handL == null) return;
            gourdSpawnAttempted = true;

            GameObject prefab = Resources.Load<GameObject>(GourdPrefabPrimary)
                             ?? Resources.Load<GameObject>(GourdPrefabFallback);
            if (prefab != null)
            {
                heldGourdObj = Instantiate(prefab, handL, false);
                heldGourdObj.name = "HeroHeldWineGourd_3D";
                var cols = heldGourdObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) if (cols[i] != null) Destroy(cols[i]);
                var mbs = heldGourdObj.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < mbs.Length; i++) if (mbs[i] != null) Destroy(mbs[i]);

                var rends = heldGourdObj.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++)
                    {
                        b.Encapsulate(rends[i].bounds);
                        rends[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (maxDim > 0.02f)
                        heldGourdObj.transform.localScale *= (0.30f / maxDim);
                }
            }
            else
            {
                heldGourdObj = new GameObject("HeroHeldWineGourd_Fallback");
                heldGourdObj.transform.SetParent(handL, false);
                var belly = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(belly.GetComponent<Collider>());
                belly.transform.SetParent(heldGourdObj.transform, false);
                belly.transform.localScale = new Vector3(0.14f, 0.16f, 0.14f);
                var neckBulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(neckBulb.GetComponent<Collider>());
                neckBulb.transform.SetParent(heldGourdObj.transform, false);
                neckBulb.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                neckBulb.transform.localScale = new Vector3(0.085f, 0.10f, 0.085f);
            }

            heldGourdObj.transform.localPosition = new Vector3(0.03f, 0.06f, 0.04f);
            heldGourdObj.transform.localRotation = Quaternion.Euler(22f, 0f, -18f);

            var mistGo = new GameObject("GourdSpoutMist");
            mistGo.transform.SetParent(heldGourdObj.transform, false);
            mistGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            gourdMistPs = mistGo.AddComponent<ParticleSystem>();
            gourdMistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = gourdMistPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = -0.22f;
            var em = gourdMistPs.emission; em.enabled = false;
            var sh = gourdMistPs.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 26f;
            sh.radius = 0.03f;
            var pr = mistGo.GetComponent<ParticleSystemRenderer>();
            Shader addSh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            gourdMistMat = new Material(addSh);
            if (gourdMistMat.HasProperty("_BaseColor")) gourdMistMat.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.42f, 0.72f));
            if (gourdMistMat.HasProperty("_Color")) gourdMistMat.SetColor("_Color", new Color(1.0f, 0.86f, 0.42f, 0.72f));
            pr.sharedMaterial = gourdMistMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            heldGourdObj.SetActive(false);
        }

        void SetHeldGourdVisible(bool visible)
        {
            if (heldGourdObj != null && heldGourdObj.activeSelf != visible)
                heldGourdObj.SetActive(visible);
        }

        void RestoreStaffSpinImmediately()
        {
            if (wasSpinningStaff && staffTransform != null && hasStaffRestRot)
                staffTransform.localRotation = staffRestLocalRot;
            wasSpinningStaff = false;
            staffSpinAccumDeg = 0f;
        }

        void RestoreThrustStaffImmediately()
        {
            if (wasThrustAligningStaff && staffTransform != null && hasStaffRestRot)
                staffTransform.localRotation = staffRestLocalRot;
            wasThrustAligningStaff = false;
        }

        void RestoreCloudStaffImmediately()
        {
            if (wasCloudAligningStaff && staffTransform != null && hasStaffRestRot)
                staffTransform.localRotation = staffRestLocalRot;
            wasCloudAligningStaff = false;
        }

        void RestoreCloudClothWindIfNeeded()
        {
            if (!wasCloudWindOverriding) return;
            wasCloudWindOverriding = false;
            if (cachedHeroCloths != null && cachedClothBaseDamping != null)
            {
                int n = Mathf.Min(cachedHeroCloths.Length, cachedClothBaseDamping.Length);
                for (int i = 0; i < n; i++)
                {
                    if (cachedHeroCloths[i] != null)
                        cachedHeroCloths[i].damping = cachedClothBaseDamping[i];
                }
            }
        }

        void ApplyCloudAerodynamicClothAndHairWind(Vector3 heroFwd, Vector3 heroRight, float flyMove01, float bankDeg, float climbRatio, bool isBoost, bool isDive, float w)
        {
            // 运行于 Order 130（在 WukongV4TailAndClothRuntime [Order 115] 之后）：
            // 高空御云时接管 3 层真物理 Cloth 与多层毛发着色器风场 + HairTuft 骨骼，让猩红披风、黄袍下摆、靛蓝飘带与满头猴毛真正猎猎翻飞！
            float t = cloudLivingTime;
            float windIntensity = Mathf.Lerp(0.45f, isDive ? 1.55f : (isBoost ? 1.32f : 0.90f), flyMove01) * w;
            float gustCross = Mathf.Sin(t * 7.2f) * 0.65f + Mathf.Sin(t * 11.8f + 1.3f) * 0.35f;
            float gustUp = Mathf.Sin(t * 5.6f + 0.7f) * 0.55f + Mathf.Cos(t * 9.4f) * 0.45f;
            float carveWhip = Mathf.Clamp(bankDeg / 28f, -1.2f, 1.2f);

            if (cachedHeroCloths != null)
            {
                for (int i = 0; i < cachedHeroCloths.Length; i++)
                {
                    Cloth c = cachedHeroCloths[i];
                    if (c == null || !c.enabled) continue;
                    string cn = c.name;
                    bool isCape = cn.IndexOf("Cape", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isSash = !isCape && cn.IndexOf("Ribbon", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    c.useGravity = true;
                    if (isCape)
                    {
                        // 猩红披风：高空强迎风向后舒展翻卷 + 压弯离心甩尾
                        c.damping = 0.16f;
                        Vector3 back = -heroFwd * (5.8f + windIntensity * 12.8f);
                        Vector3 side = heroRight * (gustCross * 3.4f * windIntensity - carveWhip * 4.8f);
                        float lift = 1.4f + windIntensity * 2.4f - climbRatio * 3.2f + gustUp * 1.1f * windIntensity;
                        c.externalAcceleration = new Vector3(back.x + side.x, lift, back.z + side.z);
                        float rA = 2.6f * windIntensity;
                        c.randomAcceleration = new Vector3(rA, rA * 0.55f, rA);
                    }
                    else if (isSash)
                    {
                        // 靛蓝腰带飘带：如丝绸旗帜向后迎风飘扬，绝不僵直贴膝！
                        c.damping = 0.18f;
                        Vector3 back = -heroFwd * (4.4f + windIntensity * 10.0f);
                        Vector3 side = heroRight * (gustCross * 2.8f * windIntensity - carveWhip * 3.6f);
                        float lift = 0.5f + windIntensity * 1.8f + gustUp * 0.9f * windIntensity;
                        c.externalAcceleration = new Vector3(back.x + side.x, lift, back.z + side.z);
                        float rA = 2.2f * windIntensity;
                        c.randomAcceleration = new Vector3(rA, rA * 0.50f, rA);
                    }
                    else
                    {
                        // 四开叉黄袍下摆：迎风向后鼓荡猎猎作响，顺风清空前膝褶皱
                        c.damping = 0.21f;
                        Vector3 back = -heroFwd * (3.8f + windIntensity * 8.4f);
                        Vector3 side = heroRight * (gustCross * 2.1f * windIntensity - carveWhip * 2.6f);
                        float lift = -1.2f + windIntensity * 1.6f + gustUp * 0.7f * windIntensity;
                        c.externalAcceleration = new Vector3(back.x + side.x, lift, back.z + side.z);
                        float rA = 1.8f * windIntensity;
                        c.randomAcceleration = new Vector3(rA, rA * 0.45f, rA);
                    }
                }
                wasCloudWindOverriding = true;
            }

            // 实时驱动多层 Hair Cards 着色器高空顺风流线 + 湍流微颤（严格沿 -heroFwd 逆风吹拂！）
            Vector3 hairWindDir = (-heroFwd + heroRight * (gustCross * 0.24f - carveWhip * 0.20f) + Vector3.up * (0.18f + gustUp * 0.08f));
            if (hairWindDir.sqrMagnitude > 1e-4f) hairWindDir.Normalize();
            float hairGust = 1.9f + windIntensity * 3.6f + Mathf.Sin(t * 9.8f) * 0.70f * windIntensity;
            Vector3 hairLag = -heroFwd * (0.022f + windIntensity * 0.044f)
                            + Vector3.up * (0.008f * windIntensity)
                            + heroRight * ((gustCross * 0.011f - carveWhip * 0.010f) * windIntensity);
            Shader.SetGlobalVector(PropWukongHairWind, new Vector4(hairWindDir.x, hairWindDir.y, hairWindDir.z, hairGust));
            Shader.SetGlobalVector(PropWukongHairLag, new Vector4(hairLag.x, hairLag.y, hairLag.z, 0f));

            // 同步驱动 6 缕头毛发簇骨骼（HairTuft_01..06）高频迎风飘动
            if (hairTuftBones != null)
            {
                for (int i = 0; i < hairTuftBones.Length; i++)
                {
                    Transform tb = hairTuftBones[i];
                    if (tb == null) continue;
                    float ph = t * (8.5f + i * 0.9f) + i * 1.35f;
                    float backSweep = (5.5f + windIntensity * 9.5f) + Mathf.Sin(ph) * (3.2f * windIntensity);
                    float sideWhip = Mathf.Cos(ph * 1.25f) * (3.8f * windIntensity) - carveWhip * 5.0f;
                    ApplyWorldAxisAdditive(tb, heroRight, -backSweep, w);
                    ApplyWorldAxisAdditive(tb, Vector3.up, sideWhip, w);
                }
            }
        }

        void SuppressMidAirWalkAnimator(CloudFlightState flightState, bool justTookOff)
        {
            if (cachedRigAnimator == null || !cachedRigAnimator.isActiveAndEnabled || cachedRigAnimator.runtimeAnimatorController == null)
                return;

            // 严格运行于 Order 130（在 WukongV4RuntimeAdapter [Order 15] 之后），强制清零飞行中的 Speed/步频，
            // 彻底杜绝高空位移差分导致的空中跑步/走路循环！
            bool isSlam = flightState == CloudFlightState.CloudSlamLanding;
            if (animHasSpeed) cachedRigAnimator.SetFloat(HashAnimSpeed, 0f);
            if (animHasLocoSpeedMul) cachedRigAnimator.SetFloat(HashAnimLocoSpeedMul, 1f);
            if (animHasInAir) cachedRigAnimator.SetBool(HashAnimInAir, isSlam);
            // The grounded G skill and persistent C ride share a clip, not a state or action trigger.
            // Leave the legacy procedural path intact on controllers without the V4 ride state.
            if (useAuthoredCloud && !isSlam)
            {
                cachedRigAnimator.SetBool(HashAnimCloudRide, true);
                if (justTookOff || !ridingAuthoredPose)
                {
                    cachedRigAnimator.CrossFadeInFixedTime(RideState, 0.16f, 0, 0f);
                    var rig = cloudCtrl.GetComponentInChildren<Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig>();
                    rideDeck = rig != null ? rig.transform : null;
                }
                ridingAuthoredPose = true;
                return;
            }
            ridingAuthoredPose = false;
            if (animHasCloudRide) cachedRigAnimator.SetBool(HashAnimCloudRide, false);

            if (justTookOff && animHasLocomotionBlend)
                cachedRigAnimator.CrossFadeInFixedTime(HashStateLocomotionBlend, 0.08f, 0, 0f);
        }

        void PoseSlamArms(Vector3 heroFwd, Vector3 heroRight, float w)
        {
            Vector3 headRef = head != null ? head.position : (transform.position + Vector3.up * 1.58f);
            if (upperArmR != null && foreArmR != null && handR != null)
            {
                Vector3 upR = headRef + Vector3.up * 0.34f + heroRight * 0.18f - heroFwd * 0.06f;
                SolveTwoBoneIK(upperArmR, foreArmR, handR, upR, headRef + heroRight * 0.75f + heroFwd * 0.25f, w * 0.90f);
            }
            if (upperArmL != null && foreArmL != null && handL != null)
            {
                Vector3 upL = headRef + Vector3.up * 0.30f - heroRight * 0.12f + heroFwd * 0.06f;
                SolveTwoBoneIK(upperArmL, foreArmL, handL, upL, headRef - heroRight * 0.75f + heroFwd * 0.25f, w * 0.85f);
            }
        }

        void RestorePillarPerchImmediately()
        {
            if (pillarOffsetApplied && pillarVisualRoot != null && hasPillarVisualRestPos)
                pillarVisualRoot.localPosition = pillarVisualRestLocalPos;
            pillarOffsetApplied = false;
            SetHandheldStaffVisible(true);
            if (pillarStaffRoot != null && pillarStaffRoot.activeSelf)
                pillarStaffRoot.SetActive(false);
            if (pillarGroundDecalObj != null && pillarGroundDecalObj.activeSelf)
                pillarGroundDecalObj.SetActive(false);
        }

        void SetHandheldStaffVisible(bool visible)
        {
            bool shouldHide = !visible;
            if (staffHiddenForPillar == shouldHide) return;
            staffHiddenForPillar = shouldHide;
            if (cachedStaffRenderers == null) return;
            for (int i = 0; i < cachedStaffRenderers.Length; i++)
            {
                if (cachedStaffRenderers[i] != null)
                    cachedStaffRenderers[i].enabled = visible;
            }
        }

        void EnsurePillarSupportStaffCreated()
        {
            if (pillarStaffRoot != null) return;
            pillarStaffRoot = new GameObject("PillarStanceSupportStaff_3D");
            pillarStaffRoot.transform.SetParent(transform, false);

            // 优先使用 3A 雕塑级金箍棒网格 + 流金螺旋铭文 Shader（1:1 对齐黑神话立棍势 ref_pili 燃烧铭文棍！）
            pillarShaftMat = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.CreateRuyiStaffGlowMaterial();
            if (pillarShaftMat != null)
            {
                pillarUsesSculptedMesh = true;
                var sculptedGo = new GameObject("SculptedRuyiPillarStaff");
                sculptedGo.transform.SetParent(pillarStaffRoot.transform, false);
                var mf = sculptedGo.AddComponent<MeshFilter>();
                Mesh staffMesh = Zaomeng.Systems.VFX3A.Vfx3AMeshFactory.GetSculptedRuyiStaffMesh();
                mf.sharedMesh = staffMesh;
                var mr = sculptedGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pillarShaftMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                pillarShaftTf = sculptedGo.transform;

                // V8 连续 360° 贴面环绕流体火鞘（无缝包裹前/侧/背面，零低分火片拼接块，零暗色中缝！）
                pillarFlameShellMat = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.CreateRuyiFlameShellMaterial();
                if (pillarFlameShellMat != null)
                {
                    var flameGo = new GameObject("PillarExternalFlameShell");
                    flameGo.transform.SetParent(sculptedGo.transform, false);
                    flameGo.transform.localPosition = Vector3.zero;
                    flameGo.transform.localScale = new Vector3(1.14f, 1.0f, 1.14f);
                    flameGo.AddComponent<MeshFilter>().sharedMesh = staffMesh;
                    var fmr = flameGo.AddComponent<MeshRenderer>();
                    fmr.sharedMaterial = pillarFlameShellMat;
                    fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    fmr.receiveShadows = false;
                }
            }
            else
            {
                pillarUsesSculptedMesh = false;
                Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                pillarShaftMat = new Material(litSh);
                if (pillarShaftMat.HasProperty("_BaseColor")) pillarShaftMat.SetColor("_BaseColor", new Color(0.24f, 0.05f, 0.035f, 1f));
                if (pillarShaftMat.HasProperty("_Metallic")) pillarShaftMat.SetFloat("_Metallic", 0.55f);
                if (pillarShaftMat.HasProperty("_Smoothness")) pillarShaftMat.SetFloat("_Smoothness", 0.68f);

                pillarGoldMat = new Material(litSh);
                if (pillarGoldMat.HasProperty("_BaseColor")) pillarGoldMat.SetColor("_BaseColor", new Color(0.95f, 0.74f, 0.24f, 1f));
                if (pillarGoldMat.HasProperty("_Metallic")) pillarGoldMat.SetFloat("_Metallic", 0.90f);
                if (pillarGoldMat.HasProperty("_Smoothness")) pillarGoldMat.SetFloat("_Smoothness", 0.84f);
                if (pillarGoldMat.HasProperty("_EmissionColor"))
                {
                    pillarGoldMat.EnableKeyword("_EMISSION");
                    pillarGoldMat.SetColor("_EmissionColor", new Color(0.92f, 0.58f, 0.14f, 1f));
                }

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shaft.name = "Shaft";
                Destroy(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(pillarStaffRoot.transform, false);
                var smr = shaft.GetComponent<Renderer>();
                if (smr != null) { smr.sharedMaterial = pillarShaftMat; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                pillarShaftTf = shaft.transform;

                var capTop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                capTop.name = "GoldCapTop";
                Destroy(capTop.GetComponent<Collider>());
                capTop.transform.SetParent(pillarStaffRoot.transform, false);
                var tmr = capTop.GetComponent<Renderer>();
                if (tmr != null) { tmr.sharedMaterial = pillarGoldMat; tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                pillarCapTopTf = capTop.transform;

                var capBot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                capBot.name = "GoldCapBot";
                Destroy(capBot.GetComponent<Collider>());
                capBot.transform.SetParent(pillarStaffRoot.transform, false);
                var bmr = capBot.GetComponent<Renderer>();
                if (bmr != null) { bmr.sharedMaterial = pillarGoldMat; bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                pillarCapBotTf = capBot.transform;
            }

            // 棍尖插地处迸发的熔金星火与气尘粒子（复刻 ref_pili 第 7/11 帧立棍触地金火！）
            var spGo = new GameObject("PillarBaseMoltenSparks");
            spGo.transform.SetParent(pillarStaffRoot.transform, false);
            spGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            pillarBaseSparksPs = spGo.AddComponent<ParticleSystem>();
            pillarBaseSparksPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = pillarBaseSparksPs.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.duration = 0.55f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.058f);
            sm.gravityModifier = 0.65f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.52f, 0.96f),
                new Color(1.00f, 0.52f, 0.12f, 0.85f));
            var sem = pillarBaseSparksPs.emission; sem.enabled = false;
            var ssh = pillarBaseSparksPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 54f;
            ssh.radius = 0.09f;
            var snoise = pillarBaseSparksPs.noise;
            snoise.enabled = true;
            snoise.strength = 0.85f;
            snoise.frequency = 1.85f;
            snoise.scrollSpeed = 1.1f;
            var scol = pillarBaseSparksPs.colorOverLifetime; scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.74f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.50f, 0.10f), 0.55f),
                    new GradientColorKey(new Color(0.62f, 0.12f, 0.02f), 1.00f)
                },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            var spr = spGo.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Stretch;
            spr.lengthScale = 2.2f;
            spr.velocityScale = 0.055f;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;
            pillarSparksMat = new Material(addSh);
            Texture2D sparkTex = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.GetOrBuildCloudStreakTexture();
            if (sparkTex != null)
            {
                pillarSparksMat.mainTexture = sparkTex;
                if (pillarSparksMat.HasProperty("_BaseMap")) pillarSparksMat.SetTexture("_BaseMap", sparkTex);
            }
            Vfx.ApplyColor(pillarSparksMat, new Color(1.0f, 0.88f, 0.44f, 0.95f));
            pillarSparksMat.renderQueue = 3012;
            spr.sharedMaterial = pillarSparksMat;
            spr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // V12: 沿棒身全段螺旋飘升的稀落热余烬微星（与棍底迸射火星共享解析高斯贴图，零额外材质）
            var midEmGo = new GameObject("PillarMidRisingEmbers");
            midEmGo.transform.SetParent(pillarStaffRoot.transform, false);
            midEmGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            pillarMidEmbersPs = midEmGo.AddComponent<ParticleSystem>();
            pillarMidEmbersPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var mem = pillarMidEmbersPs.main;
            mem.loop = false;
            mem.playOnAwake = false;
            mem.duration = 0.85f;
            mem.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            mem.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.95f);
            mem.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.036f);
            mem.gravityModifier = -0.32f;
            mem.simulationSpace = ParticleSystemSimulationSpace.World;
            mem.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.54f, 0.92f),
                new Color(1.00f, 0.44f, 0.08f, 0.78f));
            var meEm = pillarMidEmbersPs.emission; meEm.enabled = false;
            var meSh = pillarMidEmbersPs.shape;
            meSh.shapeType = ParticleSystemShapeType.Box;
            meSh.scale = new Vector3(0.24f, 1.85f, 0.24f);
            var meNoise = pillarMidEmbersPs.noise;
            meNoise.enabled = true;
            meNoise.strength = 0.65f;
            meNoise.frequency = 1.65f;
            meNoise.scrollSpeed = 0.95f;
            var meCol = pillarMidEmbersPs.colorOverLifetime; meCol.enabled = true;
            meCol.color = sgrad;
            var mePr = midEmGo.GetComponent<ParticleSystemRenderer>();
            mePr.renderMode = ParticleSystemRenderMode.Stretch;
            mePr.lengthScale = 1.8f;
            mePr.velocityScale = 0.045f;
            mePr.sharedMaterial = pillarSparksMat;
            mePr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // V13 FIX (Bug #7): Mount centered molten crater decal directly on NON-TILTING player ground transform (ZERO ±2.2° floor clipping, ZERO 3 rev/s spin!)
            pillarGroundDecalObj = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.CreatePillarBaseScorchDecal(transform, out pillarScorchDecalMat);
            if (pillarGroundDecalObj != null) pillarGroundDecalObj.SetActive(false);

            pillarStaffRoot.SetActive(false);
        }

        Vector3 GetHeroForward()
        {
            Vector3 f = (travel != null && travel.visualPivot != null)
                ? Quaternion.Euler(0f, -travel.modelYawOffset, 0f) * travel.visualPivot.forward
                : transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        }

        void LateUpdate()
        {
            if (Time.timeScale <= 0.001f)
            {
                IsWritingAnyBoneThisFrame = false;
                return;
            }

            if (stance == null) stance = StaffFocusStanceSystem.Instance ?? GetComponent<StaffFocusStanceSystem>();
            if (gourdSys == null) gourdSys = GourdBrewSystem.Instance ?? GetComponent<GourdBrewSystem>();
            if (travel == null) travel = GetComponent<TravelController>();
            if (combat == null) combat = GetComponent<TravelCombat>();
            if (cloudCtrl == null) cloudCtrl = CloudSomersaultController.Instance ?? GetComponent<CloudSomersaultController>();

            float dt = Time.deltaTime;
            float fadeStep = dt / BlendFadeDuration; // 对称 0.12s 淡入淡出步进

            // ---- 判定 7 项专属动作演出是否处于需求状态（地面待机/走跑/五连轻击/蓄力劈棍全为 false！）----
            bool cloudFlying = cloudCtrl != null && cloudCtrl.IsFlying && cloudCtrl.gameObject == gameObject;
            bool vaulting = !cloudFlying && travel != null && travel.IsVaulting;
            float perchH = (!cloudFlying && stance != null) ? stance.PillarPerchHeight : 0f;
            bool pillarActive = !cloudFlying && !vaulting && perchH > 0.03f;
            bool spinning = !cloudFlying && !vaulting && !pillarActive && stance != null && stance.IsStaffSpinning;
            bool thrustActive = !cloudFlying && !vaulting && !pillarActive && !spinning && stance != null && (stance.IsThrustCharging || stance.ThrustLunge01 > 0.01f);
            bool drinking = !cloudFlying && !vaulting && !pillarActive && !spinning && !thrustActive && gourdSys != null && gourdSys.IsDrinking;
            bool seeThroughActive = !cloudFlying && !vaulting && !pillarActive && !spinning && !thrustActive && !drinking && stance != null && stance.SeeThroughRecoil01 > 0.01f;

            // ---- 同步推进全部 7 组平滑权重（0.12s SmoothStep 包络，杜绝切入/收招突跳）----
            if (!cloudFlying && wasCloudFlying)
            {
                if (ridingAuthoredPose && cachedRigAnimator != null && cachedRigAnimator.isActiveAndEnabled && animHasCloudRide)
                    cachedRigAnimator.SetBool(HashAnimCloudRide, false);
                if (wasCloudWindOverriding) RestoreCloudClothWindIfNeeded();
                if (ridingAuthoredPose) cloudPoseWeight = 0f; // Animator owns the 0.15 s ride exit.
                ridingAuthoredPose = false;
                rideDeck = null;
            }
            cloudPoseWeight = Mathf.MoveTowards(cloudPoseWeight, cloudFlying ? 1f : 0f, fadeStep);
            vaultPoseWeight = Mathf.MoveTowards(vaultPoseWeight, vaulting ? 1f : 0f, fadeStep);
            pillarPoseWeight = Mathf.MoveTowards(pillarPoseWeight, pillarActive ? 1f : 0f, fadeStep);
            spinPoseWeight = Mathf.MoveTowards(spinPoseWeight, spinning ? 1f : 0f, fadeStep);
            thrustPoseWeight = Mathf.MoveTowards(thrustPoseWeight, thrustActive ? 1f : 0f, fadeStep);
            drinkPoseWeight = Mathf.MoveTowards(drinkPoseWeight, drinking ? 1f : 0f, fadeStep);
            seeThroughPoseWeight = Mathf.MoveTowards(seeThroughPoseWeight, seeThroughActive ? 1f : 0f, fadeStep);

            float maxWeight = Mathf.Max(
                cloudPoseWeight,
                Mathf.Max(
                    Mathf.Max(vaultPoseWeight, pillarPoseWeight),
                    Mathf.Max(Mathf.Max(spinPoseWeight, thrustPoseWeight), Mathf.Max(drinkPoseWeight, seeThroughPoseWeight))));

            // ---- 铁律：常规地面待机、走跑、五连轻击、蓄力劈棍期间严格 0.0f 权重直接 return（绝对零骨骼写入！）----
            if (!cloudFlying && !vaulting && !pillarActive && !spinning && !thrustActive && !drinking && !seeThroughActive && maxWeight <= 0.0001f)
            {
                wasCloudFlying = false;
                cloudPrevBoost = false;
                cloudBoostKick01 = 0f;
                cloudDashPose01 = 0f;
                cloudPrevHorizSpeed01 = 0f;
                cloudAccelSmooth = 0f;
                if (wasSpinningStaff) RestoreStaffSpinImmediately();
                if (wasThrustAligningStaff) RestoreThrustStaffImmediately();
                if (wasCloudAligningStaff) RestoreCloudStaffImmediately();
                if (pillarOffsetApplied || staffHiddenForPillar) RestorePillarPerchImmediately();
                SetHeldGourdVisible(false);
                IsWritingAnyBoneThisFrame = false;
                ActiveOverlayWeight = 0f;
                return;
            }

            EnsureBonesCached();

            // 乘云首帧与全程强制压制空中走路参数（紧跟 WukongV4RuntimeAdapter 之后生效）
            if (cloudFlying)
                SuppressMidAirWalkAnimator(cloudCtrl.State, !wasCloudFlying);
            wasCloudFlying = cloudFlying;

            if (head == null && chest == null && handL == null && handR == null)
            {
                IsWritingAnyBoneThisFrame = false;
                ActiveOverlayWeight = 0f;
                return;
            }

            Vector3 heroFwd = cloudFlying ? new Vector3(transform.forward.x, 0f, transform.forward.z).normalized : GetHeroForward();
            if (heroFwd.sqrMagnitude < 0.01f) heroFwd = GetHeroForward();
            Vector3 heroRight = Vector3.Cross(Vector3.up, heroFwd).normalized;
            bool wroteAny = false;

            // 0. 筋斗云「踏云而行」全身 91 骨活体御风冲浪姿态（双足云浪缓震 + 悬停换重心张望 + 破风气动微摆 + 疾驰蹬云爆发 + 360° 筋斗翻）
            if (cloudPoseWeight > 0.001f && cloudCtrl != null)
            {
                ApplyCloudSurfingChoreography(heroFwd, heroRight, Smooth01(cloudPoseWeight), dt);
                wroteAny = true;
            }
            else
            {
                if (wasCloudAligningStaff) RestoreCloudStaffImmediately();
                if (wasCloudWindOverriding) RestoreCloudClothWindIfNeeded();
            }

            // 1. 矮岩攀檐翻越（优先级最高：双掌撑檐 + 提膝蹬跃，0.12s 平滑进出）
            if (vaultPoseWeight > 0.001f)
            {
                ApplyLedgeVaultChoreography(heroFwd, heroRight, Smooth01(vaultPoseWeight));
                wroteAny = true;
            }

            // 1.5 立棍势撑杆凌空踞顶 / 风云转（0.12s 平滑进出）
            if (pillarActive)
            {
                lastPillarPerchH = perchH;
                lastPillarSpinDeg = stance != null ? stance.PillarSpinAngleDeg : 0f;
            }
            if (pillarPoseWeight > 0.001f && lastPillarPerchH > 0.02f)
            {
                ApplyPillarPerchChoreography(heroFwd, heroRight, lastPillarPerchH, lastPillarSpinDeg, Smooth01(pillarPoseWeight));
                wroteAny = true;
            }
            else if (pillarOffsetApplied || staffHiddenForPillar)
            {
                RestorePillarPerchImmediately();
            }

            // 2. 移动棍花（双臂武术护胸架势 + 真实 3D 金箍棒 1,680°/s 高速风车旋棍，0.12s 平滑进出）
            if (spinPoseWeight > 0.001f)
            {
                ApplyStaffSpinChoreography(heroFwd, heroRight, Smooth01(spinPoseWeight), spinning, dt);
                wroteAny = true;
            }
            else if (wasSpinningStaff)
            {
                RestoreStaffSpinImmediately();
            }

            // 2.5 戳棍势马步端棍蓄势 / 凤穿花破空长戳（0.12s 平滑进出）
            if (thrustPoseWeight > 0.001f)
            {
                ApplyThrustLanceChoreography(heroFwd, heroRight, stance != null ? stance.ThrustLunge01 : 0f, Smooth01(thrustPoseWeight));
                wroteAny = true;
            }
            else if (wasThrustAligningStaff)
            {
                RestoreThrustStaffImmediately();
            }

            // 3. 饮酒葫芦（真 3D 葫芦左手举至嘴边 + 仰首痛饮 + 葫口金雾，0.12s 平滑进出）
            if (drinking)
            {
                lastDrinkProgress01 = gourdSys.DrinkProgress01;
                lastDrinkTint = gourdSys.ActiveDrinkTint;
            }
            if (drinkPoseWeight > 0.001f)
            {
                ApplyGourdDrinkingChoreography(heroFwd, heroRight, lastDrinkProgress01, lastDrinkTint, Smooth01(drinkPoseWeight), dt);
                wroteAny = true;
            }
            else
            {
                SetHeldGourdVisible(false);
            }

            // 4. 切手识破「破棍式 / 斩棍式 / 退寸」震冲肩背反劈微动（0.12s 平滑进出）
            if (seeThroughActive)
                lastSeeThroughRecoil01 = stance.SeeThroughRecoil01;
            if (seeThroughPoseWeight > 0.001f)
            {
                ApplySeeThroughClashImpulse(heroFwd, heroRight, lastSeeThroughRecoil01, Smooth01(seeThroughPoseWeight));
                wroteAny = true;
            }

            IsWritingAnyBoneThisFrame = wroteAny;
            ActiveOverlayWeight = wroteAny ? Smooth01(maxWeight) : 0f;
        }

        // =========================================================================
        // 演出 0：筋斗云「踏云而行」91 骨活体御风冲浪姿态（双足云浪缓震 + 悬停张望换重心 + 破风微摆 + 疾驰蹬云爆发 + 360° 筋斗翻）
        // =========================================================================
        void PlantRideAnkle(Transform thigh, Transform shin, Transform ankle, Vector3 local, float side, float w)
        {
            if (!thigh || !shin || !ankle) return;
            Quaternion rotation = rideDeck.rotation * Quaternion.Inverse(transform.rotation) * ankle.rotation;
            Vector3 pole = thigh.position + rideDeck.forward * 0.82f + rideDeck.right * (0.22f * side);
            SolveTwoBoneIK(thigh, shin, ankle, rideDeck.TransformPoint(local), pole, w);
            ankle.rotation = Quaternion.Slerp(ankle.rotation, rotation, w);
        }

        void ApplyCloudSurfingChoreography(Vector3 heroFwd, Vector3 heroRight, float w, float dt)
        {
            CloudFlightState fState = cloudCtrl.State;
            bool isSummon = fState == CloudFlightState.SummonCloud;
            bool isSlam = fState == CloudFlightState.CloudSlamLanding;
            bool isBoost = fState == CloudFlightState.CloudBoost;
            bool isDive = fState == CloudFlightState.CloudDive;

            float speed01 = cloudCtrl.HorizontalSpeed01;
            float climbRatio = Mathf.Clamp(cloudCtrl.VerticalSpeed / 12f, -1f, 1f);
            float bankDeg = cloudCtrl.CurrentBank;
            float hoverBob = cloudCtrl.CurrentHoverBob;

            float safeDt = Mathf.Max(dt, 0.0001f);
            cloudLivingTime += dt;
            if (isBoost && !cloudPrevBoost)
                cloudBoostKick01 = 1f;
            else
                cloudBoostKick01 = Mathf.MoveTowards(cloudBoostKick01, 0f, dt * 1.90f);
            cloudPrevBoost = isBoost;

            float rawAccel = Mathf.Clamp((speed01 - cloudPrevHorizSpeed01) / safeDt, -3.5f, 3.5f);
            cloudAccelSmooth = Mathf.Lerp(cloudAccelSmooth, rawAccel, Mathf.Clamp01(dt * 6.5f));
            cloudPrevHorizSpeed01 = speed01;
            cloudLeadBank = Mathf.Lerp(cloudLeadBank, bankDeg, Mathf.Clamp01(dt * 11.5f));
            cloudLagBank = Mathf.Lerp(cloudLagBank, bankDeg, Mathf.Clamp01(dt * 4.8f));
            float rawSteerRate = Mathf.Clamp((bankDeg - cloudPrevBank) / safeDt / 120f, -1f, 1f);
            cloudSteerRateSmooth = Mathf.Lerp(cloudSteerRateSmooth, rawSteerRate, Mathf.Clamp01(dt * 8.0f));
            cloudPrevBank = bankDeg;

            // 1. 召唤瞬间 360° 灵猴凌空筋斗翻（围绕腰胯质心翻滚 + 收膝抱团，零万向锁！）
            if (isSummon)
            {
                float flipDeg = cloudCtrl.SummonFlipAngle;
                float tuck = Mathf.Sin(Mathf.Clamp01(flipDeg / 360f) * Mathf.PI);
                if (hips != null)
                {
                    hips.position += Vector3.up * (0.14f * tuck * w);
                    ApplyWorldAxisAdditive(hips, heroRight, flipDeg, w);
                }
                ApplyWorldAxisAdditive(spine, heroRight, 26f * tuck, w);
                ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, heroRight, 20f * tuck, w);
                ApplyWorldAxisAdditive(head, heroRight, 14f * tuck, w);
                var turn = Quaternion.AngleAxis(flipDeg * w, heroRight);
                if (thighL != null && shinL != null && footL != null)
                {
                    float legL = Vector3.Distance(thighL.position, shinL.position) + Vector3.Distance(shinL.position, footL.position);
                    Vector3 tuckL = thighL.position + (turn * heroFwd) * (legL * 0.28f) - (turn * Vector3.up) * (legL * 0.56f) - heroRight * 0.08f;
                    Vector3 poleL = thighL.position + (turn * heroFwd) * 0.85f - heroRight * 0.25f;
                    SolveTwoBoneIK(thighL, shinL, footL, tuckL, poleL, w * 0.92f * tuck);
                }
                if (thighR != null && shinR != null && footR != null)
                {
                    float legR = Vector3.Distance(thighR.position, shinR.position) + Vector3.Distance(shinR.position, footR.position);
                    Vector3 tuckR = thighR.position + (turn * heroFwd) * (legR * 0.22f) - (turn * Vector3.up) * (legR * 0.58f) + heroRight * 0.08f;
                    Vector3 poleR = thighR.position + (turn * heroFwd) * 0.85f + heroRight * 0.25f;
                    SolveTwoBoneIK(thighR, shinR, footR, tuckR, poleR, w * 0.92f * tuck);
                }
                RestoreCloudStaffImmediately();
                return;
            }

            // 2. 落云震地：高举金箍棒蓄力直坠
            if (isSlam)
            {
                w *= cloudCtrl.SlamPoseWeight;
                if (hips != null)
                {
                    hips.position -= Vector3.up * (0.08f * w);
                    ApplyWorldAxisAdditive(hips, heroRight, 16f, w);
                }
                ApplyWorldAxisAdditive(spine, heroRight, 14f, w);
                ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, heroRight, 12f, w);
                ApplyWorldAxisAdditive(head, heroRight, -24f, w);

                if (thighL != null && shinL != null && footL != null)
                {
                    float legL = Vector3.Distance(thighL.position, shinL.position) + Vector3.Distance(shinL.position, footL.position);
                    Vector3 fL = thighL.position + heroFwd * (legL * 0.28f) - Vector3.up * (legL * 0.68f) - heroRight * 0.14f;
                    SolveTwoBoneIK(thighL, shinL, footL, fL, thighL.position + heroFwd * 0.90f - heroRight * 0.30f, w * 0.92f);
                }
                if (thighR != null && shinR != null && footR != null)
                {
                    float legR = Vector3.Distance(thighR.position, shinR.position) + Vector3.Distance(shinR.position, footR.position);
                    Vector3 fR = thighR.position - heroFwd * (legR * 0.22f) - Vector3.up * (legR * 0.82f) + heroRight * 0.16f;
                    SolveTwoBoneIK(thighR, shinR, footR, fR, thighR.position + heroFwd * 0.75f + heroRight * 0.35f, w * 0.92f);
                }
                PoseSlamArms(heroFwd, heroRight, w);
                return;
            }

            // 3. V29「活体弹性御云 · 零摇头晃脑」（自然放松的 3A 动作物理层次：
            //    - 弹性踩云缓震：多谐波高空气流浮涌由双膝与骨盆柔顺吸震（±2.2cm），双靴 2-Bone IK 纹丝不动锁实云面；
            //    - 头部稳如云台：颈头 100% 逆向补偿躯干呼吸与起伏，直线零摇头晃脑，转弯由视线/头部先导（cloudLeadBank）→ 胯膝压重心 → 胸肩左臂滞后 0.10s 顺势跟进（cloudLagBank）；
            //    - 自然 S 弧度前趴（巡航 30° / 疾驰 38° / 俯冲 46°）+ 左肩放松下沉 + 左臂前侧跑步屈肘零穿红飘巾 + 自然半握拳手指；
            //    - 右臂/右手腕/金箍棒严格保持 0.0f 零覆写，顺势向后斜拖破风！）
            RestoreCloudStaffImmediately();

            float t = cloudLivingTime;
            float targetDash = (isBoost || isDive) ? 1f : Smooth01(Mathf.Clamp01((speed01 - 0.45f) / 0.38f));
            cloudDashPose01 = Mathf.MoveTowards(cloudDashPose01, targetDash, dt * 4.2f);
            float dashT = Smooth01(cloudDashPose01);
            float flyMove01 = Mathf.Max(Smooth01(speed01), dashT);

            // 归一化压弯量：即时重心（carve01）与滞后惯性（carveLag），自然形成自下而上的转弯波形传导！
            float carve01 = Mathf.Clamp(bankDeg / 28f, -1.15f, 1.15f);
            float carveLag = Mathf.Clamp(cloudLagBank / 28f, -1.15f, 1.15f);
            float absCarve = Mathf.Abs(carve01);
            if (ridingAuthoredPose && rideDeck != null)
            {
                // The V4 cycle ALREADY crouches by 15 cm, leads with the left leg and leans ~25 degrees.
                // Keep the authored staff grip. Layer steering, free-arm balance and suspension.
                float push = Mathf.Clamp(-5f + 8f * flyMove01 + 7f * dashT - 6f * climbRatio
                    + cloudBoostKick01 * 3f + cloudAccelSmooth * 0.8f, -10f, 16f);
                float lean = cloudLagBank * 0.52f;
                float cushion = cloudCtrl.CatchCompression;
                push += 6f * cushion;
                if (hips != null)
                {
                    hips.position += w * (Vector3.up * (hoverBob * 0.35f - 0.14f * cushion - 0.018f - 0.043f * dashT - 0.028f * absCarve - 0.016f * cloudBoostKick01)
                        + heroFwd * (0.035f * flyMove01) - heroRight * (0.078f * carve01));
                    ApplyWorldAxisAdditive(hips, heroFwd, lean * 0.35f, w);
                    ApplyWorldAxisAdditive(hips, heroRight, push * 0.36f, w);
                }
                ApplyWorldAxisAdditive(spine, heroRight, push * 0.64f, w);
                ApplyWorldAxisAdditive(spine, heroFwd, lean * 0.65f, w);
                ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, Vector3.up, -cloudLagBank * 0.24f, w);
                ApplyWorldAxisAdditive(neck, heroRight, -push * 0.55f, w);
                ApplyWorldAxisAdditive(head, heroFwd, -lean * 0.62f, w);
                ApplyWorldAxisAdditive(head, Vector3.up, -cloudLeadBank * 0.40f, w);
                // Open the free arm to counterweight the staff and lead the turn.
                if (upperArmL && foreArmL && handL)
                {
                    float span = Vector3.Distance(upperArmL.position, foreArmL.position)
                               + Vector3.Distance(foreArmL.position, handL.position);
                    Vector3 reach = -heroRight * (0.55f + 0.12f * carve01)
                                  + heroFwd * (0.30f + 0.19f * dashT)
                                  - Vector3.up * (0.54f - 0.13f * absCarve);
                    SolveTwoBoneIK(upperArmL, foreArmL, handL, upperArmL.position + span * reach,
                        upperArmL.position - heroRight * 0.65f - heroFwd * 0.45f, w * 0.88f);
                }
                if (cloudCtrl.SlamPoseWeight > 0f)
                    PoseSlamArms(heroFwd, heroRight, w * cloudCtrl.SlamPoseWeight);
                // Use the rendered deck's exact pitch, roll and bob, never the previous animated foot height.
                PlantRideAnkle(thighL, shinL, footL, Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig.LeftBoot, -1f, w);
                PlantRideAnkle(thighR, shinR, footR, Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig.RightBoot,  1f, w);
                ApplyCloudAerodynamicClothAndHairWind(heroFwd, heroRight, flyMove01, bankDeg, climbRatio, isBoost, isDive, w);
                return;
            }

            // 非机械多谐波高空气流浮涌（用于双膝弹性吸震与胸肩微迟滞跟随，头部 100% 云台稳锁绝不摇头晃脑！）
            float swell = 0.56f * Mathf.Sin(t * 2.05f) + 0.28f * Mathf.Sin(t * 3.55f + 1.15f) + 0.16f * Mathf.Sin(t * 5.10f + 2.35f);
            float tLag = t - 0.24f;
            float swellLag = 0.56f * Mathf.Sin(tLag * 2.05f) + 0.28f * Mathf.Sin(tLag * 3.55f + 1.15f) + 0.16f * Mathf.Sin(tLag * 5.10f + 2.35f);
            float kneeShock = Mathf.Clamp01(cloudBoostKick01 * 0.85f + Mathf.Max(0f, -climbRatio) * 0.25f);

            // 0. V32 刚性云板双靴焊死锚点（严格绑定在 transform 刚性局部坐标系与云板同一平面，彻底消除待机动画脚部漂移打滑与大弯拉直跷脚！）
            bool hasFootL = thighL != null && shinL != null && footL != null;
            bool hasFootR = thighR != null && shinR != null && footR != null;
            float baseAnkleY = (hasFootL && hasFootR)
                ? Mathf.Min(footL.position.y, footR.position.y)
                : (transform.position.y + 0.09f);
            float syncedDeckBob = hoverBob * 0.35f;
            Vector3 deckCenter = new Vector3(transform.position.x, baseAnkleY + syncedDeckBob, transform.position.z);
            float deckRollDeg = bankDeg * 0.34f;
            Quaternion deckTiltQ = Quaternion.AngleAxis(deckRollDeg, heroFwd);
            float frontStaggerL = Mathf.Lerp(0.055f, 0.075f, flyMove01);
            float backStaggerR = Mathf.Lerp(0.085f, isBoost || isDive ? 0.155f : 0.130f, flyMove01);
            Vector3 plantedFootL = hasFootL ? footL.position : Vector3.zero;
            Vector3 plantedFootR = hasFootR ? footR.position : Vector3.zero;
            Quaternion plantedRotL = hasFootL ? footL.rotation : Quaternion.identity;
            Quaternion plantedRotR = hasFootR ? footR.rotation : Quaternion.identity;
            if (hasFootL)
            {
                Vector3 localAnchorL = heroFwd * (frontStaggerL * w) - heroRight * (0.145f * w);
                plantedFootL = deckCenter + deckTiltQ * localAnchorL;
                plantedRotL = deckTiltQ * plantedRotL;
            }
            if (hasFootR)
            {
                Vector3 localAnchorR = -heroFwd * (backStaggerR * w) + heroRight * (0.155f * w);
                plantedFootR = deckCenter + deckTiltQ * localAnchorR;
                plantedRotR = deckTiltQ * plantedRotR;
            }

            // 自然 S 弧度前趴破风（悬停 14° -> 巡航 30° -> 疾驰 38° -> 俯冲 46°，彻底消除僵硬平板背与仰颈紧绷！）
            float accelPitch = Mathf.Clamp(cloudAccelSmooth * 2.2f, -3.5f, 4.5f) + cloudBoostKick01 * 5.0f;
            float baseForwardLean = Mathf.Lerp(14.0f, isDive ? 46f : (isBoost ? 38f : 30f), flyMove01);
            float bodyForwardLean = Mathf.Clamp(baseForwardLean - climbRatio * 11.0f + accelPitch * dashT + absCarve * 3.2f, 4f, 50f);

            // 膝胯弹性踩云缓震 + 起弯微沉压板（保证双腿永远处于 82%~91% 弹性屈膝包络内，绝不触发最大腿长拉直把靴子扯离云面！）
            float crouchDrop = Mathf.Lerp(0.052f, isBoost || isDive ? 0.095f : 0.076f, flyMove01)
                             + kneeShock * 0.018f
                             + absCarve * 0.036f
                             + Mathf.Abs(cloudSteerRateSmooth) * 0.016f
                             + swell * Mathf.Lerp(0.008f, 0.020f, flyMove01);
            float fwdShift = Mathf.Lerp(0.012f, isBoost || isDive ? 0.024f : 0.018f, flyMove01) + swell * 0.009f * flyMove01;

            // V31 对称自然扭身领舵：左转（carve01>0）腰胯与胸肩清晰顺势向左扭约 28°、右转（carve01<0）向右扭约 28°，
            // 并叠加起弯瞬间的轻柔先行扭肩（cloudSteerRateSmooth）与内侧膝盖主动压板微动作！
            float baseStanceYaw = Mathf.Lerp(10f, 14f, flyMove01);
            float hipsYaw = baseStanceYaw - carve01 * 10.5f;
            float spineYaw = -baseStanceYaw * 0.43f - carve01 * 8.5f - cloudSteerRateSmooth * 2.5f;
            float chestYaw = -baseStanceYaw * 0.57f - carveLag * 10.0f - cloudSteerRateSmooth * 3.0f;

            float hipsPitch = bodyForwardLean * 0.26f + swell * 1.4f * flyMove01;
            float spinePitch = bodyForwardLean * 0.50f + swell * 0.7f * flyMove01;
            float chestPitch = bodyForwardLean * 0.24f - 4.0f + swellLag * 1.8f;

            float hipsRoll = bankDeg * 0.24f;
            float spineRoll = bankDeg * 0.34f;
            float chestRoll = cloudLagBank * 0.24f;

            if (hips != null)
            {
                hips.position += Vector3.up * ((syncedDeckBob - crouchDrop) * w)
                               + heroFwd * (fwdShift * w)
                               + heroRight * (-carve01 * 0.105f * w);
                ApplyWorldAxisAdditive(hips, Vector3.up, hipsYaw, w);
                ApplyWorldAxisAdditive(hips, heroFwd, hipsRoll, w);
                ApplyWorldAxisAdditive(hips, heroRight, hipsPitch, w);
            }

            // 1. 双脚 2-Bone IK 死锁云板：膝盖随高空气流与压弯起舵柔顺弹性屈伸，双靴纹丝不动踩实云面！
            if (hasFootL)
            {
                Vector3 poleL = thighL.position + heroFwd * 0.85f - heroRight * (0.14f + Mathf.Max(0f, carve01) * 0.24f - Mathf.Max(0f, -carve01) * 0.08f) - Vector3.up * 0.18f;
                SolveTwoBoneIK(thighL, shinL, footL, plantedFootL, poleL, w);
                footL.rotation = Quaternion.Slerp(footL.rotation, plantedRotL, w);
            }
            if (hasFootR)
            {
                Vector3 poleR = thighR.position + heroFwd * 0.80f + heroRight * (0.16f + Mathf.Max(0f, -carve01) * 0.24f - Mathf.Max(0f, carve01) * 0.08f) - Vector3.up * 0.22f;
                SolveTwoBoneIK(thighR, shinR, footR, plantedFootR, poleR, w);
                footR.rotation = Quaternion.Slerp(footR.rotation, plantedRotR, w);
            }

            // 2. 脊柱自然 S 弧度 + 扭身控云领舵（右臂/手腕/金箍棒严格 0.0f 零篡改，随上身扭转自然顺滑摆弧！）
            ApplyWorldAxisAdditive(spine, Vector3.up, spineYaw, w);
            ApplyWorldAxisAdditive(spine, heroRight, spinePitch, w);
            ApplyWorldAxisAdditive(spine, heroFwd, spineRoll, w);

            Transform torsoUpper = upperChest != null ? upperChest : chest;
            ApplyWorldAxisAdditive(torsoUpper, Vector3.up, chestYaw, w);
            ApplyWorldAxisAdditive(torsoUpper, heroRight, chestPitch, w);
            ApplyWorldAxisAdditive(torsoUpper, heroFwd, chestRoll, w);

            // 左肩放松微沉 + 随转向沉内肩领弯微动作
            if (shoulderL != null)
            {
                ApplyWorldAxisAdditive(shoulderL, heroFwd, 5.0f + carveLag * 4.5f + swellLag * 1.4f, w);
                ApplyWorldAxisAdditive(shoulderL, Vector3.up, 4.0f - carveLag * 7.0f, w);
            }

            // 3. 空闲左手前侧自然跑步屈肘 + 转向微领舵（左转轻领左前、右转贴胸微收，全程保持在红飘巾前方零穿模！）+ 放松半握拳
            float leftArmFwd = Mathf.Lerp(-12f, isBoost || isDive ? -22f : -16f, flyMove01) - Mathf.Max(0f, carveLag) * 4.5f + Mathf.Max(0f, -carveLag) * 2.5f + swellLag * 2.4f * flyMove01;
            float leftArmOut = 10.5f + Mathf.Max(0f, carveLag) * 4.5f - Mathf.Max(0f, -carveLag) * 1.5f + swellLag * 0.8f;
            float leftElbowFlex = Mathf.Lerp(54f, isBoost || isDive ? 72f : 64f, flyMove01) - carveLag * 6.0f - swellLag * 3.4f * flyMove01;
            float leftForeIn = Mathf.Lerp(13f, isBoost || isDive ? 18f : 15f, flyMove01) - carveLag * 9.0f;
            ApplyWorldAxisAdditive(upperArmL, heroRight, leftArmFwd, w);
            ApplyWorldAxisAdditive(upperArmL, heroFwd, -leftArmOut, w);
            ApplyWorldAxisAdditive(foreArmL, heroRight, -leftElbowFlex, w);
            ApplyWorldAxisAdditive(foreArmL, Vector3.up, leftForeIn, w);

            if (handL != null && foreArmL != null)
            {
                Vector3 foreAxis = handL.position - foreArmL.position;
                if (foreAxis.sqrMagnitude > 1e-5f)
                {
                    foreAxis.Normalize();
                    ApplyWorldAxisAdditive(handL, foreAxis, -14.0f, w);
                    if (idx01L != null && pnk01L != null)
                    {
                        Vector3 knuckleAxis = pnk01L.position - idx01L.position;
                        if (knuckleAxis.sqrMagnitude > 1e-5f)
                        {
                            knuckleAxis.Normalize();
                            ApplyWorldAxisAdditive(idx01L, knuckleAxis, -28f, w);
                            ApplyWorldAxisAdditive(idx02L, knuckleAxis, -38f, w);
                            ApplyWorldAxisAdditive(idx03L, knuckleAxis, -26f, w);
                            ApplyWorldAxisAdditive(mid01L, knuckleAxis, -34f, w);
                            ApplyWorldAxisAdditive(mid02L, knuckleAxis, -44f, w);
                            ApplyWorldAxisAdditive(mid03L, knuckleAxis, -32f, w);
                            ApplyWorldAxisAdditive(ring01L, knuckleAxis, -40f, w);
                            ApplyWorldAxisAdditive(ring02L, knuckleAxis, -48f, w);
                            ApplyWorldAxisAdditive(ring03L, knuckleAxis, -36f, w);
                            ApplyWorldAxisAdditive(pnk01L, knuckleAxis, -46f, w);
                            ApplyWorldAxisAdditive(pnk02L, knuckleAxis, -52f, w);
                            ApplyWorldAxisAdditive(pnk03L, knuckleAxis, -38f, w);
                            ApplyWorldAxisAdditive(thumb01L, foreAxis, -20f, w);
                            ApplyWorldAxisAdditive(thumb02L, knuckleAxis, -18f, w);
                        }
                    }
                }
            }

            // 4. 头部云台稳锁（100% 抵消躯干俯仰与气流起伏，绝对零摇头晃脑！转弯时以视线先导略领先胸肩约 6° 望向弯心）
            float totalTorsoYaw = hipsYaw + spineYaw + chestYaw;
            float totalTorsoPitch = hipsPitch + spinePitch + chestPitch;
            float totalTorsoRoll = hipsRoll + spineRoll + chestRoll;
            float targetHeadWorldYaw = -cloudLeadBank * 1.18f - cloudSteerRateSmooth * 4.5f;
            float headLookYaw = targetHeadWorldYaw - totalTorsoYaw;
            float headLookPitch = -totalTorsoPitch * 0.94f - 2.0f - climbRatio * 9.0f;
            float headLookRoll = -totalTorsoRoll * 0.96f;

            ApplyWorldAxisAdditive(neck, Vector3.up, headLookYaw * 0.44f, w);
            ApplyWorldAxisAdditive(head, Vector3.up, headLookYaw * 0.56f, w);
            ApplyWorldAxisAdditive(neck, heroRight, headLookPitch * 0.45f, w);
            ApplyWorldAxisAdditive(head, heroRight, headLookPitch * 0.55f, w);
            ApplyWorldAxisAdditive(neck, heroFwd, headLookRoll * 0.36f, w);
            ApplyWorldAxisAdditive(head, heroFwd, headLookRoll * 0.64f, w);

            // 5. 高空强气流衣袂（披风/黄袍/蓝飘带 3 层真物理 Cloth）+ 满头毛发（Hair Cards 着色器 + HairTuft 骨骼）迎风猎猎飘飞！
            ApplyCloudAerodynamicClothAndHairWind(heroFwd, heroRight, flyMove01, bankDeg, climbRatio, isBoost, isDive, w);
        }

        // =========================================================================
        // 演出 1：真 3D 雕刻酒葫芦 + 4 阶段全身仰首痛饮
        // =========================================================================
        void ApplyGourdDrinkingChoreography(Vector3 heroFwd, Vector3 heroRight, float p, Color wineTint, float blendWeight, float dt)
        {
            EnsureHeldGourdCreated();
            SetHeldGourdVisible(blendWeight > 0.05f);

            float env = (p < 0.20f
                ? Smooth01(p / 0.20f)
                : (p > 0.78f ? Smooth01((1f - p) / 0.22f) : 1f)) * blendWeight;
            float chugPhase = p < 0.22f
                ? 0f
                : (p < 0.72f ? Mathf.Sin(((p - 0.22f) / 0.50f) * Mathf.PI) : 0f);

            float headTiltBack = -(18f * chugPhase + 6f * env);
            float torsoTiltBack = -(9f * chugPhase + 3f * env);
            float torsoTwist = -10f * env;
            ApplyWorldAxisAdditive(spine, heroRight, torsoTiltBack * 0.45f, env);
            ApplyWorldAxisAdditive(chest != null ? chest : upperChest, heroRight, torsoTiltBack * 0.55f, env);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, Vector3.up, torsoTwist, env);
            ApplyWorldAxisAdditive(neck, heroRight, headTiltBack * 0.42f, env);
            ApplyWorldAxisAdditive(head, heroRight, headTiltBack * 0.58f, env);

            if (upperArmL != null && foreArmL != null && handL != null && head != null)
            {
                Vector3 waistTarget = transform.position + Vector3.up * 0.96f - heroRight * 0.24f + heroFwd * 0.16f;
                Vector3 mouthTarget = head.position + heroFwd * 0.21f - heroRight * 0.04f - Vector3.up * (0.04f - chugPhase * 0.045f);
                float liftT = p < 0.22f
                    ? Smooth01(p / 0.22f)
                    : (p > 0.76f ? Smooth01((1f - p) / 0.24f) : 1f);
                Vector3 handTarget = Vector3.Lerp(waistTarget, mouthTarget, liftT);
                Vector3 elbowPole = transform.position + Vector3.up * 1.05f - heroRight * 0.85f + heroFwd * 0.15f;
                SolveTwoBoneIK(upperArmL, foreArmL, handL, handTarget, elbowPole, env * 0.94f);

                if (heldGourdObj != null)
                {
                    float pourAngle = Mathf.Lerp(16f, 64f, chugPhase);
                    heldGourdObj.transform.localRotation = Quaternion.Euler(pourAngle, -14f, -22f - chugPhase * 18f);
                }
            }

            if (upperArmR != null && foreArmR != null && handR != null)
            {
                Vector3 rightHold = transform.position + Vector3.up * 1.02f + heroRight * 0.48f + heroFwd * 0.18f;
                Vector3 rightPole = transform.position + Vector3.up * 0.92f + heroRight * 0.95f - heroFwd * 0.25f;
                SolveTwoBoneIK(upperArmR, foreArmR, handR, rightHold, rightPole, env * 0.48f);
            }

            if (chugPhase > 0.25f && blendWeight > 0.45f && gourdMistPs != null)
            {
                gourdMistTimer -= dt;
                if (gourdMistTimer <= 0f)
                {
                    gourdMistTimer = 0.09f;
                    var main = gourdMistPs.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(wineTint.r, wineTint.g, wineTint.b, 0.82f),
                        new Color(1.0f, 0.95f, 0.72f, 0.65f));
                    gourdMistPs.Emit(3);
                }
            }
        }

        // =========================================================================
        // 演出 2：移动棍花（全身武术护胸架势 + 真实 3D 金箍棒 1,680°/s 狂转）
        // =========================================================================
        void ApplyStaffSpinChoreography(Vector3 heroFwd, Vector3 heroRight, float w, bool activelySpinning, float dt)
        {
            float t = Time.time;
            float wristPhase = t * 24f;

            ApplyWorldAxisAdditive(spine, heroRight, 8f * w, w);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, heroRight, 6f * w, w);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, Vector3.up, -14f * w, w);
            ApplyWorldAxisAdditive(head, Vector3.up, 12f * w, w);

            Vector3 chestRef = (upperChest != null ? upperChest.position : (transform.position + Vector3.up * 1.32f));

            if (upperArmR != null && foreArmR != null && handR != null)
            {
                Vector3 rightTarget = chestRef
                    + heroFwd * 0.44f
                    + heroRight * (0.08f + Mathf.Cos(wristPhase) * 0.07f)
                    + Vector3.up * (-0.06f + Mathf.Sin(wristPhase) * 0.06f);
                Vector3 rightPole = chestRef + heroRight * 0.72f - heroFwd * 0.18f - Vector3.up * 0.28f;
                SolveTwoBoneIK(upperArmR, foreArmR, handR, rightTarget, rightPole, w * 0.92f);
            }

            if (upperArmL != null && foreArmL != null && handL != null)
            {
                Vector3 leftTarget = chestRef
                    + heroFwd * 0.24f
                    - heroRight * 0.34f
                    + Vector3.up * (0.02f + Mathf.Sin(wristPhase * 0.5f) * 0.04f);
                Vector3 leftPole = chestRef - heroRight * 0.85f - heroFwd * 0.25f - Vector3.up * 0.18f;
                SolveTwoBoneIK(upperArmL, foreArmL, handL, leftTarget, leftPole, w * 0.82f);
            }

            if (staffTransform != null)
            {
                if (!wasSpinningStaff)
                {
                    wasSpinningStaff = true;
                    staffRestLocalRot = staffTransform.localRotation;
                    hasStaffRestRot = true;
                }
                if (activelySpinning)
                    staffSpinAccumDeg = (staffSpinAccumDeg + 1680f * dt) % 360f;

                Quaternion spunRot = staffRestLocalRot * Quaternion.AngleAxis(staffSpinAccumDeg, staffSpinPerpAxis);
                staffTransform.localRotation = Quaternion.Slerp(staffRestLocalRot, spunRot, w);
            }
        }

        // =========================================================================
        // 演出 3：矮岩攀檐翻越（双掌 IK 精准撑檐 + 身体前倾 + 提膝蹬跃）
        // =========================================================================
        void ApplyLedgeVaultChoreography(Vector3 heroFwd, Vector3 heroRight, float w)
        {
            float p = travel != null ? travel.VaultProgress01 : 0f;
            Vector3 ledgeLip = travel != null ? travel.VaultLedgeTopPoint : (transform.position + heroFwd * 0.6f + Vector3.up * 1.1f);
            Vector3 vFwd = travel != null && travel.VaultFacing.sqrMagnitude > 0.01f ? travel.VaultFacing : heroFwd;
            Vector3 vRight = Vector3.Cross(Vector3.up, vFwd).normalized;

            float handPlantEnv = p < 0.12f
                ? Smooth01(p / 0.12f)
                : (p < 0.64f ? 1f : Smooth01((0.92f - p) / 0.28f));
            float hw = w * handPlantEnv;

            float leanEnv = Mathf.Sin(p * Mathf.PI);
            ApplyWorldAxisAdditive(spine, vRight, 15f * leanEnv, w);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, vRight, 11f * leanEnv, w);
            ApplyWorldAxisAdditive(head, vRight, -14f * leanEnv, w);

            if (hw > 0.01f)
            {
                if (upperArmL != null && foreArmL != null && handL != null)
                {
                    Vector3 targetL = ledgeLip - vRight * 0.26f + Vector3.up * 0.04f;
                    Vector3 poleL = transform.position + Vector3.up * 1.25f - vRight * 0.72f - vFwd * 0.35f;
                    SolveTwoBoneIK(upperArmL, foreArmL, handL, targetL, poleL, hw * 0.90f);
                }
                if (upperArmR != null && foreArmR != null && handR != null)
                {
                    Vector3 targetR = ledgeLip + vRight * 0.26f + Vector3.up * 0.04f;
                    Vector3 poleR = transform.position + Vector3.up * 1.25f + vRight * 0.72f - vFwd * 0.35f;
                    SolveTwoBoneIK(upperArmR, foreArmR, handR, targetR, poleR, hw * 0.90f);
                }
            }

            float tuckEnv = Mathf.Sin(Mathf.Clamp01(p * 1.08f) * Mathf.PI);
            if (tuckEnv > 0.01f)
            {
                ApplyWorldAxisAdditive(thighR, vRight, -56f * tuckEnv, w * 0.85f);
                ApplyWorldAxisAdditive(shinR, vRight, 74f * tuckEnv, w * 0.85f);
                ApplyWorldAxisAdditive(thighL, vRight, -38f * tuckEnv, w * 0.85f);
                ApplyWorldAxisAdditive(shinL, vRight, 62f * tuckEnv, w * 0.85f);
            }
        }

        // =========================================================================
        // 演出 4：切手识破「破棍式 / 斩棍式」震冲肩背蓄劲反劈惯性
        // =========================================================================
        void ApplySeeThroughClashImpulse(Vector3 heroFwd, Vector3 heroRight, float impulse01, float blendWeight)
        {
            float whip = Mathf.Sin(impulse01 * Mathf.PI);
            float w = impulse01 * blendWeight;
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, Vector3.up, -18f * whip, w * 0.75f);
            ApplyWorldAxisAdditive(spine, heroRight, -8f * whip, w * 0.65f);
        }

        // =========================================================================
        // 演出 5：立棍势凌空撑杆踞顶（3D 垂直金箍棒撑地 + 视觉根节点顺滑抬升 + 灵猴踞蹲姿态）
        // =========================================================================
        void ApplyPillarPerchChoreography(Vector3 heroFwd, Vector3 heroRight, float perchHeight, float spinDeg, float w)
        {
            EnsurePillarSupportStaffCreated();
            Transform vRoot = (cachedRigRoot != null && cachedRigRoot != transform)
                ? cachedRigRoot
                : (travel != null && travel.visualPivot != null ? travel.visualPivot : null);

            if (vRoot != null)
            {
                if (!pillarOffsetApplied || pillarVisualRoot != vRoot)
                {
                    if (pillarOffsetApplied && pillarVisualRoot != null && hasPillarVisualRestPos)
                        pillarVisualRoot.localPosition = pillarVisualRestLocalPos;
                    pillarVisualRoot = vRoot;
                    pillarVisualRestLocalPos = vRoot.localPosition;
                    hasPillarVisualRestPos = true;
                    pillarOffsetApplied = true;
                }
                vRoot.localPosition = pillarVisualRestLocalPos + Vector3.up * (perchHeight * w);
            }

            SetHandheldStaffVisible(false);
            if (pillarStaffRoot != null)
            {
                if (!pillarStaffRoot.activeSelf) pillarStaffRoot.SetActive(true);
                if (pillarGroundDecalObj != null && !pillarGroundDecalObj.activeSelf)
                    pillarGroundDecalObj.SetActive(true);
                float poleLen = Mathf.Max(0.45f, perchHeight * w + 0.16f);
                float sway = Mathf.Sin(Time.time * 4.5f) * 2.2f * w;
                pillarStaffRoot.transform.localPosition = Vector3.zero;
                pillarStaffRoot.transform.localRotation = Quaternion.Euler(sway, spinDeg, sway * 0.6f);

                if (pillarShaftTf != null)
                {
                    if (pillarUsesSculptedMesh)
                    {
                        pillarShaftTf.localPosition = Vector3.zero;
                        // V13: Slightly slimmer towering spear-pillar proportion (1.04x vs 1.12x) matching ref_pili.jpg!
                        pillarShaftTf.localScale = new Vector3(1.04f, poleLen, 1.04f);
                    }
                    else
                    {
                        pillarShaftTf.localPosition = new Vector3(0f, poleLen * 0.5f, 0f);
                        pillarShaftTf.localScale = new Vector3(0.068f, poleLen * 0.5f, 0.068f);
                    }
                }
                if (!pillarUsesSculptedMesh)
                {
                    float capH = Mathf.Min(0.24f, poleLen * 0.18f);
                    if (pillarCapTopTf != null)
                    {
                        pillarCapTopTf.localPosition = new Vector3(0f, poleLen - capH * 0.5f, 0f);
                        pillarCapTopTf.localScale = new Vector3(0.095f, capH * 0.5f, 0.095f);
                    }
                    if (pillarCapBotTf != null)
                    {
                        pillarCapBotTf.localPosition = new Vector3(0f, capH * 0.5f, 0f);
                        pillarCapBotTf.localScale = new Vector3(0.088f, capH * 0.5f, 0.088f);
                    }
                }
                if (pillarBaseSparksPs != null && w > 0.35f)
                {
                    pillarSparkEmitTimer -= Time.deltaTime;
                    if (pillarSparkEmitTimer <= 0f)
                    {
                        pillarSparkEmitTimer = 0.09f;
                        pillarBaseSparksPs.Emit(4);
                        if (pillarMidEmbersPs != null) pillarMidEmbersPs.Emit(2);
                    }
                }
            }

            ApplyWorldAxisAdditive(spine, heroRight, 20f * w, w);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, heroRight, 14f * w, w);
            ApplyWorldAxisAdditive(head, heroRight, -24f * w, w);

            ApplyWorldAxisAdditive(thighL, heroRight, -58f * w, w * 0.90f);
            ApplyWorldAxisAdditive(shinL, heroRight, 88f * w, w * 0.90f);
            ApplyWorldAxisAdditive(thighR, heroRight, -48f * w, w * 0.90f);
            ApplyWorldAxisAdditive(shinR, heroRight, 76f * w, w * 0.90f);

            Vector3 perchBase = transform.position + Vector3.up * (perchHeight * w);
            if (upperArmL != null && foreArmL != null && handL != null)
            {
                Vector3 balL = perchBase + Vector3.up * 1.12f - heroRight * 0.62f - heroFwd * 0.10f;
                Vector3 poleL = perchBase + Vector3.up * 1.35f - heroRight * 0.95f - heroFwd * 0.35f;
                SolveTwoBoneIK(upperArmL, foreArmL, handL, balL, poleL, w * 0.85f);
            }
            if (upperArmR != null && foreArmR != null && handR != null)
            {
                Vector3 capGrab = perchBase + Vector3.up * 0.68f + heroRight * 0.18f + heroFwd * 0.24f;
                Vector3 poleR = perchBase + Vector3.up * 1.05f + heroRight * 0.78f - heroFwd * 0.15f;
                SolveTwoBoneIK(upperArmR, foreArmR, handR, capGrab, poleR, w * 0.88f);
            }
        }

        // =========================================================================
        // 演出 6：戳棍势马步端棍蓄势与「凤穿花 / 进尺」直线穿刺演出
        // =========================================================================
        void ApplyThrustLanceChoreography(Vector3 heroFwd, Vector3 heroRight, float lunge01, float w)
        {
            float punch = Mathf.Sin(lunge01 * Mathf.PI);

            ApplyWorldAxisAdditive(spine, Vector3.up, Mathf.Lerp(32f, -14f, punch) * w, w);
            ApplyWorldAxisAdditive(upperChest != null ? upperChest : chest, Vector3.up, Mathf.Lerp(22f, -12f, punch) * w, w);
            ApplyWorldAxisAdditive(spine, heroRight, Mathf.Lerp(10f, 18f, punch) * w, w);
            ApplyWorldAxisAdditive(head, Vector3.up, Mathf.Lerp(-38f, 18f, punch) * w, w);

            ApplyWorldAxisAdditive(thighL, heroRight, -24f * w, w * 0.75f);
            ApplyWorldAxisAdditive(shinL, heroRight, 34f * w, w * 0.75f);
            ApplyWorldAxisAdditive(thighR, heroRight, -18f * w, w * 0.75f);
            ApplyWorldAxisAdditive(shinR, heroRight, 26f * w, w * 0.75f);

            Vector3 chestRef = upperChest != null ? upperChest.position : (transform.position + Vector3.up * 1.24f);
            float forwardPush = Mathf.Lerp(-0.20f, 0.42f, punch);

            if (upperArmR != null && foreArmR != null && handR != null)
            {
                Vector3 rearHand = chestRef + heroRight * 0.26f + heroFwd * forwardPush - Vector3.up * 0.16f;
                Vector3 poleR = chestRef + heroRight * 0.82f - heroFwd * 0.40f - Vector3.up * 0.18f;
                SolveTwoBoneIK(upperArmR, foreArmR, handR, rearHand, poleR, w * 0.92f);
            }

            if (upperArmL != null && foreArmL != null && handL != null)
            {
                Vector3 frontHand = chestRef + heroRight * 0.04f + heroFwd * (0.48f + punch * 0.24f) - Vector3.up * 0.10f;
                Vector3 poleL = chestRef - heroRight * 0.65f + heroFwd * 0.12f - Vector3.up * 0.35f;
                SolveTwoBoneIK(upperArmL, foreArmL, handL, frontHand, poleL, w * 0.90f);
            }

            if (staffTransform != null)
            {
                if (!wasThrustAligningStaff)
                {
                    wasThrustAligningStaff = true;
                    staffRestLocalRot = staffTransform.localRotation;
                    hasStaffRestRot = true;
                }
                Vector3 curLongWorld = staffTransform.TransformDirection(staffLongLocalAxis);
                if (curLongWorld.sqrMagnitude > 1e-5f)
                {
                    Quaternion alignWorld = Quaternion.FromToRotation(curLongWorld.normalized, heroFwd) * staffTransform.rotation;
                    staffTransform.rotation = Quaternion.Slerp(staffTransform.rotation, alignWorld, w * 0.94f);
                }
            }
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static void ApplyWorldAxisAdditive(Transform bone, Vector3 worldAxis, float angleDeg, float weight)
        {
            if (bone == null || weight <= 0.001f || Mathf.Abs(angleDeg) < 0.05f || worldAxis.sqrMagnitude < 1e-5f)
                return;
            Quaternion delta = Quaternion.AngleAxis(angleDeg, worldAxis.normalized);
            bone.rotation = Quaternion.Slerp(bone.rotation, delta * bone.rotation, Mathf.Clamp01(weight));
        }

        /// <summary>
        /// 通用世界空间 2-Bone 解析 IK（零局部轴假设）：
        /// 仅依真实骨骼间距与余弦定理计算精准旋转，在 91 骨 V4 悟空与 33 骨老猴哥上均可实现零折肘精准落点。
        /// </summary>
        static void SolveTwoBoneIK(Transform upper, Transform mid, Transform end, Vector3 targetPos, Vector3 poleWorld, float weight)
        {
            if (upper == null || mid == null || end == null || weight <= 0.001f) return;

            Vector3 a = upper.position;
            Vector3 b = mid.position;
            Vector3 c = end.position;

            float abLen = Vector3.Distance(a, b);
            float bcLen = Vector3.Distance(b, c);
            if (abLen < 0.01f || bcLen < 0.01f) return;

            Vector3 at = targetPos - a;
            float maxReach = (abLen + bcLen) * 0.985f;
            float minReach = Mathf.Abs(abLen - bcLen) + 0.02f;
            float dist = Mathf.Clamp(at.magnitude, minReach, maxReach);
            if (at.sqrMagnitude < 1e-6f) return;
            Vector3 dirAT = at.normalized;

            Vector3 poleVec = poleWorld - a;
            Vector3 bendPlane = poleVec - Vector3.Dot(poleVec, dirAT) * dirAT;
            if (bendPlane.sqrMagnitude < 1e-5f)
            {
                bendPlane = Vector3.Cross(dirAT, Vector3.up);
                if (bendPlane.sqrMagnitude < 1e-5f) bendPlane = Vector3.right;
            }
            bendPlane.Normalize();

            float cosAngle = Mathf.Clamp((abLen * abLen + dist * dist - bcLen * bcLen) / (2f * abLen * dist), -1f, 1f);
            float sinAngle = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngle * cosAngle));
            Vector3 desiredB = a + (dirAT * cosAngle + bendPlane * sinAngle) * abLen;

            Vector3 curAB = (b - a).normalized;
            Vector3 wantAB = (desiredB - a).normalized;
            if (curAB.sqrMagnitude > 1e-5f && wantAB.sqrMagnitude > 1e-5f)
            {
                Quaternion rotUpper = Quaternion.FromToRotation(curAB, wantAB) * upper.rotation;
                upper.rotation = Quaternion.Slerp(upper.rotation, rotUpper, Mathf.Clamp01(weight));
            }

            Vector3 newB = mid.position;
            Vector3 curBC = (end.position - newB).normalized;
            Vector3 wantBC = (targetPos - newB).normalized;
            if (curBC.sqrMagnitude > 1e-5f && wantBC.sqrMagnitude > 1e-5f)
            {
                Quaternion rotMid = Quaternion.FromToRotation(curBC, wantBC) * mid.rotation;
                mid.rotation = Quaternion.Slerp(mid.rotation, rotMid, Mathf.Clamp01(weight));
            }
        }
    }
}
