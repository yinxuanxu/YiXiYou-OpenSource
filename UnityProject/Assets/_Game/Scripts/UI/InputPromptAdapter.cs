using System;
using UnityEngine;

namespace Zaomeng.UI3A
{
    public enum InputDeviceKind
    {
        KeyboardMouse = 0,
        XboxGamepad = 1,
        PlayStationGamepad = 2
    }

    public enum GamePromptAction
    {
        Confirm,
        Cancel,
        InteractOrExecute,
        Dodge,
        Jump,
        LockOn,
        LightAttack,
        HeavyRuyiCharge,
        CloudSomersault,
        Talisman,
        Map,
        Bestiary,
        Inventory,
        Skills,
        Settings,
        NavigateVertical,
        NavigateHorizontal
    }

    /// <summary>
    /// 《忆西游》全局「键鼠 ↔ 手柄（Xbox / PlayStation）」无缝热切与动态按键提示系统：
    /// - 零 GC 实时感知最近输入设备（键盘鼠标 / Xbox / DualSense-DualShock）；
    /// - 统一提供全界面按键符号映射（如 [G]/(Y)/(△)、[Shift]/(B)/(○)、[中键]/(R3)）；
    /// - 提供防连发导航与确认/返回封装，让手柄摇杆/十字键畅通操控主菜单、对话、法宝盘、地图与图鉴！
    /// </summary>
    public sealed class InputPromptAdapter : MonoBehaviour
    {
        public static InputPromptAdapter Instance { get; private set; }
        public static InputDeviceKind ActiveDevice { get; private set; } = InputDeviceKind.KeyboardMouse;
        public static bool IsGamepadActive => ActiveDevice != InputDeviceKind.KeyboardMouse;

        public static event Action<InputDeviceKind> DeviceChanged;

        Vector3 lastMousePos;
        bool hasLastMouse;
        float nextJoystickNamePollAt;
        InputDeviceKind preferredGamepadType = InputDeviceKind.XboxGamepad;

        static float navRepeatCooldownV;
        static float navRepeatCooldownH;
        static int lastNavFrameV = -1;
        static int lastNavFrameH = -1;
        static int cachedNavStepV;
        static int cachedNavStepH;

        static bool optionalAxesProbed;
        static string rightStickXAxis;
        static string rightStickYAxis;
        static string rightTriggerAxis;
        static string leftTriggerAxis;
        static string dpadXAxis;
        static string dpadYAxis;
        static bool prevRtDown;
        static bool curRtDown;
        static int rtSampleFrame = -1;
        static float rsFlickCooldown;
        static bool rsFlickArmed = true;
        static bool dpadLeftWasDown;
        static bool dpadUpWasDown;
        static bool dpadRightWasDown;
        static int dpadSampleFrame = -1;
        static int cachedStanceChoice = -1;

        static readonly KeyCode[] GamepadButtons =
        {
            KeyCode.JoystickButton0, KeyCode.JoystickButton1, KeyCode.JoystickButton2, KeyCode.JoystickButton3,
            KeyCode.JoystickButton4, KeyCode.JoystickButton5, KeyCode.JoystickButton6, KeyCode.JoystickButton7,
            KeyCode.JoystickButton8, KeyCode.JoystickButton9
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            ActiveDevice = InputDeviceKind.KeyboardMouse;
            DeviceChanged = null;
            navRepeatCooldownV = 0f;
            navRepeatCooldownH = 0f;
            lastNavFrameV = -1;
            lastNavFrameH = -1;
            cachedNavStepV = 0;
            cachedNavStepH = 0;
            optionalAxesProbed = false;
            rightStickXAxis = null;
            rightStickYAxis = null;
            rightTriggerAxis = null;
            leftTriggerAxis = null;
            dpadXAxis = null;
            dpadYAxis = null;
            prevRtDown = false;
            curRtDown = false;
            rtSampleFrame = -1;
            rsFlickCooldown = 0f;
            rsFlickArmed = true;
            dpadLeftWasDown = false;
            dpadUpWasDown = false;
            dpadRightWasDown = false;
            dpadSampleFrame = -1;
            cachedStanceChoice = -1;
        }

        public static InputPromptAdapter EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<InputPromptAdapter>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<InputPromptAdapter>();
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
            lastMousePos = Input.mousePosition;
            hasLastMouse = true;
            PollJoystickKind();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            navRepeatCooldownV = Mathf.Max(0f, navRepeatCooldownV - udt);
            navRepeatCooldownH = Mathf.Max(0f, navRepeatCooldownH - udt);
            rsFlickCooldown = Mathf.Max(0f, rsFlickCooldown - udt);

            if (Time.unscaledTime >= nextJoystickNamePollAt)
            {
                nextJoystickNamePollAt = Time.unscaledTime + 2.5f;
                PollJoystickKind();
            }

