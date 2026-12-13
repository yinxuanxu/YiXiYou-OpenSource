using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Zaomeng.Systems.Settings;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》3A 手柄原生 XInput 双马达触觉震动导演（零第三方插件、零每帧 GC、自动安全归零）：
    /// - 在 Windows 平台通过 P/Invoke 自动探测 xinput1_4.dll / xinput1_3.dll / xinput9_1_0.dll，直接驱动手柄
    ///   低频重马达（沉重闷震：破霄重砸 / 立棍落地 / 破防处决 / 筋斗云震地 / 受击）与
    ///   高频脆马达（金铁脆震：轻击五连 / 切手识破 / 棍花弹矢 / 铜头弹反 / 切势轻响）；
    /// - 8 槽预分配零 GC 脉冲混音器 + 持续蓄力共振层，严格遵循 GameSettingsManager.GamepadRumbleIntensity；
    /// - 暂停、切出窗口、禁用或退出时立即下发 (0, 0) 停震，彻底杜绝手柄卡死狂震。
    /// </summary>
    public sealed class GamepadHapticsDirector : MonoBehaviour
    {
        public static GamepadHapticsDirector Instance { get; private set; }

        struct RumblePulse
        {
            public float lowMotor;
            public float highMotor;
            public float duration;
            public float elapsed;
            public bool active;
        }

        const int MaxPulses = 8;
        readonly RumblePulse[] pulses = new RumblePulse[MaxPulses];

        float holdLow;
        float holdHigh;
        float holdUntil;
        ushort lastSentLow;
        ushort lastSentHigh;
        float nextKeepaliveAt;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct XInputVibration
        {
            public ushort LeftMotorSpeed;
            public ushort RightMotorSpeed;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        static extern uint XInputSetState14(uint dwUserIndex, ref XInputVibration pVibration);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputSetState")]
        static extern uint XInputSetState13(uint dwUserIndex, ref XInputVibration pVibration);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")]
        static extern uint XInputSetState910(uint dwUserIndex, ref XInputVibration pVibration);

        static int xinputBackend = -1; // -1=unprobed, 0=none, 14=1.4, 13=1.3, 9=9.1.0
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            xinputBackend = -1;
#endif
        }

        public static GamepadHapticsDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<GamepadHapticsDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<GamepadHapticsDirector>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDisable()
        {
            StopAllImmediately();
        }

        void OnDestroy()
        {
            StopAllImmediately();
            if (Instance == this) Instance = null;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) StopAllImmediately();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) StopAllImmediately();
        }

        void OnApplicationQuit()
        {
            StopAllImmediately();
        }

        public static void Pulse(float lowMotor, float highMotor, float durationSec)
        {
            if (Application.isBatchMode) return;
            if (GameSettingsManager.GamepadRumbleIntensity <= 0.01f) return;
            var inst = EnsureExists();
            inst.EnqueuePulse(Mathf.Clamp01(lowMotor), Mathf.Clamp01(highMotor), Mathf.Clamp(durationSec, 0.025f, 0.65f));
        }

        /// <summary>持续蓄力/棍花等按住态低频细微共振（需在每帧刷新，松开 0.08s 内自动消退）。</summary>
        public static void SetContinuousHold(float lowMotor, float highMotor, float ttlSec = 0.09f)
        {
            if (Application.isBatchMode) return;
            if (GameSettingsManager.GamepadRumbleIntensity <= 0.01f) return;
            var inst = EnsureExists();
            inst.holdLow = Mathf.Clamp01(lowMotor);
            inst.holdHigh = Mathf.Clamp01(highMotor);
            inst.holdUntil = Time.unscaledTime + Mathf.Clamp(ttlSec, 0.03f, 0.25f);
        }

        public static void PulseLightHit(int comboIndex)
        {
            int idx = Mathf.Clamp(comboIndex, 0, 4);
            float low = Mathf.Lerp(0.14f, 0.42f, idx * 0.25f);
            float high = Mathf.Lerp(0.24f, 0.56f, idx * 0.25f);
            float dur = Mathf.Lerp(0.055f, 0.115f, idx * 0.25f);
            Pulse(low, high, dur);
        }

        public static void PulseHeavyHit()
        {
            Pulse(0.62f, 0.45f, 0.14f);
        }

        public static void PulseChargedRelease(int tier)
        {
            int t = Mathf.Clamp(tier, 1, 3);
            if (t >= 3) Pulse(0.95f, 0.72f, 0.26f);
            else if (t == 2) Pulse(0.72f, 0.52f, 0.18f);
            else Pulse(0.46f, 0.36f, 0.12f);
        }

        public static void PulseSeeThrough()
        {
            Pulse(0.58f, 0.96f, 0.20f);
        }

        public static void PulsePerfectDodge()
        {
            Pulse(0.24f, 0.72f, 0.13f);
        }

        public static void PulseStaggerBreak(bool isBoss)
        {
            Pulse(isBoss ? 1.0f : 0.78f, isBoss ? 0.85f : 0.65f, isBoss ? 0.32f : 0.20f);
        }

        public static void PulseCloudSlam()
        {
            Pulse(0.92f, 0.54f, 0.24f);
        }

        public static void PulseDeflect()
        {
            Pulse(0.28f, 0.82f, 0.09f);
        }

        public static void PulseStanceSwitch()
        {
            Pulse(0.12f, 0.38f, 0.055f);
        }

        public static void PulseGourdSip()
        {
            Pulse(0.22f, 0.16f, 0.14f);
        }

        public static void PulsePlayerDamaged(bool heavy)
        {
            Pulse(heavy ? 0.88f : 0.48f, heavy ? 0.42f : 0.24f, heavy ? 0.22f : 0.12f);
        }

        void EnqueuePulse(float low, float high, float dur)
        {
            int slot = -1;
            float lowestEnergy = float.MaxValue;
            for (int i = 0; i < MaxPulses; i++)
            {
                if (!pulses[i].active)
                {
                    slot = i;
                    break;
                }
                float e = pulses[i].lowMotor + pulses[i].highMotor;
                if (e < lowestEnergy)
                {
                    lowestEnergy = e;
                    slot = i;
                }
            }
            if (slot < 0) slot = 0;
            pulses[slot].lowMotor = low;
            pulses[slot].highMotor = high;
            pulses[slot].duration = dur;
            pulses[slot].elapsed = 0f;
            pulses[slot].active = true;
        }

        public void StopAllImmediately()
        {
            for (int i = 0; i < MaxPulses; i++)
                pulses[i].active = false;
            holdLow = 0f;
            holdHigh = 0f;
            holdUntil = -1f;
            SendHardwareVibration(0, 0, force: true);
        }

        void Update()
        {
            if (Application.isBatchMode) return;

            bool blocked = MainMenu.IsOpen || GameFlow.IsPausedModal || InkGoldUI.ShouldPauseWorld;
            float masterScale = blocked ? 0f : Mathf.Clamp01(GameSettingsManager.GamepadRumbleIntensity);

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float outLow = 0f;
            float outHigh = 0f;

            for (int i = 0; i < MaxPulses; i++)
            {
                if (!pulses[i].active) continue;
                pulses[i].elapsed += udt;
                if (pulses[i].elapsed >= pulses[i].duration)
                {
                    pulses[i].active = false;
                    continue;
                }
                float norm = 1f - Mathf.Clamp01(pulses[i].elapsed / Mathf.Max(0.01f, pulses[i].duration));
                // 快速起振 + 平滑收尾包络，手感干脆不发肉
                float env = Mathf.Pow(norm, 0.65f);
                outLow = Mathf.Max(outLow, pulses[i].lowMotor * env);
                outHigh = Mathf.Max(outHigh, pulses[i].highMotor * env);
            }

            if (Time.unscaledTime < holdUntil)
            {
                outLow = Mathf.Max(outLow, holdLow);
                outHigh = Mathf.Max(outHigh, holdHigh);
            }
            else
            {
                holdLow = 0f;
                holdHigh = 0f;
            }

            ushort hwLow = (ushort)Mathf.RoundToInt(Mathf.Clamp01(outLow * masterScale) * 65535f);
            ushort hwHigh = (ushort)Mathf.RoundToInt(Mathf.Clamp01(outHigh * masterScale) * 65535f);

            bool changed = hwLow != lastSentLow || hwHigh != lastSentHigh;
            bool keepalive = (hwLow > 0 || hwHigh > 0) && Time.unscaledTime >= nextKeepaliveAt;
            if (changed || keepalive)
                SendHardwareVibration(hwLow, hwHigh, force: false);
        }

        void SendHardwareVibration(ushort low, ushort high, bool force)
        {
            if (!force && low == lastSentLow && high == lastSentHigh && low == 0 && high == 0)
                return;

            lastSentLow = low;
            lastSentHigh = high;
            nextKeepaliveAt = Time.unscaledTime + 0.12f;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (xinputBackend == 0) return;

            var vib = new XInputVibration
            {
                LeftMotorSpeed = low,
                RightMotorSpeed = high
            };

            if (xinputBackend < 0)
                xinputBackend = ProbeAndInvokeXInput(ref vib);
            else
                InvokeXInput(xinputBackend, ref vib);
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static int ProbeAndInvokeXInput(ref XInputVibration vib)
        {
            try { XInputSetState14(0, ref vib); return 14; }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (Exception) { }

            try { XInputSetState13(0, ref vib); return 13; }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (Exception) { }

            try { XInputSetState910(0, ref vib); return 9; }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (Exception) { }

            return 0;
        }

        static void InvokeXInput(int backend, ref XInputVibration vib)
        {
            try
            {
                if (backend == 14) XInputSetState14(0, ref vib);
                else if (backend == 13) XInputSetState13(0, ref vib);
                else if (backend == 9) XInputSetState910(0, ref vib);
            }
            catch (Exception)
            {
                xinputBackend = 0;
            }
        }
#endif
    }
}
