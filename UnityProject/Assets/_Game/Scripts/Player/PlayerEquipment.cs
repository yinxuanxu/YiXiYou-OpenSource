using System;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>装备与属性。武器加攻击、护甲加生命上限，等级越高数值越高。</summary>
    public class PlayerEquipment : MonoBehaviour
    {
        [Header("基础属性")]
        public int baseAttack = 8;
        public Damageable health;

        [Header("武器成长")]
        public int weaponLevel;
        public int maxWeaponLevel = 5;
        public int attackPerWeaponLevel = 5;

        [Header("护甲成长")]
        public int armorLevel;
        public int maxArmorLevel = 5;
        public int healthPerArmorLevel = 25;
        public float baseMaxHealth = 100f;

        public event Action Changed;

        static readonly string[] WeaponNames = { "木棍", "镔铁棍", "盘龙棍", "混铁棍", "定海神针", "如意金箍棒" };
        static readonly string[] ArmorNames = { "布衣", "皮甲", "锁子甲", "玄铁甲", "黄金甲", "锁子黄金甲" };

        public int WeaponAttackBonus { get { return weaponLevel * attackPerWeaponLevel; } }
        public int TotalAttack { get { return baseAttack + WeaponAttackBonus; } }
        public int ArmorHealthBonus { get { return armorLevel * healthPerArmorLevel; } }
        public string WeaponName { get { return WeaponNames[Mathf.Clamp(weaponLevel, 0, WeaponNames.Length - 1)]; } }
        public string ArmorName { get { return ArmorNames[Mathf.Clamp(armorLevel, 0, ArmorNames.Length - 1)]; } }

        void Awake()
        {
            if (health == null) health = GetComponent<Damageable>();
        }

        void Start()
        {
            ApplyHealthBonus(false);
        }

        /// <summary>拾取武器。满级返回 false。</summary>
        public bool EquipWeapon()
        {
            if (weaponLevel >= maxWeaponLevel) return false;
            weaponLevel++;
            if (Changed != null) Changed();
            return true;
        }

        /// <summary>拾取护甲。满级返回 false。</summary>
        public bool EquipArmor()
        {
            if (armorLevel >= maxArmorLevel) return false;
            armorLevel++;
            ApplyHealthBonus(true);
            if (Changed != null) Changed();
            return true;
        }

        void ApplyHealthBonus(bool healDifference)
        {
            if (health == null) return;
            float before = health.MaxHealth;
            float target = baseMaxHealth + ArmorHealthBonus;
            health.SetMaxHealth(target, false);
            if (healDifference && target > before) health.Heal(target - before);
        }
    }
}
