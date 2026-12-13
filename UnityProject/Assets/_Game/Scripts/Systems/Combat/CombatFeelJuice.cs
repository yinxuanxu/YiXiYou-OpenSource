using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Flight;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 解耦电影级打击感引擎（绝不修改主脑 Camera 核心脚本）：
    /// - 分级命中顿帧（Hitstop：轻击 0.025s / 重击 0.050s / 破防 0.075s + Boss 破防短慢镜共振）；
    /// - 方向性镜头微震（在 LateUpdate 叠加可逆位移并在下帧干净归零，零累积漂移）；
    /// - 绝对安全时间缩放保护：严格使用 unscaledDeltaTime，尊重暂停模态，OnDisable / OnDestroy 自动归位 Time.timeScale = 1f。
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class CombatFeelJuice : MonoBehaviour
    {
        public static CombatFeelJuice Instance { get; private set; }

        /// <summary>
        /// 供主会话 URP 全屏后处理（Volume / RenderFeature）订阅的 3A 瞬态冲击信号：
        /// 参数：(intensity 0..1, durationSec, isBossOrParryFlash) — 可直接驱动径向模糊 / 色散 / 水墨反色闪帧。
        /// </summary>
        public static event System.Action<float, float, bool> ImpactScreenFxRequested;

        float hitstopRemaining;
        float slowmoRemaining;
        float slowmoScale = 1f;
        bool controllingTimeScale;

        float shakeAmplitude;
        float shakeDuration;
        float shakeTimer;
        Vector3 shakeBiasDir;
        Vector3 appliedCamOffset;
        Camera lastShakenCam;
        Camera cachedMainCam;
        float nextCamResolveAt;
        float fovKickCurrent;
        float fovKickTarget;

        public bool IsTimeModified => controllingTimeScale;
        public static float ActiveFovKick => Instance != null ? Instance.fovKickCurrent : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            ImpactScreenFxRequested = null;
        }

        public static CombatFeelJuice EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CombatFeelJuice>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CombatFeelJuice>();
            return Instance;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            Instance = this;
            CombatEventBus.OnEnemyStaggered += HandleEnemyStaggered;
            CloudSomersaultController.SlamLanded += HandleCloudSlam;
        }

        void OnDisable()
        {
            CombatEventBus.OnEnemyStaggered -= HandleEnemyStaggered;
            CloudSomersaultController.SlamLanded -= HandleCloudSlam;
            RestoreAllSafely();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreAllSafely();
        }

        public static void TriggerLightHit(Vector3 dir)
        {
            var inst = EnsureExists();
            inst.QueueHitstop(0.030f);
            inst.QueueShake(0.048f, 0.11f, dir);
            inst.QueueFovKick(-0.90f);
            GamepadHapticsDirector.PulseLightHit(1);
        }

        public static void TriggerHeavyHit(Vector3 dir)
        {
            var inst = EnsureExists();
            inst.QueueHitstop(0.052f);
            inst.QueueShake(0.115f, 0.19f, dir);
            inst.QueueFovKick(-2.25f);
            GamepadHapticsDirector.PulseHeavyHit();
            ImpactScreenFxRequested?.Invoke(0.32f, 0.07f, false);
        }

        /// <summary>普攻五连五级渐强打击曲线（第 1 式清脆 → 第 3 式旋扫沉厚 → 第 4 式锐刺 → 第 5 式/暴击重爆）。</summary>
        public static void TriggerComboHit(Vector3 dir, int comboIndex, bool isHeavyOrCrit)
        {
            var inst = EnsureExists();
            if (isHeavyOrCrit)
            {
                inst.QueueHitstop(0.054f);
                inst.QueueShake(0.125f, 0.20f, dir);
                inst.QueueFovKick(-2.45f);
                GamepadHapticsDirector.PulseHeavyHit();
                ImpactScreenFxRequested?.Invoke(0.36f, 0.075f, false);
                return;
            }

            int idx = Mathf.Clamp(comboIndex, 0, 4);
            float stop = idx == 0 ? 0.026f : idx == 1 ? 0.030f : idx == 2 ? 0.036f : idx == 3 ? 0.042f : 0.052f;
            float amp = idx == 0 ? 0.040f : idx == 1 ? 0.048f : idx == 2 ? 0.066f : idx == 3 ? 0.082f : 0.115f;
            float dur = idx == 0 ? 0.095f : idx == 1 ? 0.110f : idx == 2 ? 0.135f : idx == 3 ? 0.155f : 0.190f;
            float fov = idx == 0 ? -0.75f : idx == 1 ? -0.95f : idx == 2 ? -1.35f : idx == 3 ? -1.75f : -2.30f;

            inst.QueueHitstop(stop);
            inst.QueueShake(amp, dur, dir);
            inst.QueueFovKick(fov);
            GamepadHapticsDirector.PulseLightHit(idx);
        }

        /// <summary>极限闪避后玩家秒按反击时，立即干净解除子弹时间慢放，保证反击起手零黏滞。</summary>
        public static void CancelSlowmoImmediate()
        {
            if (Instance == null) return;
            Instance.slowmoRemaining = 0f;
            if (Instance.hitstopRemaining <= 0f && Instance.controllingTimeScale && !IsExternallyPaused())
            {
                Time.timeScale = 1f;
                Instance.controllingTimeScale = false;
            }
        }

        /// <summary>三段棍势蓄力劈棍 / 切手变招专属分级顿帧（55–65ms）与镜头微震。</summary>
        public static void TriggerChargedHit(Vector3 dir, int focusTier)
        {
            var inst = EnsureExists();
            int t = Mathf.Clamp(focusTier, 1, 3);
            inst.QueueHitstop(Mathf.Lerp(0.052f, 0.065f, (t - 1) * 0.5f));
            inst.QueueShake(Mathf.Lerp(0.12f, 0.20f, (t - 1) * 0.5f), Mathf.Lerp(0.18f, 0.28f, (t - 1) * 0.5f), dir);
            inst.QueueFovKick(-Mathf.Lerp(2.4f, 3.8f, (t - 1) * 0.5f));
            GamepadHapticsDirector.PulseChargedRelease(t);
            ImpactScreenFxRequested?.Invoke(t >= 3 ? 0.85f : 0.48f, t >= 3 ? 0.11f : 0.08f, t >= 3);
        }

        /// <summary>完美闪避 / 识破瞬间的 0.20s 子弹时间慢放共振 + 广角拉扯。</summary>
        public static void TriggerPerfectDodgeSlowmo()
        {
            var inst = EnsureExists();
            if (IsExternallyPaused()) return;
            inst.slowmoRemaining = Mathf.Max(inst.slowmoRemaining, 0.20f);
            inst.slowmoScale = 0.26f;
            inst.QueueShake(0.060f, 0.14f, Vector3.back);
            inst.QueueFovKick(3.4f);
            GamepadHapticsDirector.PulsePerfectDodge();
            ImpactScreenFxRequested?.Invoke(0.48f, 0.11f, false);
        }

        public static void TriggerStaggerBreak(Vector3 worldPos, bool isBoss)
        {
            var inst = EnsureExists();
            inst.QueueHitstop(isBoss ? 0.075f : 0.055f);
            if (isBoss)
            {
                inst.slowmoRemaining = Mathf.Max(inst.slowmoRemaining, 0.22f);
                inst.slowmoScale = 0.42f;
            }
            inst.QueueShake(isBoss ? 0.20f : 0.13f, isBoss ? 0.30f : 0.22f, Vector3.down);
            inst.QueueFovKick(isBoss ? -4.0f : -2.6f);
            GamepadHapticsDirector.PulseStaggerBreak(isBoss);
            ImpactScreenFxRequested?.Invoke(isBoss ? 1.0f : 0.65f, isBoss ? 0.14f : 0.09f, isBoss);
        }

        public static void TriggerSlamImpact(Vector3 worldPos, bool spawnEffect = true)
        {
            var inst = EnsureExists();
            inst.QueueHitstop(0.060f);
            inst.QueueShake(0.17f, 0.26f, Vector3.down);
            inst.QueueFovKick(-3.2f);
            GamepadHapticsDirector.PulseCloudSlam();
            if (spawnEffect && Vfx3ARegistry.TrySpawnOneShot(null, Vfx3ARegistry.KeyCloudSlam, worldPos, Quaternion.identity, 4.5f) == null)
                Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnCloudSlam3A(worldPos);
            ImpactScreenFxRequested?.Invoke(0.75f, 0.10f, false);
        }

        /// <summary>按 audio_feel_nine_heaven.json 配置数据驱动触发分级顿帧与镜头微震。</summary>
        public static void TriggerDataDriven(float hitstopSec, float cameraShake, Vector3 dir)
        {
            if (hitstopSec <= 0.001f && cameraShake <= 0.001f) return;
            var inst = EnsureExists();
            if (hitstopSec > 0.001f)
                inst.QueueHitstop(Mathf.Clamp(hitstopSec, 0.01f, 0.14f));
            if (cameraShake > 0.001f)
            {
                float scaledAmp = Mathf.Clamp(cameraShake * 0.38f, 0.025f, 0.26f);
                float dur = Mathf.Clamp(0.10f + cameraShake * 0.34f, 0.10f, 0.32f);
                inst.QueueShake(scaledAmp, dur, dir);
            }
        }

        void HandleEnemyStaggered(string monsterId, Vector3 pos, string reason)
        {
            var def = BestiaryCatalog.Get(monsterId);
            bool isBoss = def != null && (def.IsBoss || def.IsMiniBoss);
            TriggerStaggerBreak(pos, isBoss);
        }

        void HandleCloudSlam(Vector3 origin, float radius)
        {
            TriggerSlamImpact(origin, spawnEffect: false);
        }

        void QueueHitstop(float seconds)
        {
            if (IsExternallyPaused()) return;
            hitstopRemaining = Mathf.Max(hitstopRemaining, Mathf.Clamp(seconds, 0.01f, 0.12f));
        }

        void QueueFovKick(float kickDegrees)
        {
            if (Mathf.Abs(kickDegrees) >= Mathf.Abs(fovKickTarget) * 0.7f)
                fovKickTarget = Mathf.Clamp(kickDegrees, -4.5f, 4.5f);
        }

        void QueueShake(float amp, float dur, Vector3 dir)
        {
            if (amp >= shakeAmplitude * 0.7f)
            {
                shakeAmplitude = Mathf.Min(0.28f, Mathf.Max(shakeAmplitude, amp));
                shakeDuration = Mathf.Max(shakeDuration, dur);
                shakeTimer = shakeDuration;
                shakeBiasDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.down;
            }
        }

        static bool IsExternallyPaused()
        {
            return MainMenu.IsOpen || GameFlow.IsPausedModal || InkGoldUI.ShouldPauseWorld;
        }

        void Update()
        {
            // 先撤回上一帧叠加的镜头微震，确保与主脑 Camera 零冲突
            UndoCameraShakeOffset();

            if (IsExternallyPaused())
            {
                hitstopRemaining = 0f;
                slowmoRemaining = 0f;
                controllingTimeScale = false;
                return;
            }

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // 动态战斗 FOV 冲击回弹（快冲慢回，不晕镜头）
            fovKickCurrent = Mathf.Lerp(fovKickCurrent, fovKickTarget, 1f - Mathf.Exp(-24f * udt));
            fovKickTarget = Mathf.MoveTowards(fovKickTarget, 0f, udt * 14f);

            if (hitstopRemaining > 0f)
            {
                hitstopRemaining -= udt;
                Time.timeScale = 0.02f;
                controllingTimeScale = true;
            }
            else if (slowmoRemaining > 0f)
            {
                slowmoRemaining -= udt;
                float k = Mathf.Clamp01(slowmoRemaining / 0.22f);
                Time.timeScale = Mathf.Lerp(1f, slowmoScale, k);
                controllingTimeScale = true;
            }
            else if (controllingTimeScale)
            {
                Time.timeScale = 1f;
                controllingTimeScale = false;
            }
        }

        void LateUpdate()
        {
            if (shakeTimer <= 0f || shakeAmplitude <= 0.001f || IsExternallyPaused()) return;

            if (cachedMainCam == null || !cachedMainCam.isActiveAndEnabled)
            {
                float now = Time.unscaledTime;
                if (now >= nextCamResolveAt)
                {
                    nextCamResolveAt = now + 0.5f;
                    cachedMainCam = Camera.main;
                }
            }
            var cam = cachedMainCam;
            if (cam == null) return;

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            shakeTimer = Mathf.Max(0f, shakeTimer - udt);
            float ratio = shakeDuration > 0.001f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
            float amp = shakeAmplitude * ratio * ratio;

            float nx = (Mathf.PerlinNoise(Time.unscaledTime * 55f, 1.3f) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(4.7f, Time.unscaledTime * 55f) - 0.5f) * 2f;
            Vector3 offset = (cam.transform.right * nx + cam.transform.up * ny) * amp
                           + shakeBiasDir * (amp * 0.35f * Mathf.Sin(Time.unscaledTime * 75f));

            cam.transform.position += offset;
            appliedCamOffset = offset;
            lastShakenCam = cam;

            if (shakeTimer <= 0f)
                shakeAmplitude = 0f;
        }

        void UndoCameraShakeOffset()
        {
            if (lastShakenCam != null && appliedCamOffset.sqrMagnitude > 1e-8f)
                lastShakenCam.transform.position -= appliedCamOffset;
            appliedCamOffset = Vector3.zero;
            lastShakenCam = null;
        }

        void RestoreAllSafely()
        {
            UndoCameraShakeOffset();
            hitstopRemaining = 0f;
            slowmoRemaining = 0f;
            shakeTimer = 0f;
            fovKickCurrent = 0f;
            fovKickTarget = 0f;
            shakeAmplitude = 0f;
            if (controllingTimeScale && !IsExternallyPaused())
                Time.timeScale = 1f;
            controllingTimeScale = false;
        }
    }
}