            // 1. 检测手柄按键按下
            for (int i = 0; i < GamepadButtons.Length; i++)
            {
                if (Input.GetKeyDown(GamepadButtons[i]))
                {
                    SetActiveDevice(preferredGamepadType);
                    return;
                }
            }

            // 2. 检测键鼠活动
            bool mouseMoved = false;
            Vector3 curMouse = Input.mousePosition;
            if (hasLastMouse && (curMouse - lastMousePos).sqrMagnitude > 25f)
                mouseMoved = true;
            lastMousePos = curMouse;
            hasLastMouse = true;

            bool mouseBtn = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)
                         || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f;
            bool kbKey = Input.anyKeyDown && !AnyGamepadButtonDown();

            if (kbKey || mouseBtn || mouseMoved)
                SetActiveDevice(InputDeviceKind.KeyboardMouse);
        }

        static bool AnyGamepadButtonDown()
        {
            for (int i = 0; i < GamepadButtons.Length; i++)
                if (Input.GetKeyDown(GamepadButtons[i])) return true;
            return false;
        }

        void PollJoystickKind()
        {
            string[] names = Input.GetJoystickNames();
            if (names == null || names.Length == 0) return;
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (string.IsNullOrEmpty(n)) continue;
                if (n.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("PlayStation", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Wireless Controller", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("PS5", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferredGamepadType = InputDeviceKind.PlayStationGamepad;
                    return;
                }
            }
            preferredGamepadType = InputDeviceKind.XboxGamepad;
        }

        public static void SetActiveDevice(InputDeviceKind kind)
        {
            if (ActiveDevice == kind) return;
            ActiveDevice = kind;
            DeviceChanged?.Invoke(kind);
        }

        public static string GetGlyph(GamePromptAction action)
        {
            return GetGlyphFor(action, ActiveDevice);
        }

        public static string GetGlyphFor(GamePromptAction action, InputDeviceKind device)
        {
            switch (device)
            {
                case InputDeviceKind.PlayStationGamepad:
                    switch (action)
                    {
                        case GamePromptAction.Confirm: return "(✕)";
                        case GamePromptAction.Cancel: return "(○)";
                        case GamePromptAction.InteractOrExecute: return "(△)";
                        case GamePromptAction.Dodge: return "(○)";
                        case GamePromptAction.Jump: return "(✕)";
                        case GamePromptAction.LockOn: return "(R3)";
                        case GamePromptAction.LightAttack: return "(□)";
                        case GamePromptAction.HeavyRuyiCharge: return "(R2)";
                        case GamePromptAction.CloudSomersault: return "(L1)";
                        case GamePromptAction.Talisman: return "(R1)";
                        case GamePromptAction.Map: return "(TouchPad)";
                        case GamePromptAction.Bestiary: return "(L2+△)";
                        case GamePromptAction.Inventory: return "(Options)";
                        case GamePromptAction.Skills: return "(L2+□)";
                        case GamePromptAction.Settings: return "(Options)";
                        case GamePromptAction.NavigateVertical: return "(↑↓/左摇杆)";
                        case GamePromptAction.NavigateHorizontal: return "(←→/左摇杆)";
                    }
                    break;

                case InputDeviceKind.XboxGamepad:
                    switch (action)
                    {
                        case GamePromptAction.Confirm: return "(A)";
                        case GamePromptAction.Cancel: return "(B)";
                        case GamePromptAction.InteractOrExecute: return "(Y)";
                        case GamePromptAction.Dodge: return "(B)";
                        case GamePromptAction.Jump: return "(A)";
                        case GamePromptAction.LockOn: return "(R3)";
                        case GamePromptAction.LightAttack: return "(X)";
                        case GamePromptAction.HeavyRuyiCharge: return "(RT)";
                        case GamePromptAction.CloudSomersault: return "(LB)";
                        case GamePromptAction.Talisman: return "(RB)";
                        case GamePromptAction.Map: return "(View)";
                        case GamePromptAction.Bestiary: return "(LT+Y)";
                        case GamePromptAction.Inventory: return "(Menu)";
                        case GamePromptAction.Skills: return "(LT+X)";
                        case GamePromptAction.Settings: return "(Menu)";
                        case GamePromptAction.NavigateVertical: return "(↑↓/LS)";
                        case GamePromptAction.NavigateHorizontal: return "(←→/LS)";
                    }
                    break;
            }

            switch (action)
            {
                case GamePromptAction.Confirm: return "[Enter]";
                case GamePromptAction.Cancel: return "[Esc]";
                case GamePromptAction.InteractOrExecute: return "[G]";
                case GamePromptAction.Dodge: return "[Shift]";
                case GamePromptAction.Jump: return "[Space]";
                case GamePromptAction.LockOn: return "[中键/Tab]";
                case GamePromptAction.LightAttack: return "[左键]";
                case GamePromptAction.HeavyRuyiCharge: return "[长按右键]";
                case GamePromptAction.CloudSomersault: return "[C]";
                case GamePromptAction.Talisman: return "[Y]";
                case GamePromptAction.Map: return "[M]";
                case GamePromptAction.Bestiary: return "[K]";
                case GamePromptAction.Inventory: return "[B]";
                case GamePromptAction.Skills: return "[V]";
                case GamePromptAction.Settings: return "[O]";
                case GamePromptAction.NavigateVertical: return "[W/S/↑↓]";
                case GamePromptAction.NavigateHorizontal: return "[A/D/←→]";
                default: return "[E]";
            }
        }

        /// <summary>返回菜单垂直导航步进（-1 = 向上，+1 = 向下，0 = 无），支持键盘与手柄摇杆/十字键防抖。</summary>
        public static int GetMenuVerticalStep()
        {
            if (Time.frameCount == lastNavFrameV) return cachedNavStepV;
            lastNavFrameV = Time.frameCount;
            cachedNavStepV = 0;

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            {
                cachedNavStepV = -1;
                return cachedNavStepV;
            }
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            {
                cachedNavStepV = 1;
                return cachedNavStepV;
            }

            if (navRepeatCooldownV <= 0f)
            {
                float v = Input.GetAxisRaw("Vertical");
                if (v > 0.62f)
                {
                    navRepeatCooldownV = 0.22f;
                    cachedNavStepV = -1;
                }
                else if (v < -0.62f)
                {
                    navRepeatCooldownV = 0.22f;
                    cachedNavStepV = 1;
                }
            }
            return cachedNavStepV;
        }

        /// <summary>返回菜单水平导航步进（-1 = 向左，+1 = 向右，0 = 无）。</summary>
        public static int GetMenuHorizontalStep()
        {
            if (Time.frameCount == lastNavFrameH) return cachedNavStepH;
            lastNavFrameH = Time.frameCount;
            cachedNavStepH = 0;

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                cachedNavStepH = -1;
                return cachedNavStepH;
            }
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                cachedNavStepH = 1;
                return cachedNavStepH;
            }

            if (navRepeatCooldownH <= 0f)
            {
                float h = Input.GetAxisRaw("Horizontal");
                if (h < -0.62f)
                {
                    navRepeatCooldownH = 0.22f;
                    cachedNavStepH = -1;
                }
                else if (h > 0.62f)
                {
                    navRepeatCooldownH = 0.22f;
                    cachedNavStepH = 1;
                }
            }
            return cachedNavStepH;
        }

        /// <summary>GetMenuVerticalStep 语义别名（供统一总卷与土地庙调用）。</summary>
        public static int GetVerticalNavStep() => GetMenuVerticalStep();

        /// <summary>GetMenuHorizontalStep 语义别名（供统一总卷与土地庙调用）。</summary>
        public static int GetHorizontalNavStep() => GetMenuHorizontalStep();

        static void EnsureOptionalAxesProbed()
        {
            if (optionalAxesProbed) return;
            optionalAxesProbed = true;
            rightStickXAxis = ProbeFirstValidAxis("RightStickX", "Right Stick X", "LookX", "JoystickAxis4");
            rightStickYAxis = ProbeFirstValidAxis("RightStickY", "Right Stick Y", "LookY", "JoystickAxis5");
            rightTriggerAxis = ProbeFirstValidAxis("RightTrigger", "RT", "Fire2Axis", "JoystickAxis10");
            leftTriggerAxis = ProbeFirstValidAxis("LeftTrigger", "LT", "JoystickAxis9");
            dpadXAxis = ProbeFirstValidAxis("DPadX", "DpadX", "D-Pad X", "JoystickAxis6");
            dpadYAxis = ProbeFirstValidAxis("DPadY", "DpadY", "D-Pad Y", "JoystickAxis7");
        }

        static string ProbeFirstValidAxis(params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    Input.GetAxisRaw(candidates[i]);
                    return candidates[i];
                }
                catch (ArgumentException)
                {
                    // 该轴未在 InputManager.asset 注册，忽略并尝试下一个候选
                }
            }
            return null;
        }

        /// <summary>
        /// 零报错读取手柄右摇杆（若 InputManager 已配置右摇杆轴则直接读取；否则返回 false 不抛异常）。
        /// 同时支持在菜单 3D 暗棚中用 LB/RB 或摇杆平滑操控。
        /// </summary>
        public static bool TryGetRightStickLook(out float rx, out float ry)
        {
            EnsureOptionalAxesProbed();
            rx = 0f;
            ry = 0f;
            if (string.IsNullOrEmpty(rightStickXAxis) && string.IsNullOrEmpty(rightStickYAxis))
                return false;

            if (!string.IsNullOrEmpty(rightStickXAxis)) rx = Input.GetAxisRaw(rightStickXAxis);
            if (!string.IsNullOrEmpty(rightStickYAxis)) ry = Input.GetAxisRaw(rightStickYAxis);
            if (Mathf.Abs(rx) < 0.16f) rx = 0f;
            if (Mathf.Abs(ry) < 0.16f) ry = 0f;
            if (rx != 0f || ry != 0f)
            {
                if (Instance != null) SetActiveDevice(Instance.preferredGamepadType);
                return true;
            }
            return false;
        }

        static void SampleRightTriggerIfNeeded()
        {
            if (rtSampleFrame == Time.frameCount) return;
            rtSampleFrame = Time.frameCount;
            prevRtDown = curRtDown;
            EnsureOptionalAxesProbed();
            bool axisPressed = !string.IsNullOrEmpty(rightTriggerAxis) && Input.GetAxisRaw(rightTriggerAxis) > 0.45f;
            curRtDown = axisPressed;
        }

        public static bool IsLeftTriggerHeld()
        {
            EnsureOptionalAxesProbed();
            if (!string.IsNullOrEmpty(leftTriggerAxis) && Input.GetAxisRaw(leftTriggerAxis) > 0.45f)
                return true;
            return Input.GetKey(KeyCode.JoystickButton4);
        }

        /// <summary>手柄重击/如意变棒蓄力按下（优先 RT/R2 扳机轴，不与 RB 祭宝冲突）。</summary>
        public static bool GetGamepadHeavyDown()
        {
            SampleRightTriggerIfNeeded();
            return (curRtDown && !prevRtDown);
        }

        public static bool GetGamepadHeavyHeld()
        {
            SampleRightTriggerIfNeeded();
            return curRtDown;
        }

        public static bool GetGamepadHeavyUp()
        {
            SampleRightTriggerIfNeeded();
            return (!curRtDown && prevRtDown);
        }

        /// <summary>手柄右摇杆左右快拨切换锁定目标（-1=切左、+1=切右、0=无；内置回中防抖）。</summary>
        public static int GetRightStickHorizontalFlick()
        {
            if (!TryGetRightStickLook(out float rx, out _))
            {
                rsFlickArmed = true;
                return 0;
            }
            if (Mathf.Abs(rx) < 0.30f)
            {
                rsFlickArmed = true;
                return 0;
            }
            if (rsFlickArmed && rsFlickCooldown <= 0f && Mathf.Abs(rx) >= 0.72f)
            {
                rsFlickArmed = false;
                rsFlickCooldown = 0.26f;
                return rx > 0f ? 1 : -1;
            }
            return 0;
        }

        /// <summary>
        /// 手柄十字键切换《黑神话》三棍法（← = 0 劈棍、↑ = 1 立棍、→ = 2 戳棍；无输入返回 -1）。
        /// </summary>
        public static int GetGamepadStanceChoice()
        {
            if (dpadSampleFrame == Time.frameCount) return cachedStanceChoice;
            dpadSampleFrame = Time.frameCount;
            cachedStanceChoice = -1;

            EnsureOptionalAxesProbed();
            float dx = !string.IsNullOrEmpty(dpadXAxis) ? Input.GetAxisRaw(dpadXAxis) : 0f;
            float dy = !string.IsNullOrEmpty(dpadYAxis) ? Input.GetAxisRaw(dpadYAxis) : 0f;

            bool leftNow = dx < -0.55f;
            bool rightNow = dx > 0.55f;
            bool upNow = dy > 0.55f;

            if (leftNow && !dpadLeftWasDown) cachedStanceChoice = 0;
            else if (upNow && !dpadUpWasDown) cachedStanceChoice = 1;
            else if (rightNow && !dpadRightWasDown) cachedStanceChoice = 2;

            dpadLeftWasDown = leftNow;
            dpadUpWasDown = upNow;
            dpadRightWasDown = rightNow;

            if (cachedStanceChoice >= 0 && Instance != null)
                SetActiveDevice(Instance.preferredGamepadType);
            return cachedStanceChoice;
        }

        public static bool GetConfirmDown()
        {
            return Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space)
                || Input.GetKeyDown(KeyCode.JoystickButton0);
        }

        public static bool GetCancelDown()
        {
            return Input.GetKeyDown(KeyCode.Escape)
                || Input.GetKeyDown(KeyCode.JoystickButton1);
        }

        public static bool GetSkipHeld()
        {
            return Input.GetKey(KeyCode.Escape)
                || Input.GetKey(KeyCode.Space)
                || Input.GetKey(KeyCode.Return)
                || Input.GetKey(KeyCode.JoystickButton1)
                || Input.GetKey(KeyCode.JoystickButton0);
        }
    }
}
