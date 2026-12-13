using UnityEngine;

namespace Zaomeng
{
    /// <summary>背包验证：堆叠 → 使用 → 装备 → 属性变化 → 存档持久化。</summary>
    public class InvProbe : MonoBehaviour
    {
        int step;
        float t;
        int hp0;

        void Start()
        {
            // 清空背包再测
            for (int i = 0; i < Inventory.SlotCount; i++) { Inventory.Slots[i].id = 0; Inventory.Slots[i].count = 0; }
            Inventory.WeaponId = Inventory.ArmorId = Inventory.CharmId = 0;
            Inventory.Save();

            Inventory.Add(1, 5);   // 小还丹 ×5
            Inventory.Add(2, 3);   // 凝神丹 ×3
            Inventory.Add(11, 1);  // 镔铁棍
            Inventory.Add(22, 1);  // 锁子甲
            Debug.Log($"[Inv] 加入后：小还丹={Inventory.CountOf(1)} 凝神丹={Inventory.CountOf(2)} 武器={Inventory.CountOf(11)} 护甲={Inventory.CountOf(22)}");

            var hp = GameObject.Find("Player").GetComponent<Damageable>();
            hp.ResetHealth();
            hp.TakeDamage(new DamageInfo(hp.MaxHealth * 0.5f, hp.transform.position, Vector3.zero, gameObject, false));
            hp0 = Mathf.RoundToInt(hp.Health);
            Debug.Log($"[Inv] 扣血后 HP={hp0}/{hp.MaxHealth}");
        }

        void Update()
        {
            t += Time.deltaTime;
            if (step == 0 && t > 0.3f)
            {
                step = 1;
                // 找到小还丹所在的格子并使用
                int idx = -1;
                for (int i = 0; i < Inventory.SlotCount; i++) if (Inventory.Slots[i].id == 1) { idx = i; break; }
                bool ok = Inventory.UseAt(idx);
                var hp = GameObject.Find("Player").GetComponent<Damageable>();
                Debug.Log($"[Inv] 使用小还丹 ok={ok}：HP {hp0} → {Mathf.RoundToInt(hp.Health)}，剩余数量={Inventory.CountOf(1)}");
            }

            if (step == 1 && t > 0.7f)
            {
                step = 2;
                var ps = GameObject.Find("Player").GetComponent<PlayerStats>();
                float before = ps != null ? ps.AttackMultiplier : -1f;
                float hpBefore = GameObject.Find("Player").GetComponent<Damageable>().MaxHealth;

                int idx = -1;
                for (int i = 0; i < Inventory.SlotCount; i++) if (Inventory.Slots[i].id == 11) { idx = i; break; }
                Inventory.ToggleEquipAt(idx);
                int idx2 = -1;
                for (int i = 0; i < Inventory.SlotCount; i++) if (Inventory.Slots[i].id == 22) { idx2 = i; break; }
                Inventory.ToggleEquipAt(idx2);

                float after = ps != null ? ps.AttackMultiplier : -1f;
                float hpAfter = GameObject.Find("Player").GetComponent<Damageable>().MaxHealth;
                Debug.Log($"[Inv] 装备后：攻击倍率 {before:F2} → {after:F2}，生命上限 {hpBefore:F0} → {hpAfter:F0}");
                Debug.Log($"[Inv] 装备位：武器={ItemDb.NameOf(Inventory.WeaponId)} 护甲={ItemDb.NameOf(Inventory.ArmorId)}");
            }

            if (step == 2 && t > 1.0f)
            {
                step = 3;
                // 模拟重开：清内存后从存档读回
                Inventory.WeaponId = 0; Inventory.ArmorId = 0;
                for (int i = 0; i < Inventory.SlotCount; i++) { Inventory.Slots[i].id = 0; Inventory.Slots[i].count = 0; }
                Inventory.Load();
                Debug.Log($"[Inv] 重新读取后：武器={ItemDb.NameOf(Inventory.WeaponId)} 护甲={ItemDb.NameOf(Inventory.ArmorId)} 小还丹={Inventory.CountOf(1)}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
