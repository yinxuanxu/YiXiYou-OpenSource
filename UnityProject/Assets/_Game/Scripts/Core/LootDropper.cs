using UnityEngine;

namespace Zaomeng
{
    /// <summary>敌人死亡时按概率抛出金币、血瓶、武器、护甲。</summary>
    public class LootDropper : MonoBehaviour
    {
        [Header("金币")]
        public int coinCount = 3;
        public int coinValue = 1;

        [Header("概率")]
        [Range(0f, 1f)] public float weaponChance = 0.16f;
        [Range(0f, 1f)] public float armorChance = 0.12f;
        [Range(0f, 1f)] public float healthChance = 0.12f;

        [Header("抛射")]
        public float launchUp = 8f;
        public float launchSide = 2.2f;

        public void Drop()
        {
            Vector3 origin = transform.position + Vector3.up * 0.8f;

            for (int i = 0; i < coinCount; i++)
            {
                Vector3 impulse = new Vector3(Random.Range(-launchSide, launchSide), launchUp + Random.Range(-1.5f, 2f), 0f);
                Pickup.Spawn(PickupType.Coin, coinValue, origin + Random.insideUnitSphere * 0.2f, impulse);
            }

            if (Random.value < healthChance)
            {
                Pickup.Spawn(PickupType.Health, 20, origin, new Vector3(Random.Range(-1.5f, 1.5f), launchUp, 0f));
            }

            float gearLuck = 1f + Inventory.Luck * .02f;
            if (Random.value < weaponChance * gearLuck)
            {
                Pickup.Spawn(PickupType.Weapon, 1, origin, new Vector3(Random.Range(-2f, 2f), launchUp + 1f, 0f));
            }

            if (Random.value < armorChance * gearLuck)
            {
                Pickup.Spawn(PickupType.Armor, 1, origin, new Vector3(Random.Range(-2f, 2f), launchUp + 1f, 0f));
            }
        }
    }
}
