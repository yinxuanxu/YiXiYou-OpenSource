using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 技能装配：玩家可携带固定数量的神通技能（默认 4 个），按 E/Q/R/F 释放。
    /// 技能池见 SkillBook，解锁后可在战备界面自由搭配。
    /// </summary>
    public class SkillLoadout : MonoBehaviour
    {
        public const int SlotCount = 4;
        public static readonly KeyCode[] SlotKeys = { KeyCode.E, KeyCode.Q, KeyCode.R, KeyCode.F };
        public static readonly string[] SlotLabels = { "E", "Q", "R", "F" };

        [Tooltip("装配槽位内容")]
        public SkillId[] slots = new SkillId[SlotCount];

        public TravelCombat combat;
        const string PrefKey = "zm_skill_slots";

        public static SkillLoadout Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            // 静态标记会跨场景残留：重新开始后必须复位，否则战斗输入一直被拦
            UIOpen = false;
            if (combat == null) combat = GetComponent<TravelCombat>();
            Load();
        }

        static readonly KeyCode[] GamepadSlotButtons =
        {
            KeyCode.JoystickButton2, // LT/LB + X/□ → 槽 0 (E)
            KeyCode.JoystickButton3, // LT/LB + Y/△ → 槽 1 (Q)
            KeyCode.JoystickButton1, // LT/LB + B/○ → 槽 2 (R)
            KeyCode.JoystickButton0  // LT/LB + A/✕ → 槽 3 (F)
        };

        void Update()
        {
            if (combat == null || InkGoldUI.IsInputBlocked) return;
            if (combat.travel != null && combat.travel.ExternalMovementOverride) return;
            bool padChord = Zaomeng.UI3A.InputPromptAdapter.IsLeftTriggerHeld();
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == SkillId.None) continue;
                if (Input.GetKeyDown(SlotKeys[i]) || (padChord && Input.GetKeyDown(GamepadSlotButtons[i])))
                    combat.ExecuteSkill(slots[i]);
            }
        }

        /// <summary>技能配置面板是否打开（打开时屏蔽技能按键，避免误放）。</summary>
        public static bool UIOpen { get; set; }

        /// <summary>场景切换/重开时调用，清掉所有静态 UI 状态。</summary>
        public static void ResetStatics()
        {
            UIOpen = false;
            Time.timeScale = 1f;
            InkGoldUI.ResetModalStatics();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetOnLoad()
        {
            UIOpen = false;
            Time.timeScale = 1f;
            InkGoldUI.ResetModalStatics();
        }

        public bool IsEquipped(SkillId id)
        {
            for (int i = 0; i < SlotCount; i++)
                if (slots[i] == id) return true;
            return false;
        }

        public int EquippedCount()
        {
            int n = 0;
            for (int i = 0; i < SlotCount; i++) if (slots[i] != SkillId.None) n++;
            return n;
        }

        /// <summary>装配/卸下：已装配则卸下，未装配则填入第一个空位。</summary>
        public bool Toggle(SkillId id)
        {
            // 未解锁的技能不能装
            if (!SkillProgress.IsUnlocked(id)) return false;
            // 已装配 → 卸下
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == id)
                {
                    slots[i] = SkillId.None;
                    Save();
                    return true;
                }
            }
            // 未装配 → 找空位
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == SkillId.None)
                {
                    slots[i] = id;
                    Save();
                    return true;
                }
            }
            return false;   // 满了
        }

        public void ClearSlot(int index)
        {
            if (index < 0 || index >= SlotCount) return;
            slots[index] = SkillId.None;
            Save();
        }

        public void Save()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < SlotCount; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append((int)slots[i]);
            }
            PlayerPrefs.SetString(PrefKey, sb.ToString());
            PlayerPrefs.Save();
        }

        public void ResetForNewGame()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            Load();
            Save();
        }

        public void Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(raw))
            {
                // 默认装配：缩地神行 / 火眼金睛 / 棒扫八荒 / 身外身法
                slots[0] = SkillId.FlameDash;
                slots[1] = SkillId.EyeBeam;
                slots[2] = SkillId.FlameStorm;
                slots[3] = SkillProgress.IsUnlocked(SkillId.SeventyTwo) ? SkillId.SeventyTwo : SkillId.None;
                return;
            }
            var parts = raw.Split(',');
            for (int i = 0; i < SlotCount; i++)
            {
                int v = 0;
                if (i < parts.Length) int.TryParse(parts[i], out v);
                var id = (SkillId)v;
                // 进度回退或技能被锁定时，清空该槽
                slots[i] = SkillProgress.IsUnlocked(id) ? id : SkillId.None;
            }
        }
    }
}
