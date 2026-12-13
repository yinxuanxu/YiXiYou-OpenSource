using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 存档与成长：灵蕴（货币/经验）、等级、检查点。全部存 PlayerPrefs。
    /// 等级提升生命上限、法力上限和伤害，让"打怪 → 变强"闭环成立。
    /// </summary>
    public static class Progress
    {
        const string K_ESSENCE = "zm_essence";
        const string K_LEVEL = "zm_level";
        const string K_CHECKPOINT = "zm_checkpoint";
        const string K_BESTTIME = "zm_best_time";

        public static int Essence { get; private set; }
        public static int Level { get; private set; } = 1;
        public static int CheckpointIndex { get; private set; }
        public static float BestTime { get; private set; } = -1f;
        public static float PlayTime { get; private set; }
        static readonly int[] skillLevels = new int[6];
        static readonly int[] skillFajue = new int[6]; // 0 = 法诀甲(增伤爆发), 1 = 法诀乙(省蓝周转)

        public static System.Action Changed;
        public static System.Action<int> LeveledUp;   // 参数=新等级

        static bool loaded;

        public static int EssenceToNext
        {
            get { return 60 + (Level - 1) * 45; }
        }

        public static void AddPlayTime(float dt)
        {
            PlayTime += dt;
        }

        public static void Load()
        {
            for (int i = 0; i < skillLevels.Length; i++)
            {
                skillLevels[i] = PlayerPrefs.GetInt("zm_sk_" + i, 0);
                skillFajue[i] = PlayerPrefs.GetInt("zm_sk_fj_" + i, 0);
            }
            Essence = PlayerPrefs.GetInt(K_ESSENCE, 0);
            Level = Mathf.Max(1, PlayerPrefs.GetInt(K_LEVEL, 1));
            CheckpointIndex = PlayerPrefs.GetInt(K_CHECKPOINT, 0);
            BestTime = PlayerPrefs.GetFloat(K_BESTTIME, -1f);
            loaded = true;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(K_ESSENCE, Essence);
            PlayerPrefs.SetInt(K_LEVEL, Level);
            PlayerPrefs.SetInt(K_CHECKPOINT, CheckpointIndex);
            PlayerPrefs.SetFloat(K_BESTTIME, BestTime);
            for (int i = 0; i < skillLevels.Length; i++)
            {
                PlayerPrefs.SetInt("zm_sk_" + i, skillLevels[i]);
                PlayerPrefs.SetInt("zm_sk_fj_" + i, skillFajue[i]);
            }
            PlayerPrefs.Save();
        }

        public static void EnsureLoaded()
        {
            if (!loaded) Load();
        }

        /// <summary>获得灵蕴，够了就自动升级（可连升）。</summary>
        public static void AddEssence(int amount)
        {
            EnsureLoaded();
            if (amount <= 0) return;
            Essence += amount;

            while (Essence >= EssenceToNext)
            {
                Essence -= EssenceToNext;
                Level++;
                Sfx.UiLevelUp();
                if (LeveledUp != null) LeveledUp(Level);
            }

            Save();
            if (Changed != null) Changed();
        }

        /// <summary>消耗灵蕴（如炼丹/铸造），不足时返回 false。</summary>
        public static bool TrySpendEssence(int cost)
        {
            EnsureLoaded();
            if (cost <= 0) return true;
            if (Essence < cost) return false;
            Essence -= cost;
            Save();
            if (Changed != null) Changed();
            return true;
        }

        /// <summary>免费洗点时直接全额返还灵蕴（不重复触发升级循环）。</summary>
        public static void RefundEssenceDirect(int amount)
        {
            EnsureLoaded();
            if (amount <= 0) return;
            Essence += amount;
            Save();
            if (Changed != null) Changed();
        }

        public static void SetCheckpoint(int index)
        {
            EnsureLoaded();
            if (index <= CheckpointIndex) return;
            CheckpointIndex = index;
            Save();
            Debug.Log("[Progress] 记录检查点 " + index);
        }

        public static void RecordClear(float seconds)
        {
            EnsureLoaded();
            if (BestTime < 0f || seconds < BestTime) BestTime = seconds;
            Save();
        }

        public static void ResetAll()
        {
            PlayTime = 0f;
            System.Array.Clear(skillLevels, 0, skillLevels.Length);
            System.Array.Clear(skillFajue, 0, skillFajue.Length);
            Essence = 0;
            Level = 1;
            CheckpointIndex = 0;
            BestTime = -1f;
            Save();
            if (Changed != null) Changed();
        }

        // ---- 技能强化 ----
        static int SkillIndex(SkillId id)
        {
            for (int i = 0; i < SkillBook.All.Length; i++)
                if (SkillBook.All[i].id == id) return i;
            return -1;
        }

        public static int GetSkillLevel(SkillId id)
        {
            EnsureLoaded();
            int i = SkillIndex(id);
            return (i >= 0 && i < skillLevels.Length) ? skillLevels[i] : 0;
        }

        /// <summary>强化到下一级所需灵蕴（0→1 级 60，之后 100/160/240/340）。</summary>
        public static int GetSkillUpgradeCost(SkillId id)
        {
            int lv = GetSkillLevel(id);
            if (lv >= 5) return -1;
            return 60 + lv * 40 + lv * lv * 20;
        }

        public static bool CanUpgradeSkill(SkillId id)
        {
            int cost = GetSkillUpgradeCost(id);
            return cost >= 0 && Essence >= cost && SkillProgress.IsUnlocked(id);
        }

        public static bool UpgradeSkill(SkillId id)
        {
            EnsureLoaded();
            int i = SkillIndex(id);
            int cost = GetSkillUpgradeCost(id);
            if (i < 0 || cost < 0 || Essence < cost) return false;

            Essence -= cost;
            skillLevels[i]++;
            Save();
            if (Changed != null) Changed();
            Sfx.Unlock();
            Toast.Show($"{SkillBook.NameOf(id)} 强化至 Lv.{skillLevels[i]}", 2f);
            return true;
        }

        /// <summary>获取技能当前篆刻法诀（0=甲/爆发，1=乙/省蓝）。</summary>
        public static int GetSkillFajue(SkillId id)
        {
            EnsureLoaded();
            int i = SkillIndex(id);
            return (i >= 0 && i < skillFajue.Length) ? skillFajue[i] : 0;
        }

        public static void SetSkillFajue(SkillId id, int variant)
        {
            EnsureLoaded();
            int i = SkillIndex(id);
            if (i < 0 || i >= skillFajue.Length) return;
            int v = variant == 1 ? 1 : 0;
            if (skillFajue[i] == v) return;
            skillFajue[i] = v;
            Save();
            Changed?.Invoke();
            var info = SkillBook.Get(id);
            if (info != null)
            {
                Sfx.Skill();
                Toast.Show($"已篆刻法诀 · {(v == 0 ? info.fajueAName : info.fajueBName)}", 1.6f);
            }
        }

        /// <summary>技能伤害倍率：每级 +15%，篆刻甲法诀额外 +18%，并叠加热点化境绝学与火眼「辨煞」加成。</summary>
        public static float SkillDamageMul(SkillId id)
        {
            float baseMul = 1f + GetSkillLevel(id) * 0.15f;
            float mul = GetSkillFajue(id) == 0 ? baseMul * 1.18f : baseMul;

            switch (id)
            {
                case SkillId.EyeBeam: if (SpellTalentCatalog.Has(SpellTalentId.MainEyeApex)) mul *= 1.22f; break;
                case SkillId.FlameStorm: if (SpellTalentCatalog.Has(SpellTalentId.MainStormApex)) mul *= 1.18f; break;
                case SkillId.SeventyTwo: if (SpellTalentCatalog.Has(SpellTalentId.MainCloneApex)) mul *= 1.20f; break;
                case SkillId.FireDemonSlash: if (SpellTalentCatalog.Has(SpellTalentId.MainSlashApex)) mul *= 1.28f; break;
                case SkillId.CloudSomersault: if (SpellTalentCatalog.Has(SpellTalentId.MainCloudApex)) mul *= 1.18f; break;
            }

            var eyes = Zaomeng.Systems.Abilities.FieryEyesAbility.Instance;
            if (eyes != null) mul *= eyes.ActiveDamageBonusMultiplier;
            return mul;
        }

        /// <summary>技能实际耗蓝：每级 -2，篆刻乙法诀额外省蓝 22%（不低于 35% 基础值）。</summary>
        public static float SkillManaCost(SkillId id)
        {
            var info = SkillBook.Get(id);
            if (info == null) return 0f;
            float lvCost = info.manaCost - GetSkillLevel(id) * 2f;
            if (GetSkillFajue(id) == 1) lvCost *= 0.78f;
            return Mathf.Max(info.manaCost * 0.35f, lvCost);
        }

        /// <summary>从存档恢复（技能等级数组按 SkillBook 顺序）。</summary>
        public static void RestoreFromSave(int level, int essence, int checkpoint, float bestTime, float playTime, int[] levels, int[] fajue = null)
        {
            Level = Mathf.Max(1, level);
            Essence = essence;
            CheckpointIndex = checkpoint;
            BestTime = bestTime;
            PlayTime = playTime;
            for (int i = 0; i < skillFajue.Length; i++)
                skillFajue[i] = fajue != null && i < fajue.Length ? fajue[i] : 0;
            if (levels != null)
                for (int i = 0; i < skillLevels.Length && i < levels.Length; i++)
                    skillLevels[i] = levels[i];
            Save();
            if (Changed != null) Changed();
        }

        // ---- 等级带来的成长 ----
        public static float MaxHealthBonus { get { return (Level - 1) * 20f; } }
        public static float MaxManaBonus { get { return (Level - 1) * 10f; } }
        public static float DamageMultiplier { get { return 1f + (Level - 1) * 0.08f; } }
    }
}
