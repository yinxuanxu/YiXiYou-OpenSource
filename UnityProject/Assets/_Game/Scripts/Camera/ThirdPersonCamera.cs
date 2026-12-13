using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Settings;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 第三人称环绕相机（原神 / 鸣潮 / 黑神话手感）：
    /// ① 鼠标左右 → 绕角色转视角，鼠标上下 → 俯仰（带上下限）；
    /// ② 滚轮 → 拉近拉远（硬下限 >= 0.82m，与会话 C 全 V4 Shader <0.72m Bayer 渐隐双保险，100% 杜绝穿进空心头）；
    /// ③ 0-GC 球体防穿墙 + 贴墙柔和越肩回弹（隧道/墙角挤压时平滑抬肩，绝不切穿角色头部）；
    /// ④ Esc 释放鼠标，点回画面重新锁定。
    /// 角色移动方向由 TravelController 读取本组件的 Yaw，做到"角色相对镜头移动"。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public class ThirdPersonCamera : MonoBehaviour
    {
        /// <summary>全局防穿空心头硬最小距离下限（即使场景旧序列化为 0.55m 也会在运行时强制抬升至 >= 0.82m）。</summary>
        public const float HardMinCameraDistance = 0.82f;

        [Header("目标")]
        public Transform target;
        [Tooltip("注视点相对角色脚底的高度")]
        public float lookHeight = 1.5f;

        [Header("视角")]
        public float yaw = 0f;
        public float pitch = 12f;
        public float mouseSensitivity = 1.5f;
        public float minPitch = -22f;
        public float maxPitch = 62f;

        [Header("距离")]
        public float distance = 6.2f;
        public float minDistance = 0.84f;
        [Tooltip("近景细节特写最小距离（硬保护 >= 0.82m，配合 V4 <0.72m Bayer 渐隐杜绝穿头）")]
        public float closeUpMinDistance = 0.84f;
        public float maxDistance = 9.5f;
        public float zoomStep = 0.8f;

        [Header("近景面部自动聚焦")]
        [Tooltip("小于该距离时，注视点平滑从胸口上移至角色双眼/面部中心")]
        public float closeUpFocusRange = 2.2f;
        public float closeUpNearClip = 0.06f;

        [Header("跟随手感")]
        public float followSharpness = 18f;
        public float rotateSharpness = 22f;

        [Header("防穿墙与贴墙柔顺越肩回弹")]
        public float collisionRadius = 0.34f;
        public float wallReboundPivotLift = 0.24f;
        public float wallReboundSideShift = 0.22f;
        public LayerMask collisionMask = ~0;

        [Header("鼠标锁定")]
        public bool lockCursor = true;

        [Header("智能大体型 Boss 战斗镜头")]
        [Tooltip("锁定或迎战巨灵神等巨型 Boss 时自动动态微拉远距离与微抬焦心，兼顾高举兵刃前摇与脚下站位")]
        public float bossMinExtraDistance = 0.85f;
        public float bossMaxExtraDistance = 1.38f;
        public float bossExtraLookHeight = 0.45f;
        public float minGroundClearance = 0.36f;

        // 筋斗云御风广角镜头参数
        public float flightCruiseExtraDistance = 1.55f;
        public float flightBoostExtraDistance = 2.65f;
        public float flightExtraLookHeight = 0.35f;

        Camera cam;
        SummitRevealCamera summitCam;
        Vector3 pivot;
        float currentDist;
        float wallSqueezeBlend;
        float bossDistBonus;
        float bossPivotLift;
        float flightDistBonus;
        float flightPivotLift;
        float flightBankRoll;
        float defaultNearClip = 0.1f;
        float baseFov = 55f;
        float dynamicFovOffset;
        bool cursorLocked;
        bool hasGameFlow;
        Transform cachedHead, cachedEyeL, cachedEyeR;
        float nextFaceFindAt;
        readonly RaycastHit[] collisionHits = new RaycastHit[16];
        readonly RaycastHit[] groundProbeHits = new RaycastHit[8];

        /// <summary>镜头当前水平朝向（供 TravelController 把 WASD 转成世界方向）。</summary>
        public float Yaw { get { return yaw; } }
        public float Pitch { get { return pitch; } }
        public bool CursorLocked { get { return cursorLocked; } }

        void Awake()
        {
            // 无论场景内序列化值为何，强制夹紧防穿头硬下限 >= 0.82m
            minDistance = Mathf.Max(minDistance, HardMinCameraDistance);
            closeUpMinDistance = Mathf.Max(closeUpMinDistance, HardMinCameraDistance);
            distance = Mathf.Clamp(distance, HardMinCameraDistance, Mathf.Max(maxDistance, HardMinCameraDistance + 0.5f));
            collisionRadius = Mathf.Max(collisionRadius, 0.32f);

            cam = GetComponent<Camera>();
            summitCam = GetComponent<SummitRevealCamera>();
            if (cam != null)
            {
                defaultNearClip = cam.nearClipPlane;
                baseFov = summitCam != null ? summitCam.baseFov : cam.fieldOfView;
                if (summitCam != null) cam.fieldOfView = baseFov;
            }
            if (target == null && GameManager.Instance != null)
                target = GameManager.Instance.PlayerTransform;

            hasGameFlow = FindObjectOfType<GameFlow>() != null;
            currentDist = Mathf.Max(HardMinCameraDistance, distance);
            pivot = target != null ? target.position + Vector3.up * lookHeight : transform.position;

            if (lockCursor && !InkGoldUI.IsAnyModalOpen && !SkillLoadout.UIOpen && Time.timeScale > 0.001f) SetCursorLocked(true);
            else SetCursorLocked(false);
            Snap();
        }

        void OnDisable()
        {
            SetCursorLocked(false);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) return;
            if (InkGoldUI.IsAnyModalOpen || SkillLoadout.UIOpen || Time.timeScale <= 0.001f)
                SetCursorLocked(false);
            else if (lockCursor && isActiveAndEnabled)
                SetCursorLocked(true);
        }

        /// <summary>立刻把相机摆到目标身后（出生/传送后调用，避免从上一处飞过来）。</summary>
        public void Snap()
        {
            if (target == null) return;
            pivot = target.position + Vector3.up * lookHeight;
            currentDist = Mathf.Max(HardMinCameraDistance, distance);
            wallSqueezeBlend = 0f;
            transform.position = ClampAboveGround(ComputePosition(pivot, currentDist));
            transform.rotation = Quaternion.LookRotation(pivot - transform.position, Vector3.up);
        }

        void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) dt = 0.016f;

            // 运行时双重守护：禁止任何脚本或序列化参数将距离压破 0.82m 硬底线
            float effMinDist = Mathf.Max(HardMinCameraDistance, Mathf.Min(minDistance, closeUpMinDistance));
            if (distance < effMinDist) distance = effMinDist;

            HandleCursorToggle();

            // ---- 鼠标 + 手柄右摇杆输入（接入 SettingsUI 灵敏度倍率）----
            bool userMovedMouse = false;
            bool allowOrbit = !InkGoldUI.IsAnyModalOpen && !SkillLoadout.UIOpen && Time.timeScale > 0.001f;
            float sensScale = GameSettingsManager.MouseSensitivityScale;
            if (cursorLocked && allowOrbit)
            {
                float mx = Input.GetAxisRaw("Mouse X");
                float my = Input.GetAxisRaw("Mouse Y");
                if (Mathf.Abs(mx) > 0.0001f || Mathf.Abs(my) > 0.0001f)
                {
                    userMovedMouse = true;
                    yaw += mx * mouseSensitivity * sensScale;
                    pitch -= my * mouseSensitivity * sensScale;
                    pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
                }

                float scroll = Input.GetAxisRaw("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.0001f)
                {
                    // 距离自适应滚轮步进：远景拉动爽快，近景细节特写微调丝滑不飞过头
                    float adaptiveStep = Mathf.Lerp(0.18f, zoomStep, Mathf.InverseLerp(effMinDist, 4.5f, distance));
                    distance = Mathf.Clamp(distance - scroll * adaptiveStep * 6f, effMinDist, maxDistance);
                }
            }
            if (allowOrbit && InputPromptAdapter.TryGetRightStickLook(out float rx, out float ry))
            {
                userMovedMouse = true;
                yaw += rx * 145f * sensScale * dt;
                pitch -= ry * 105f * sensScale * dt;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            // ---- 智能大体型 Boss 战斗镜头检测（0-GC 零分配，兼顾巨灵神 4.8m 斧尖前摇与脚下站位）----
            float targetBossDistBonus = 0f;
            float targetBossPivotLift = 0f;
            MythEnemyBase giantBoss = FindActiveGiantBoss();
            if (giantBoss != null && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen)
            {
                float giantT = Mathf.Clamp01((giantBoss.BossHeightM - 3.0f) / 2.2f);
                targetBossDistBonus = Mathf.Lerp(bossMinExtraDistance, bossMaxExtraDistance, giantT);
                targetBossPivotLift = Mathf.Lerp(0.24f, bossExtraLookHeight, giantT);
            }
            float bossBlend = 1f - Mathf.Exp(-4.5f * dt);
            bossDistBonus = Mathf.Lerp(bossDistBonus, targetBossDistBonus, bossBlend);
            bossPivotLift = Mathf.Lerp(bossPivotLift, targetBossPivotLift, bossBlend);

            // ---- 筋斗云御风拉远广角镜头（展现 12m+ 彗星长云尾与群山视野）----
            var activeCloud = CloudSomersaultController.Instance;
            bool cloudFlying = activeCloud != null && activeCloud.IsFlying
                               && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen;
            float wantFlightDist = 0f;
            float wantFlightLift = 0f;
            float wantFlightRoll = 0f;
            if (cloudFlying)
            {
                bool fastCloud = activeCloud.State == CloudFlightState.CloudBoost || activeCloud.State == CloudFlightState.CloudDive;
                wantFlightDist = fastCloud ? flightBoostExtraDistance : flightCruiseExtraDistance;
                wantFlightLift = flightExtraLookHeight;
                wantFlightRoll = Mathf.Clamp(activeCloud.CurrentBank * 0.11f, -2.6f, 2.6f);
            }
            float flightCamBlend = 1f - Mathf.Exp(-4.0f * dt);
            flightDistBonus = Mathf.Lerp(flightDistBonus, wantFlightDist, flightCamBlend);
            flightPivotLift = Mathf.Lerp(flightPivotLift, wantFlightLift, flightCamBlend);
            flightBankRoll = Mathf.Lerp(flightBankRoll, wantFlightRoll, 1f - Mathf.Exp(-5.5f * dt));

            // ---- 3A 锁敌柔顺过肩追踪（不抢夺玩家手动微调）----
            var lockDir = CombatLockOnDirector.Instance;
            if (lockDir != null && lockDir.CurrentTarget != null && !userMovedMouse
                && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen)
            {
                if (lockDir.TryGetLockCameraAngles(transform.position, out float lockYaw, out float lockPitch))
                {
                    float blend = 1f - Mathf.Exp(-7.5f * dt);
                    yaw = Mathf.LerpAngle(yaw, lockYaw, blend);
                    pitch = Mathf.Lerp(pitch, lockPitch, blend * 0.7f);
                }
            }

            // ---- 3A 动态战斗/腾云 FOV 呼吸（与 SummitRevealCamera 统一单点写入，杜绝逐帧抢写抖屏）----
            if (cam != null && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen)
            {
                float wantDelta = 0f;
                var cloud = CloudSomersaultController.Instance;
                var focusSys = StaffFocusStanceSystem.Instance;
                if (cloud != null && cloud.IsFlying)
                    wantDelta = cloud.State == CloudFlightState.CloudBoost ? 10.5f
                              : (cloud.State == CloudFlightState.CloudDive ? 8.0f : 5.5f);
                else if (focusSys != null && focusSys.IsCharging)
                    wantDelta = -Mathf.Lerp(1.8f, 4.5f, focusSys.ChargeProgress01);
                dynamicFovOffset = Mathf.Lerp(dynamicFovOffset, wantDelta, 1f - Mathf.Exp(-6.5f * dt));
                float anchorFov = (summitCam != null && summitCam.isActiveAndEnabled) ? summitCam.CurrentTargetFov : baseFov;
                cam.fieldOfView = Mathf.Clamp(anchorFov + dynamicFovOffset + CombatFeelJuice.ActiveFovKick, 38f, 76f);
            }

            // ---- 平滑跟随注视点（拉近时自动聚焦至面部/双眼中心，近景柔和阻尼避免随呼吸微抖）----
            Vector3 wantPivot = target.position + Vector3.up * lookHeight;
            if (target.TryGetComponent<TravelController>(out var travel))
                wantPivot.y += travel.PresentationYOffset;

            float closeT = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(effMinDist, closeUpFocusRange, distance));
            // 仅在非面部特写距时注入 Boss/腾云智能抬升，不干扰玩家手动滚轮拉近端详猴哥面部
            wantPivot.y += (bossPivotLift + flightPivotLift) * (1f - closeT);
            bool hasFacePoint = TryGetFaceFocusPoint(out Vector3 facePos);
            if (closeT > 0.001f && hasFacePoint)
            {
                wantPivot = Vector3.Lerp(wantPivot, facePos, closeT);
            }
            if (cam != null)
            {
                cam.nearClipPlane = Mathf.Lerp(defaultNearClip, Mathf.Max(0.05f, closeUpNearClip), closeT);
            }

            float effFollow = Mathf.Lerp(followSharpness, 8.5f, closeT);
            float k = 1f - Mathf.Exp(-effFollow * dt);
            pivot = Vector3.Lerp(pivot, wantPivot, k);

            // ---- 距离（0-GC SphereCastNonAlloc 防穿墙 + 贴墙柔和球形防穿头回弹 + 贴地防穿地底守护）----
            float desiredDist = Mathf.Max(effMinDist, distance + (bossDistBonus + flightDistBonus) * (1f - closeT));
            // Reuse normal collision checks for the opening dolly.
            desiredDist += MainMenu.EntryPullback;
            float wantDist = ComputeAllowedDistance(pivot, desiredDist);
            float distSharpness = wantDist < currentDist ? Mathf.Min(rotateSharpness, 16f) : 7.0f;
            currentDist = Mathf.Max(HardMinCameraDistance, Mathf.Lerp(currentDist, wantDist, 1f - Mathf.Exp(-distSharpness * dt)));

            // 墙体挤压靠近角色头部时，平滑注入轻度越肩抬升与侧移，避免贴墙镜头直切空心头腔
            bool wallSqueezed = wantDist < desiredDist - 0.14f && currentDist < 1.24f;
            float targetSqueeze = wallSqueezed
                ? Mathf.Clamp01((1.24f - currentDist) / (1.24f - HardMinCameraDistance))
                : 0f;
            wallSqueezeBlend = Mathf.Lerp(wallSqueezeBlend, targetSqueeze, 1f - Mathf.Exp(-10f * dt));

            Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 effectivePivot = pivot;
            if (wallSqueezeBlend > 0.005f)
            {
                Vector3 rightVec = orbitRot * Vector3.right;
                effectivePivot += Vector3.up * (wallReboundPivotLift * wallSqueezeBlend)
                                + rightVec * (wallReboundSideShift * wallSqueezeBlend);
            }

            Vector3 camPos = ComputePosition(effectivePivot, currentDist);
            camPos = ClampAboveGround(camPos);

            // 最终球形防穿头硬保险：无论地面抬升或墙体挤推，相机与角色头心保持 >= HardMinCameraDistance
            Vector3 headGuardCenter = hasFacePoint ? facePos : (target.position + Vector3.up * 1.58f);
            Vector3 fromHead = camPos - headGuardCenter;
            float headDist = fromHead.magnitude;
            if (headDist < HardMinCameraDistance)
            {
                Vector3 safeDir = headDist > 0.001f ? (fromHead / headDist) : (orbitRot * Vector3.back);
                if (safeDir.y < 0.08f) safeDir = (safeDir + Vector3.up * 0.14f).normalized;
                camPos = headGuardCenter + safeDir * HardMinCameraDistance;
            }

            transform.position = camPos;

            Vector3 lookDir = effectivePivot - transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                Quaternion baseLook = Quaternion.LookRotation(lookDir, Vector3.up);
                transform.rotation = Mathf.Abs(flightBankRoll) > 0.02f
                    ? baseLook * Quaternion.Euler(0f, 0f, flightBankRoll)
                    : baseLook;
            }
        }

        bool TryGetFaceFocusPoint(out Vector3 facePos)
        {
            if ((cachedHead == null || !cachedHead.gameObject.activeInHierarchy) && Time.time >= nextFaceFindAt)
            {
                nextFaceFindAt = Time.time + 0.5f;
                cachedHead = null; cachedEyeL = null; cachedEyeR = null;
                if (target != null)
                {
                    // 优先定位 Wukong_V4 / Wukong Native 活跃骨架的 Head / Eye.L / Eye.R（兼容任意子层级深度）
                    Transform searchRoot = target;
                    foreach (var tr in target.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.gameObject.activeInHierarchy && (tr.name.IndexOf("Wukong_V4", System.StringComparison.OrdinalIgnoreCase) >= 0 || tr.name == "Wukong Native"))
                        {
                            searchRoot = tr;
                            break;
                        }
                    }
                    foreach (var tr in searchRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.name == "Head" || tr.name.EndsWith(":Head")) cachedHead = tr;
                        else if (tr.name == "Eye.L" || tr.name == "Eye_L") cachedEyeL = tr;
                        else if (tr.name == "Eye.R" || tr.name == "Eye_R") cachedEyeR = tr;
                    }
                }
            }

            if (cachedEyeL != null && cachedEyeR != null)
            {
                facePos = (cachedEyeL.position + cachedEyeR.position) * 0.5f - Vector3.up * 0.015f;
                return true;
            }
            if (cachedHead != null)
            {
                facePos = cachedHead.position + Vector3.up * 0.04f;
                return true;
            }
            facePos = Vector3.zero;
            return false;
        }

        Vector3 ComputePosition(Vector3 p, float dist)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            return p + rot * Vector3.back * Mathf.Max(HardMinCameraDistance, dist);
        }

        MythEnemyBase FindActiveGiantBoss()
        {
            var lockDir = CombatLockOnDirector.Instance;
            if (lockDir != null)
            {
                var locked = lockDir.CurrentMythEnemy;
                if (locked != null && !locked.IsDead && locked.BossHeightM >= 3.2f)
                    return locked;
            }
            if (target == null) return null;
            var all = MythEnemyBase.ActiveEnemies;
            MythEnemyBase best = null;
            float bestDistSq = 24f * 24f;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e == null || e.IsDead || !e.IsEngaged) continue;
                if (!e.IsBoss && !e.IsMiniBoss) continue;
                if (e.BossHeightM < 3.2f) continue;
                float dSq = (e.transform.position - target.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
        }

        bool IsIgnoredCameraCollider(Transform ht)
        {
            if (ht == null) return true;
            if (target != null && ht.IsChildOf(target)) return true;
            if (ht.GetComponentInParent<Zaomeng.Systems.Interaction.NpcInteractable>() != null
                || ht.GetComponentInParent<MythEnemyBase>() != null
                || ht.GetComponentInParent<TravelEnemyAI>() != null)
                return true;
            return false;
        }

        float ComputeAllowedDistance(Vector3 p, float want)
        {
            float clampedWant = Mathf.Max(HardMinCameraDistance, want);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 dir = (rot * Vector3.back).normalized;
            float effRadius = Mathf.Lerp(0.18f, collisionRadius, Mathf.InverseLerp(HardMinCameraDistance, 2.4f, clampedWant));
            int count = Physics.SphereCastNonAlloc(p, effRadius, dir, collisionHits, clampedWant, collisionMask, QueryTriggerInteraction.Ignore);
            float nearest = clampedWant;
            for (int i = 0; i < count; i++)
            {
                if (IsIgnoredCameraCollider(collisionHits[i].transform)) continue;
                float d = collisionHits[i].distance - 0.14f;
                if (d < nearest) nearest = d;
            }
            return Mathf.Clamp(nearest, HardMinCameraDistance, clampedWant);
        }

        Vector3 ClampAboveGround(Vector3 camPos)
        {
            int gCount = Physics.RaycastNonAlloc(camPos + Vector3.up * 0.90f, Vector3.down, groundProbeHits,
                1.45f, collisionMask, QueryTriggerInteraction.Ignore);
            float highestFloor = float.NegativeInfinity;
            for (int i = 0; i < gCount; i++)
            {
                var h = groundProbeHits[i];
                if (IsIgnoredCameraCollider(h.transform)) continue;
                if (h.normal.y < 0.45f) continue;
                if (h.point.y > highestFloor) highestFloor = h.point.y;
            }
            if (highestFloor > float.NegativeInfinity && camPos.y < highestFloor + minGroundClearance)
                camPos.y = highestFloor + minGroundClearance;
            return camPos;
        }

        void HandleCursorToggle()
        {
            // 暂停/技能面板/背包/主菜单打开时，强制释放并显示光标，彻底禁止锁定
            if (InkGoldUI.IsAnyModalOpen || SkillLoadout.UIOpen || Time.timeScale <= 0.001f)
            {
                if (cursorLocked || Cursor.lockState != CursorLockMode.None || !Cursor.visible)
                    SetCursorLocked(false);
                return;
            }

            if (!hasGameFlow && Input.GetKeyDown(KeyCode.Escape))
                SetCursorLocked(!cursorLocked);
            else if (!cursorLocked && !InkGoldUI.IsInputBlocked && Input.GetMouseButtonDown(0))
                SetCursorLocked(true);
        }

        public void SetCursorLocked(bool on)
        {
            // 有 UI（主菜单/暂停/背包/技能面板）时，光标必须留给鼠标
            if (InkGoldUI.IsAnyModalOpen || SkillLoadout.UIOpen || Time.timeScale <= 0.001f)
            {
                cursorLocked = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            cursorLocked = on && lockCursor;
            Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !cursorLocked;
        }
    }
}
