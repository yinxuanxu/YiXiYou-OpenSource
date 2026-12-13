using System;
using CloudFx = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime;
using UnityEngine;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Flight
{
    public enum CloudFlightState
    {
        Grounded = 0,
        SummonCloud = 1,
        CloudCruise = 2,
        CloudBoost = 3,
        CloudDive = 4,
        CloudSlamLanding = 5
    }

    /// <summary>
    /// 模块 6：筋斗云飞行与云力原型控制器（解耦协作 TravelController，坚持不做空战、落地即转回地面棍法）：
    /// - 6 态流转：Grounded → SummonCloud → CloudCruise / CloudBoost / CloudDive → CloudSlamLanding → Grounded；
    /// - 视觉系统：三层程序化柔边 Perlin 卷云粒子（承足祥云 + 世界空间流云长尾迹 + 细金灵尘），精确贴合角色脚底；
    /// - 飞行动态：随速度与转向自动前倾与微侧倾，告别僵硬站桩；落地即丝滑复位；
    /// - 解锁判定读取 UnifiedSaveManager.HasAbility("cloudSomersault")，开发期支持 Inspector 或 F8 试飞。
    /// </summary>
    public sealed class CloudSomersaultController : MonoBehaviour
    {
        [Header("按键配置（与既有技能/面板零冲突）")]
        public KeyCode toggleCloudKey = KeyCode.C;
        public KeyCode ascendKey = KeyCode.Space;
        public KeyCode descendKey = KeyCode.LeftControl;
        public KeyCode boostKey = KeyCode.LeftShift;

        [Header("开发期试飞开关（方便主脑在场景直接测试筋斗云）")]
        public bool allowDevFreeFlight = false;
        public KeyCode devToggleKey = KeyCode.F8;

        [Header("飞行机动参数（对齐《黑神话：悟空》御风掠山手感）")]
        public float summonDuration = 0.38f;
        public float summonLiftSpeed = 13.5f;
        public float cruiseSpeed = 17.5f;
        public float boostSpeed = 31.0f;
        public float verticalClimbSpeed = 11.5f;
        public float diveDownSpeed = 21.0f;
        public float diveForwardSpeed = 22.0f;
        public float acceleration = 32f;
        public float turnSmooth = 10.5f;
        // 前推方向时跟随镜头俯仰自然爬升/掠降
        public bool enableCameraPitchAssist = true;
        public float pitchAssistDeadzone = 0.14f;
        public float pitchAssistCruiseVert = 10.5f;
        public float pitchAssistBoostVert = 15.5f;

        [Header("乘云姿态微倾与翻头上云（无需改骨骼资产即可获得踏云破风感）")]
        public float cruiseForwardTilt = 12f;
        public float boostForwardTilt = 23f;
        public float maxBankAngle = 32f;
        [Range(0f, 32f)] public float cloudRideSideYaw = 24f;

        [Header("落云震地（空中按攻击/重击键触发 AoE 开怪落地）")]
        public float slamDownSpeed = 38f;
        public float slamRadius = 6.2f;
        public float slamDamage = 36f;
        public float slamDamagePerSpiritLight = 3f;
        public float slamKnockback = 12f;

        [Header("云力与灵光成长")]
        public float baseMaxCloudPower = 100f;
        public float powerPerSpiritLight = 15f;
        public int maxSpiritLightCap = 20;
        public float cruiseDrainPerSec = 5.5f;
        public float boostDrainPerSec = 22f;
        public float windOverCeilingDrainPerSec = 34f;
        public float groundRegenPerSec = 38f;
        public float windForceLandSeconds = 3.2f;

        [Header("云团视觉（留空自动生成三层柔边粒子祥云；可拖入正式体积云 Prefab 替换）")]
        public GameObject customCloudPrefab;
        public float footExtraOffsetY = 0.025f;

        public static CloudSomersaultController Instance { get; private set; }
        public static event Action<CloudFlightState> StateChanged;
        public static event Action<Vector3, float> SlamLanded;

        public CloudFlightState State => state;
        public bool IsFlying => state != CloudFlightState.Grounded;
        public float CloudPower => cloudPower;
        public float MaxCloudPower => ComputeMaxCloudPower();
        public float CloudPower01 => MaxCloudPower > 0.01f ? Mathf.Clamp01(cloudPower / MaxCloudPower) : 0f;
        public bool IsInWindWarning => inWindWarning;
        public float WindWarningRatio => Mathf.Clamp01(windOverTime / Mathf.Max(0.2f, windForceLandSeconds));
        public FlightZonePolicy CurrentPolicy => currentPolicy;
        public float CurrentPitch => currentPitch;
        public float CurrentBank => currentBank;
        public float CurrentRideYaw => currentRideYaw;
        public float CurrentHoverBob => currentHoverBob;
        public float SummonFlipAngle => summonFlipAngle;
        public Vector3 FlightVelocity => flightVelocity;
        public float HorizontalSpeed => new Vector2(flightVelocity.x, flightVelocity.z).magnitude;
        public float HorizontalSpeed01 => Mathf.Clamp01(HorizontalSpeed / Mathf.Max(1f, boostSpeed));
        public float VerticalSpeed => flightVelocity.y;
        public float MeasuredFootLocalY => measuredFootLocalY;

        CloudFlightState state = CloudFlightState.Grounded;
        TravelController travel;
        Motor3D motor;
        CharacterController cc;
        Damageable health;
        Camera mainCam;
        Transform visualTarget;
        Quaternion visualRestLocalRot;
        Vector3 visualRestLocalPos;

        GameObject cloudRoot;
        Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig nimbusRig3A;
        Transform[] cloudBillboards;
        Vector3[] cloudBillboardRestPos;
        float[] cloudBillboardBaseScale;
        float[] cloudBillboardPhase;
        ParticleSystem trailCloudPs;
        static Texture2D softCloudTex;
        static Texture2D softGlowTex;

        Vector3 flightVelocity;
        const float CatchCost = 15f;
        const float CatchDuration = 0.42f;
        float catchRemaining;
        float slamStartedAt;
        public float SlamPoseWeight => state == CloudFlightState.CloudSlamLanding
            ? Mathf.SmoothStep(0f, 1f, (Time.time - slamStartedAt) / 0.13f)
            : catchPose * Mathf.SmoothStep(1f, 0f, (CatchDuration - catchRemaining) / 0.22f);
        float catchPose;
        public float CatchCompression { get; private set; }
        float cloudPower;
        float summonTimer;
        float flightOriginY;
        float windOverTime;
        bool inWindWarning;
        FlightZonePolicy currentPolicy = FlightZonePolicy.FreeFlight;
        float currentCeilingOffsetM = 999f;
        float updraftBonusY;
        float nextToastAt;
        float measuredFootLocalY;
        float currentPitch;
        float currentBank;
        float currentRideYaw;
        float currentHoverBob;
        float summonFlipAngle;
        bool postureNeedsRestore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            travel = GetComponent<TravelController>();
            motor = GetComponent<Motor3D>();
            cc = GetComponent<CharacterController>();
            health = GetComponent<Damageable>();
            ApplyBalanceDefaults();
            cloudPower = ComputeMaxCloudPower();
            CacheVisualPivot();
        }

        void ApplyBalanceDefaults()
        {
            var fb = NineHeavenBalanceCatalog.Flight;
            if (fb == null) return;
            if (fb.baseMaxCloudPower > 1f) baseMaxCloudPower = fb.baseMaxCloudPower;
            if (fb.powerPerSpiritLight >= 0f) powerPerSpiritLight = fb.powerPerSpiritLight;
            if (fb.maxSpiritLightCap > 0) maxSpiritLightCap = fb.maxSpiritLightCap;
            if (fb.cruiseDrainPerSec >= 0f) cruiseDrainPerSec = fb.cruiseDrainPerSec;
            if (fb.boostDrainPerSec >= 0f) boostDrainPerSec = fb.boostDrainPerSec;
            if (fb.windOverCeilingDrainPerSec >= 0f) windOverCeilingDrainPerSec = fb.windOverCeilingDrainPerSec;
            if (fb.groundRegenPerSec > 0f) groundRegenPerSec = fb.groundRegenPerSec;
            if (fb.slamBaseDamage > 0f) slamDamage = fb.slamBaseDamage;
            if (fb.slamDamagePerSpiritLight >= 0f) slamDamagePerSpiritLight = fb.slamDamagePerSpiritLight;
            if (fb.slamRadius > 0.5f) slamRadius = fb.slamRadius;
        }

        int GetEffectiveSpiritLightCount()
        {
            int raw = Mathf.Max(
                UnifiedSaveManager.Current.growth.spiritLightCount,
                Inventory.CountOf(401));
            return Mathf.Clamp(raw, 0, Mathf.Max(1, maxSpiritLightCap));
        }

        void CacheVisualPivot()
        {
            if (travel != null && travel.visualPivot != null && travel.visualPivot != transform)
            {
                visualTarget = travel.visualPivot;
                visualRestLocalRot = visualTarget.localRotation;
                visualRestLocalPos = visualTarget.localPosition;
            }
            else
            {
                var smr = GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null && smr.transform != transform)
                {
                    visualTarget = smr.transform.parent != null && smr.transform.parent != transform
                        ? smr.transform.parent
                        : smr.transform;
                    visualRestLocalRot = visualTarget.localRotation;
                    visualRestLocalPos = visualTarget.localPosition;
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreVisualTilt();
            if (travel != null) travel.ExternalMovementOverride = false;
            if (cloudRoot != null) Destroy(cloudRoot);
        }

        public float ComputeMaxCloudPower()
        {
            return baseMaxCloudPower + GetEffectiveSpiritLightCount() * powerPerSpiritLight;
        }

        public float ComputeSlamDamage()
        {
            return slamDamage + GetEffectiveSpiritLightCount() * slamDamagePerSpiritLight;
        }

        public bool IsCloudUnlocked()
        {
            return allowDevFreeFlight || UnifiedSaveManager.HasAbility("cloudSomersault");
        }

        public void ToggleDevFlightOverride()
        {
            allowDevFreeFlight = !allowDevFreeFlight;
            Toast.Show(allowDevFreeFlight ? "已开启筋斗云试飞模式（按 C 腾云）" : "已关闭筋斗云试飞模式", 2.0f);
        }

        public void ApplyUpdraft(float upwardSpeed, float powerBonus)
        {
            updraftBonusY = Mathf.Max(updraftBonusY, upwardSpeed);
            cloudPower = Mathf.Min(MaxCloudPower, cloudPower + Mathf.Max(0f, powerBonus));
        }

        void Update()
        {
            if ((NineHeavenDevSandbox.PlaytestFullAccessEnabled
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                || true
#endif
                ) && Input.GetKeyDown(devToggleKey) && !MainMenu.IsOpen)
            {
                ToggleDevFlightOverride();
            }
            if (NineHeavenDevSandbox.PlaytestFullAccessEnabled && !allowDevFreeFlight)
                allowDevFreeFlight = true;
            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (health != null && !health.IsAlive))
            {
                if (IsFlying && health != null && !health.IsAlive)
                    ForceDismount(false);
                return;
            }

            if (mainCam == null) mainCam = Camera.main;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (state == CloudFlightState.Grounded)
            {
                if (postureNeedsRestore) SmoothRestorePosture(dt);

                float maxP = MaxCloudPower;
                if (cloudPower < maxP)
                    cloudPower = Mathf.Min(maxP, cloudPower + groundRegenPerSec * dt);

                if (Input.GetKeyDown(toggleCloudKey) || Input.GetKeyDown(KeyCode.JoystickButton8))
                    TrySummonCloud();
                return;
            }

            if (Input.GetKeyDown(toggleCloudKey) || Input.GetKeyDown(KeyCode.JoystickButton8))
            {
                if (HandleCloudToggle()) return;
            }

            // 坚持不做空战：空中按攻击/重击键（含手柄 X/□）立即触发「落云震地」
            if (state != CloudFlightState.SummonCloud && state != CloudFlightState.CloudSlamLanding
                && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.JoystickButton2)))
            {
                BeginSlamLanding();
                return;
            }

            TickFlightState(dt);
            UpdateCloudVisualAndTilt(dt);
            updraftBonusY = 0f;
        }

        public bool TrySummonCloud()
        {
            if (IsFlying) return false;
            if (!IsCloudUnlocked())
            {
                ShowThrottledToast("古禁未解 · 击败九重终局巨灵神后方可唤回筋斗云");
                return false;
            }

            currentPolicy = CloudFlightRuleResolver.ResolveCurrentZonePolicy(out currentCeilingOffsetM, out string zoneHint);
            if (!allowDevFreeFlight && currentPolicy == FlightZonePolicy.NoFly)
            {
                ShowThrottledToast(string.IsNullOrEmpty(zoneHint) ? "此地禁空，无法唤出筋斗云" : zoneHint);
                return false;
            }

            if (cloudPower < 15f)
            {
                ShowThrottledToast("云力不足，稍作调息再唤筋斗云");
                return false;
            }

            if (travel != null) travel.ExternalMovementOverride = true;
            if (motor != null) { motor.StopDash(); motor.ClearImpulse(); motor.SetPlanar(Vector3.zero); }

            measuredFootLocalY = MeasureFootLocalY();
            flightOriginY = transform.position.y;
            windOverTime = 0f;
            inWindWarning = false;
            summonTimer = summonDuration;
            summonFlipAngle = 0f;
            currentPitch = 0f;
            currentBank = 0f;
            Vector3 launchFwd = mainCam != null
                ? new Vector3(mainCam.transform.forward.x, 0f, mainCam.transform.forward.z).normalized
                : transform.forward;
            if (launchFwd.sqrMagnitude < 0.001f) launchFwd = transform.forward;
            transform.rotation = Quaternion.LookRotation(launchFwd, Vector3.up);
            flightVelocity = launchFwd * (cruiseSpeed * 0.48f) + Vector3.up * summonLiftSpeed;

            EnsureCloudVisual(true);
            if (nimbusRig3A != null) nimbusRig3A.ResetTrails();
            if (!Sfx.PlayTraversalCue(Sfx.TrvCloudMountBurst, 0.78f))
                Sfx.Skill();
            Vector3 footWorld = transform.TransformPoint(new Vector3(0f, measuredFootLocalY, 0f));
            CloudFx.SpawnNimbusMist(footWorld, CloudFx.NimbusMotion.Gather);
            SetState(CloudFlightState.SummonCloud);
            return true;
        }

        bool HandleCloudToggle()
        {
            if (state != CloudFlightState.CloudSlamLanding)
            {
                ForceDismount(false);
                var respawn = GetComponent<Zaomeng.PlayerRespawn>();
                if (respawn) respawn.BeginCloudDrop();
                return true;
            }

            // A failed catch must still simulate the descent this frame.
            currentPolicy = CloudFlightRuleResolver.ResolveCurrentZonePolicy(out currentCeilingOffsetM, out _);
            if ((!allowDevFreeFlight && currentPolicy == FlightZonePolicy.NoFly) || IsNearGround(0.45f))
                return false;
            if (cloudPower <= CatchCost)
            {
                ShowThrottledToast("云力不足，接云后需留有余力");
                return false;
            }

            cloudPower -= CatchCost;
            catchPose = SlamPoseWeight;
            catchRemaining = CatchDuration;
            flightVelocity = transform.forward * (cruiseSpeed * 0.32f) + Vector3.up * 2.2f;
            SetState(CloudFlightState.CloudCruise);
            EnsureCloudVisual(true);
            if (nimbusRig3A != null) nimbusRig3A.ResetTrails();
            Vector3 foot = transform.TransformPoint(Vector3.up * measuredFootLocalY);
            CloudFx.SpawnNimbusMist(foot, CloudFx.NimbusMotion.Catch);
            Sfx.PlayTraversalCue(Sfx.TrvCloudMountBurst, 0.62f);
            return true;
        }

        void ResetCatch()
        {
            catchRemaining = CatchCompression = catchPose = 0f;
        }

        void BeginSlamLanding()
        {
            ResetCatch();
            if (nimbusRig3A != null) nimbusRig3A.PauseTrails();
            EnsureCloudVisual(false);
            slamStartedAt = Time.time;
            SetState(CloudFlightState.CloudSlamLanding);
            flightVelocity = Vector3.down * slamDownSpeed;
            if (!Sfx.PlayTraversalCue(Sfx.TrvCloudDiveWhoosh, 0.80f))
                Sfx.HeavyHit();
            CloudFx.SpawnNimbusMist(transform.position, CloudFx.NimbusMotion.Release);
        }

        void TickFlightState(float dt)
        {
            currentPolicy = CloudFlightRuleResolver.ResolveCurrentZonePolicy(out currentCeilingOffsetM, out string zoneHint);
            if (!allowDevFreeFlight && currentPolicy == FlightZonePolicy.NoFly)
            {
                ShowThrottledToast(string.IsNullOrEmpty(zoneHint) ? "进入禁空区，筋斗云已收起" : zoneHint);
                ForceDismount(false);
                return;
            }

            if (state == CloudFlightState.SummonCloud)
            {
                summonTimer -= dt;
                float p = 1f - Mathf.Clamp01(summonTimer / Mathf.Max(0.05f, summonDuration));
                float eased = p * p * (3f - 2f * p);
                summonFlipAngle = eased * 360f;
                MoveCharacter(flightVelocity * dt);
                flightVelocity.y = Mathf.Lerp(flightVelocity.y, 1.8f, dt * 4.5f);
                if (summonTimer <= 0f)
                {
                    summonFlipAngle = 0f;
                    SetState(CloudFlightState.CloudCruise);
                }
                return;
            }

            if (state == CloudFlightState.CloudSlamLanding)
            {
                CollisionFlags flags = MoveCharacter(Vector3.down * slamDownSpeed * dt);
                if ((flags & CollisionFlags.Below) != 0 || IsNearGround(0.45f))
                {
                    ExecuteSlamImpact();
                    ForceDismount(true);
                }
                return;
            }

            Vector3 moveDir = ReadCameraRelativePlanarInput();
            bool wantAscend = Input.GetKey(ascendKey) || Input.GetKey(KeyCode.JoystickButton0);
            bool wantDescend = Input.GetKey(descendKey) || Input.GetKey(KeyCode.JoystickButton9);
            bool wantBoost = (Input.GetKey(boostKey) || Input.GetKey(KeyCode.JoystickButton1)) && moveDir.sqrMagnitude > 0.01f && cloudPower > 4f;

            if (wantDescend && !wantAscend)
                SetState(CloudFlightState.CloudDive);
            else if (wantBoost)
                SetState(CloudFlightState.CloudBoost);
            else
                SetState(CloudFlightState.CloudCruise);

            float speedBonus = 1f + SpellTalentCatalog.Rank(SpellTalentId.CloudSwift) * 0.15f;
            float targetHorizSpeed = (state == CloudFlightState.CloudBoost ? boostSpeed
                                   : (state == CloudFlightState.CloudDive ? diveForwardSpeed : cruiseSpeed)) * speedBonus;
            Vector3 desiredVel = moveDir * targetHorizSpeed;

            float vert = 0f;
            if (state == CloudFlightState.CloudDive) vert = -diveDownSpeed;
            else if (wantAscend) vert = verticalClimbSpeed;
            else if (enableCameraPitchAssist && mainCam != null && moveDir.sqrMagnitude > 0.15f)
            {
                // 朝镜头前进时顺势仰角爬山/俯角掠谷，无需死按空格；横移或倒飞时保持平飞
                Vector3 camPlanarFwd = mainCam.transform.forward;
                camPlanarFwd.y = 0f;
                float fwdAlign = camPlanarFwd.sqrMagnitude > 0.001f
                    ? Mathf.Clamp01(Vector3.Dot(moveDir.normalized, camPlanarFwd.normalized))
                    : 0f;
                float camSin = mainCam.transform.forward.y;
                if (fwdAlign > 0.45f && Mathf.Abs(camSin) > pitchAssistDeadzone)
                {
                    float normPitch = Mathf.Sign(camSin) * Mathf.Clamp01((Mathf.Abs(camSin) - pitchAssistDeadzone) / (0.72f - pitchAssistDeadzone));
                    float maxAssist = state == CloudFlightState.CloudBoost ? pitchAssistBoostVert : pitchAssistCruiseVert;
                    vert = normPitch * maxAssist * fwdAlign;
                }
            }
            vert += updraftBonusY;
            desiredVel.y = vert;

            // 贴山体动态限高：测脚下山坡真实净空，顺山势一路飞上山顶不再被起飞谷底高度锁死
            float clearance = MeasureGroundClearance();
            float effCeiling = Mathf.Max(currentCeilingOffsetM, 26f);
            bool overCeiling = !allowDevFreeFlight && currentPolicy == FlightZonePolicy.RestrictedWind
                               && clearance > effCeiling;
            inWindWarning = overCeiling;
            if (overCeiling)
            {
                windOverTime += dt;
                desiredVel.y = Mathf.Min(desiredVel.y, -4.5f);
                desiredVel.x += Mathf.Sin(Time.time * 22f) * 2.8f;
                cloudPower -= windOverCeilingDrainPerSec * dt;
                if (windOverTime >= windForceLandSeconds)
                {
                    ShowThrottledToast("高空罡风太烈，被迫降落！");
                    ForceDismount(false);
                    return;
                }
            }
            else
            {
                windOverTime = Mathf.Max(0f, windOverTime - dt * 1.5f);
                float drain = state == CloudFlightState.CloudBoost ? boostDrainPerSec
                            : (state == CloudFlightState.CloudDive ? cruiseDrainPerSec * 0.4f : cruiseDrainPerSec);
                float endureMul = Mathf.Max(0.4f, 1f - SpellTalentCatalog.Rank(SpellTalentId.CloudEndure) * 0.18f);
                cloudPower -= drain * endureMul * dt;
            }

            if (motor != null) motor.SetPlanar(Vector3.zero);
            flightVelocity = Vector3.MoveTowards(flightVelocity, desiredVel, acceleration * dt);
            CollisionFlags moveFlags = MoveCharacter(flightVelocity * dt);

            Vector3 horiz = new Vector3(flightVelocity.x, 0f, flightVelocity.z);
            if (horiz.sqrMagnitude > 0.25f)
            {
                Quaternion targetRot = Quaternion.LookRotation(horiz.normalized, Vector3.up);
                float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, targetRot.eulerAngles.y);
                float steerRight = moveDir.sqrMagnitude > 0.04f ? Vector3.Dot(moveDir.normalized, transform.right) : 0f;
                float speedMul = Mathf.Lerp(0.55f, state == CloudFlightState.CloudBoost ? 1.18f : 1.0f, HorizontalSpeed01);
                float targetBank = Mathf.Clamp((-yawDelta * 0.52f - steerRight * 22f) * speedMul, -maxBankAngle, maxBankAngle);
                currentBank = Mathf.Lerp(currentBank, targetBank, 1f - Mathf.Exp(-7.8f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-turnSmooth * dt));
            }
            else
            {
                currentBank = Mathf.Lerp(currentBank, 0f, 1f - Mathf.Exp(-6.5f * dt));
            }

            if ((moveFlags & CollisionFlags.Below) != 0 && flightVelocity.y <= 0.1f)
            {
                ForceDismount(false);
                return;
            }

            if (cloudPower <= 0.01f)
            {
                cloudPower = 0f;
                ShowThrottledToast("云力耗尽，筋斗云消散");
                ForceDismount(false);
            }
        }

        void ExecuteSlamImpact()
        {
            Vector3 origin = transform.position;
            if (!Sfx.PlayTraversalCue(Sfx.TrvCloudSlamImpact, 0.88f))
                Sfx.HeavyHit();
            CloudFx.SpawnNimbusMist(origin, CloudFx.NimbusMotion.Land);

            int slamRank = SpellTalentCatalog.Rank(SpellTalentId.CloudSlam);
            float effSlamRadius = slamRadius + slamRank * 1.2f;
            float slamTalMul = 1f + slamRank * 0.25f;
            bool hasOpener = SpellTalentCatalog.Has(SpellTalentId.CloudOpener);
            int hitEnemies = 0;

            var cols = Physics.OverlapSphere(origin, effSlamRadius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                var dmg = col.GetComponentInParent<Damageable>();
                if (dmg == null || dmg == health || !dmg.IsAlive) continue;

                Vector3 away = dmg.transform.position - origin;
                away.y = 0f;
                Vector3 dir = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                float mult = Progress.DamageMultiplier * slamTalMul;
                float finalDmg = ComputeSlamDamage() * mult;
                var info = new DamageInfo(finalDmg, dmg.transform.position + Vector3.up * 0.8f, dir * slamKnockback, gameObject, true);
                dmg.TakeDamage(info);
                hitEnemies++;

                if (hasOpener)
                {
                    var myth = col.GetComponentInParent<Zaomeng.Systems.AI.MythEnemyBase>();
                    if (myth != null && !myth.IsDead) myth.AddPostureDamage(35f, "踏云破阵");
                }
            }

            if (hasOpener && hitEnemies > 0)
                Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance?.AddFocus(90f, silent: true);

            // 落云震地同步震碎周围坛罐与灵蕴箱（0-GC）
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(origin, effSlamRadius + 0.5f, Vector3.down, gameObject);

            SlamLanded?.Invoke(origin, effSlamRadius);
        }

        public void ForceDismount(bool fromSlam)
        {
            if (state == CloudFlightState.Grounded) return;
            ResetCatch();
            SetState(CloudFlightState.Grounded);
            flightVelocity = Vector3.zero;
            summonFlipAngle = 0f;
            inWindWarning = false;
            windOverTime = 0f;
            postureNeedsRestore = true;
            if (nimbusRig3A != null) nimbusRig3A.PauseTrails();
            EnsureCloudVisual(false);

            if (motor != null)
            {
                motor.SetPlanar(Vector3.zero);
                motor.ClearImpulse();
                motor.SnapToGround();
            }
            if (travel != null)
                travel.ExternalMovementOverride = false;

            if (!fromSlam)
                CloudFx.SpawnNimbusMist(transform.position, CloudFx.NimbusMotion.Release);
        }

        CollisionFlags MoveCharacter(Vector3 delta)
        {
            if (cc != null && cc.enabled)
                return cc.Move(delta);
            transform.position += delta;
            return CollisionFlags.None;
        }

        bool IsNearGround(float dist)
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, dist + 0.3f,
                ~0, QueryTriggerInteraction.Ignore);
        }

        float MeasureGroundClearance()
        {
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 75f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != null && !hit.transform.IsChildOf(transform))
                    return Mathf.Max(0f, hit.distance - 0.25f);
            }
            return Mathf.Max(0f, transform.position.y - flightOriginY);
        }

        Vector3 ReadCameraRelativePlanarInput()
        {
            float h = 0f, v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f)
            {
                float jh = Input.GetAxisRaw("Horizontal");
                float jv = Input.GetAxisRaw("Vertical");
                if (Mathf.Abs(jh) > 0.18f) h = jh;
                if (Mathf.Abs(jv) > 0.18f) v = jv;
            }

            Vector3 fwd = mainCam != null ? mainCam.transform.forward : transform.forward;
            Vector3 right = mainCam != null ? mainCam.transform.right : transform.right;
            fwd.y = 0f; right.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) fwd.Normalize(); else fwd = Vector3.forward;
            if (right.sqrMagnitude > 0.001f) right.Normalize(); else right = Vector3.right;

            Vector3 dir = fwd * v + right * h;
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        /// <summary>精准定位角色脚底本地 Y（优先使用 CharacterController 胶囊底端，避免武器/特效干扰）。</summary>
        float MeasureFootLocalY()
        {
            if (cc != null)
                return (cc.bounds.min.y - transform.position.y) + footExtraOffsetY;
            return footExtraOffsetY;
        }

        void EnsureCloudVisual(bool active)
        {
            if (!active)
            {
                if (trailCloudPs != null) trailCloudPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (cloudRoot != null) cloudRoot.SetActive(false);
                return;
            }

            if (cloudRoot == null)
            {
                var vfx3a = Zaomeng.Systems.Combat.Vfx3ARegistry.Resolve(customCloudPrefab, Zaomeng.Systems.Combat.Vfx3ARegistry.KeyCloudNimbus);
                if (vfx3a != null)
                {
                    cloudRoot = Instantiate(vfx3a, transform);
                }
                else
                {
                    cloudRoot = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.CreateCloudNimbus3A(transform);
                    if (cloudRoot != null)
                        nimbusRig3A = cloudRoot.GetComponent<Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig>();
                    else
                        cloudRoot = BuildVolumetricInkCloudRig();
                }
            }

            cloudRoot.SetActive(true);
            cloudRoot.transform.localPosition = new Vector3(0f, measuredFootLocalY, 0f);

            if (trailCloudPs != null) trailCloudPs.Play(true);
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// 圆润蓬松写实筋斗云（复用 Zaomeng/SoftSmokeParticle + SoftAdditiveParticle）：
        /// 1) 14 片圆润积云团居中托住双脚（暖玉白受光顶 + 柔白圆边 + 淡青阴影腹 + 微暖金气核）；
        /// 2) 移动时自然飘散的轻柔小云粒拖尾（去除了人工感重的几何光带）。
        /// </summary>
        GameObject BuildVolumetricInkCloudRig()
        {
            EnsureCloudTextures();

            var root = new GameObject("CloudSomersault_InkCloudVFX");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, measuredFootLocalY, 0f);

            Shader smokeSh = RuntimeMaterials.PreferredSmokeParticleShader;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;

            var upperMat = new Material(smokeSh);
            upperMat.mainTexture = softCloudTex;
            Vfx.ApplyColor(upperMat, new Color(0.94f, 0.96f, 0.98f, 0.90f));

            var midMat = new Material(smokeSh);
            midMat.mainTexture = softCloudTex;
            Vfx.ApplyColor(midMat, new Color(0.92f, 0.93f, 0.90f, 0.80f));

            var lowerMat = new Material(smokeSh);
            lowerMat.mainTexture = softCloudTex;
            Vfx.ApplyColor(lowerMat, new Color(0.72f, 0.80f, 0.84f, 0.72f));

            var rimMistMat = new Material(addSh);
            rimMistMat.mainTexture = softGlowTex;
            Vfx.ApplyColor(rimMistMat, new Color(0.76f, 0.82f, 0.88f, 0.09f));

            // 1. 14 片圆润蓬松积云团（居中托住双脚，圆团云朵轮廓，绝非尖头箭头形）
            Vector3[] offsets =
            {
                // 内核蓬松云顶（0..4，暖玉白受光层）
                new Vector3( 0.00f,  0.06f,  0.04f), // 主云芯
                new Vector3(-0.32f,  0.03f,  0.14f), // 左前云瓣
                new Vector3( 0.34f,  0.04f,  0.10f), // 右前云瓣
                new Vector3(-0.28f,  0.02f, -0.20f), // 左后云瓣
                new Vector3( 0.30f,  0.02f, -0.18f), // 右后云瓣
                // 外缘自然圆润云团轮廓（5..9，柔白过渡层）
                new Vector3( 0.04f,  0.00f,  0.40f), // 前圆缘
                new Vector3(-0.56f, -0.02f, -0.02f), // 左圆缘
                new Vector3( 0.58f, -0.01f, -0.04f), // 右圆缘
                new Vector3(-0.08f, -0.02f, -0.42f), // 后圆缘左
                new Vector3( 0.24f, -0.03f, -0.36f), // 后圆缘右
                // 底部淡青体积暗影承托（10..12，增加厚实棉花团立体感）
                new Vector3( 0.00f, -0.16f,  0.02f), // 底腹中心
                new Vector3(-0.34f, -0.15f, -0.06f), // 底腹左
                new Vector3( 0.34f, -0.15f, -0.04f), // 底腹右
                // 脚底微暖仙金气核（13）
                new Vector3( 0.00f,  0.07f,  0.04f)
            };
            float[] scales =
            {
                1.08f, 0.94f, 0.96f, 0.92f, 0.90f,
                0.86f, 0.84f, 0.86f, 0.88f, 0.78f,
                1.22f, 0.98f, 0.98f,
                0.92f
            };

            cloudBillboards = new Transform[offsets.Length];
            cloudBillboardRestPos = offsets;
            cloudBillboardBaseScale = scales;
            cloudBillboardPhase = new float[offsets.Length];

            for (int i = 0; i < offsets.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "CloudWisp_" + i;
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = offsets[i];
                q.transform.localScale = Vector3.one * scales[i];

                var mr = q.GetComponent<Renderer>();
                mr.sharedMaterial = i == 13 ? rimMistMat
                                  : (i >= 10 ? lowerMat : (i >= 5 ? midMat : upperMat));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                cloudBillboards[i] = q.transform;
                cloudBillboardPhase[i] = i * 1.17f;
            }

            // 2. 飞行移动时自然飘散的轻柔小云粒拖尾（纯云絮粒子，无塑料发光条带）
            var trailGo = new GameObject("StreamTailCloud");
            trailGo.transform.SetParent(root.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, -0.04f, -0.18f);
            trailCloudPs = trailGo.AddComponent<ParticleSystem>();
            trailCloudPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var trailMain = trailCloudPs.main;
            trailMain.playOnAwake = false;
            trailMain.simulationSpace = ParticleSystemSimulationSpace.World;
            trailMain.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            trailMain.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.35f);
            trailMain.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            trailMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            trailMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.94f, 0.96f, 0.98f, 0.44f),
                new Color(0.80f, 0.87f, 0.89f, 0.30f));
            trailMain.maxParticles = 96;

            var trailEmit = trailCloudPs.emission;
            trailEmit.rateOverTime = 0f;
            trailEmit.rateOverDistance = 2.4f;

            var trailShape = trailCloudPs.shape;
            trailShape.shapeType = ParticleSystemShapeType.Box;
            trailShape.scale = new Vector3(0.95f, 0.18f, 0.45f);

            var trailRot = trailCloudPs.rotationOverLifetime;
            trailRot.enabled = true;
            trailRot.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);

            var trailCol = trailCloudPs.colorOverLifetime;
            trailCol.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.94f, 0.96f, 0.98f), 0f), new GradientColorKey(new Color(0.78f, 0.86f, 0.88f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.50f, 0.16f), new GradientAlphaKey(0.28f, 0.6f), new GradientAlphaKey(0f, 1f) });
            trailCol.color = g;

            var trailSize = trailCloudPs.sizeOverLifetime;
            trailSize.enabled = true;
            trailSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.68f), new Keyframe(0.45f, 1.05f), new Keyframe(1f, 1.42f)));

            var trailRend = trailGo.GetComponent<ParticleSystemRenderer>();
            var psMat = new Material(smokeSh) { mainTexture = softCloudTex };
            Vfx.ApplyColor(psMat, Color.white);
            trailRend.material = psMat;
            trailRend.sortingOrder = 1;

            return root;
        }

        static void EnsureCloudTextures()
        {
            if (softCloudTex == null)
            {
                const int sz = 128;
                softCloudTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float radial = 1f - SmoothEdge(0.24f, 0.96f, r);

                    float n1 = Mathf.PerlinNoise(x * 0.044f + 3.1f, y * 0.044f + 7.4f);
                    float n2 = Mathf.PerlinNoise(x * 0.105f + 13.7f, y * 0.105f + 2.9f);
                    float wisp = Mathf.Clamp01(n1 * 0.70f + n2 * 0.30f);

                    float alpha = Mathf.Clamp01(radial * Mathf.Lerp(0.66f, 1.28f, wisp));
                    alpha = SmoothEdge(0.05f, 0.84f, alpha);
                    // 顶部受光偏暖白，底部略带体积暗面，叠在一起呈棉花云团立体感
                    float shade = Mathf.Lerp(0.74f, 1.0f, Mathf.Clamp01((v + 1f) * 0.5f * 0.72f + wisp * 0.28f));
                    px[y * sz + x] = new Color(shade, shade * 0.99f, shade * 0.96f, alpha);
                }
                softCloudTex.SetPixels(px);
                softCloudTex.Apply(false, true);
            }

            if (softGlowTex == null)
            {
                const int sz = 64;
                softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                softGlowTex.SetPixels(px);
                softGlowTex.Apply(false, true);
            }
        }

        void UpdateCloudVisualAndTilt(float dt)
        {
            catchRemaining = Mathf.Max(0f, catchRemaining - dt);
            float phase = 1f - catchRemaining / CatchDuration;
            CatchCompression = phase < 0.28f
                ? Mathf.SmoothStep(0f, 1f, phase / 0.28f)
                : Mathf.SmoothStep(1f, 0f, (phase - 0.28f) / 0.72f);
            if (cloudRoot != null && cloudRoot.activeSelf)
            {
                float t = Time.time;
                // 与 WukongActionPerformanceDirector V32 双靴焊死云面共用同一 currentHoverBob * 0.35f，杜绝云团与脚底异步错位打滑！
                cloudRoot.transform.localPosition = new Vector3(0f, measuredFootLocalY + currentHoverBob * 0.35f - 0.065f * CatchCompression, 0f);
                // 与 V32 双脚锁板 IK 保持 1:1 完全相同的云板倾角（bank * 0.34f），确保双靴严丝合缝扎根云面绝不浮空跷脚！
                float deckRoll = currentBank * 0.34f;
                float deckPitch = Mathf.Clamp(-flightVelocity.y * 0.55f, -9f, 10f);
                cloudRoot.transform.localRotation = Quaternion.Euler(deckPitch, 0f, deckRoll);

                float totalSpeed = flightVelocity.magnitude;
                float horizSpeed = new Vector2(flightVelocity.x, flightVelocity.z).magnitude;

                if (nimbusRig3A != null)
                    nimbusRig3A.SetFlightMetrics(state == CloudFlightState.CloudBoost || state == CloudFlightState.CloudDive, totalSpeed, mainCam, state == CloudFlightState.SummonCloud);

                // 让 14 片圆润积云始终面向相机并轻柔翻涌
                if (cloudBillboards != null && mainCam != null)
                {
                    Quaternion camRot = mainCam.transform.rotation;
                    float boostMul = state == CloudFlightState.CloudBoost ? 1.10f : 1.0f;
                    for (int i = 0; i < cloudBillboards.Length; i++)
                    {
                        var bb = cloudBillboards[i];
                        if (bb == null) continue;
                        float ph = cloudBillboardPhase[i];
                        float breath = 1f + Mathf.Sin(t * 2.6f + ph) * 0.07f;
                        float roll = Mathf.Sin(t * 0.9f + ph) * 14f;
                        bb.rotation = camRot * Quaternion.Euler(0f, 0f, roll);
                        bb.localScale = Vector3.one * (cloudBillboardBaseScale[i] * breath * boostMul);
                        bb.localPosition = cloudBillboardRestPos[i] + new Vector3(0f, Mathf.Sin(t * 3.1f + ph) * 0.025f, 0f);
                    }
                }

                if (trailCloudPs != null)
                {
                    var emit = trailCloudPs.emission;
                    emit.rateOverDistance = horizSpeed > 1.2f
                        ? (state == CloudFlightState.CloudBoost ? 4.8f : 2.4f)
                        : 0f;
                }
            }

            float speedRatio = Mathf.Clamp01(new Vector2(flightVelocity.x, flightVelocity.z).magnitude / Mathf.Max(1f, cruiseSpeed));
            bool isSlam = state == CloudFlightState.CloudSlamLanding;
            bool isSummon = state == CloudFlightState.SummonCloud;
            float climbTilt = Mathf.Clamp(-flightVelocity.y * 0.95f, -14f, 16f);
            float wantPitch = isSlam ? 30f
                            : (state == CloudFlightState.CloudBoost ? boostForwardTilt + climbTilt * 0.45f
                            : (state == CloudFlightState.CloudDive ? 25f : cruiseForwardTilt * speedRatio + climbTilt * 0.65f));
            float wantYaw = (isSlam || isSummon) ? 0f : cloudRideSideYaw;
            float wantBob = (isSlam || isSummon) ? 0f : Mathf.Sin(Time.time * 3.1f) * 0.032f;

            currentPitch = Mathf.Lerp(currentPitch, wantPitch, 1f - Mathf.Exp(-7.5f * dt));
            currentRideYaw = Mathf.Lerp(currentRideYaw, wantYaw, 1f - Mathf.Exp(-6.5f * dt));
            currentHoverBob = Mathf.Lerp(currentHoverBob, wantBob, 1f - Mathf.Exp(-8f * dt));

            // 当全身 91 骨演出导演器在场时，由 Order 130 直接在骨骼层做「踏云而行」冲浪姿 + 360° 筋斗翻 + 压弯侧倾，
            // visualPivot 严格保持纯水平偏航（杜绝 360° 翻滚时欧拉万向锁反拧 V4 角色朝向！）
            bool handledByActionDirector = Zaomeng.Systems.Combat.WukongActionPerformanceDirector.Instance != null;
            if (visualTarget != null)
            {
                if (handledByActionDirector)
                {
                    float yawOff = travel != null ? travel.modelYawOffset : 0f;
                    visualTarget.localRotation = Quaternion.Euler(0f, yawOff, 0f);
                    visualTarget.localPosition = visualRestLocalPos;
                    postureNeedsRestore = false;
                }
                else
                {
                    postureNeedsRestore = true;
                    float effectivePitch = isSummon ? summonFlipAngle : currentPitch;
                    visualTarget.localRotation = visualRestLocalRot * Quaternion.Euler(effectivePitch, currentRideYaw, currentBank);
                    visualTarget.localPosition = visualRestLocalPos + new Vector3(0f, currentHoverBob, 0f);
                }
            }
        }

        void SmoothRestorePosture(float dt)
        {
            if (visualTarget == null)
            {
                postureNeedsRestore = false;
                return;
            }
            float k = 1f - Mathf.Exp(-12f * dt);
            currentPitch = Mathf.Lerp(currentPitch, 0f, k);
            currentBank = Mathf.Lerp(currentBank, 0f, k);
            currentRideYaw = Mathf.Lerp(currentRideYaw, 0f, k);
            currentHoverBob = Mathf.Lerp(currentHoverBob, 0f, k);

            if (Mathf.Abs(currentPitch) < 0.08f && Mathf.Abs(currentBank) < 0.08f
                && Mathf.Abs(currentRideYaw) < 0.08f && Mathf.Abs(currentHoverBob) < 0.002f)
            {
                RestoreVisualTilt();
                return;
            }

            visualTarget.localRotation = visualRestLocalRot * Quaternion.Euler(currentPitch, currentRideYaw, currentBank);
            visualTarget.localPosition = visualRestLocalPos + new Vector3(0f, currentHoverBob, 0f);
        }

        void RestoreVisualTilt()
        {
            currentPitch = 0f;
            currentBank = 0f;
            currentRideYaw = 0f;
            currentHoverBob = 0f;
            postureNeedsRestore = false;
            if (visualTarget != null)
            {
                visualTarget.localRotation = visualRestLocalRot;
                visualTarget.localPosition = visualRestLocalPos;
            }
        }

        void SetState(CloudFlightState next)
        {
            if (state == next) return;
            state = next;
            StateChanged?.Invoke(state);
        }

        void ShowThrottledToast(string msg)
        {
            if (Time.time < nextToastAt) return;
            nextToastAt = Time.time + 2.0f;
            Toast.Show(msg, 2.0f);
        }
    }
}
