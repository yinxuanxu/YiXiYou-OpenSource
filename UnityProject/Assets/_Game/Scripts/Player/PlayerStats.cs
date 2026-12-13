using UnityEngine;

namespace Zaomeng
{
    /// <summary>把等级成长应用到血量/法力上限，并在升级时回满+提示。</summary>
    public class PlayerStats : MonoBehaviour
    {
        Damageable health;
        ManaPool mana;
        CameraFollow cam;
        [Tooltip("每游戏秒恢复的生命值"), Min(0f)]
        public float healthRegenPerSecond = 1.5f;

        void Update()
        {
            if (health && health.IsAlive && health.Health < health.MaxHealth)
                health.Heal(healthRegenPerSecond * Time.deltaTime);
        }

        void Awake()
        {
            health = GetComponent<Damageable>();
            mana = GetComponent<ManaPool>();
            Progress.EnsureLoaded();
            Progress.LeveledUp += OnLevelUp;
            cam = FindObjectOfType<CameraFollow>();
            if (health != null) health.Damaged += OnDamaged;
            Apply();
        }

        void OnDestroy()
        {
            Progress.LeveledUp -= OnLevelUp;
            if (health != null) health.Damaged -= OnDamaged;
        }

        /// <summary>挨打时轻微震屏，让受击有反馈。</summary>
        void OnDamaged(DamageInfo info)
        {
            if (info.isDot) return;
            if (cam == null) cam = FindObjectOfType<CameraFollow>();
            if (cam != null) cam.Shake(info.heavy ? 0.32f : 0.18f, 0.14f);
        }

        public float AttackMultiplier { get; private set; } = 1f;

        void Apply()
        {
            Inventory.EnsureLoaded();
            float atkPct, hpFlat, mpFlat;
            Inventory.GetBonuses(out atkPct, out hpFlat, out mpFlat);

            AttackMultiplier = 1f + atkPct;

            if (health != null)
            {
                float newMax = 120f + Progress.MaxHealthBonus + hpFlat;
                health.SetMaxHealth(newMax, false);   // 内部会把当前血量夹到上限
            }
            if (mana != null)
            {
                mana.maxMana = 100f + Progress.MaxManaBonus + mpFlat;
                mana.ClampCurrent();
            }
        }

        /// <summary>换装/升级后刷新属性。</summary>
        public void Refresh()
        {
            Apply();
        }

        void OnLevelUp(int level)
        {
            Apply();
            Sfx.Unlock();
            string passive = level == TravelCombat.BloodlustLevel ? "　解锁被动·嗜血" : "";
            Toast.Show($"升级！等级 {level}　生命+20 法力+10 伤害+8%{passive}", 2.4f);
            SaveSystem.AutoSave();
        }
    }
}
