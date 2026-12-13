using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 寒冰镜渊 · 可击碎「封魔玄冰」。
    /// 普攻 3 次或重击/神通 1 次击碎，随机触发：
    /// - 掉落装备（武器 / 护甲 / 法宝）
    /// - 掉落丹药（回元丹 / 小还丹 / 凝神丹 / 妖丹）与灵蕴
    /// - 惊醒冰封其中的寒渊妖蝠（击败后必掉额外战利品）
    /// </summary>
    public sealed class UnderworldBreakableIce : MonoBehaviour
    {
        public int iceIndex;

        static readonly int[] EquipPool = { 11, 12, 21, 22, 31, 32 };
        static readonly int[] PillPool = { 1, 2, 91, Alchemy.Pill };

        static int brokenMask;
        static UnderworldBat cachedBatTemplate;

        public static int BrokenMask => brokenMask;

        public static void RestoreFromSave(int mask)
        {
            brokenMask = mask;
            foreach (var ice in Object.FindObjectsOfType<UnderworldBreakableIce>(true))
                ice.ApplyState();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            brokenMask = 0;
            cachedBatTemplate = null;
        }

        UnderworldPreview world;
        Renderer[] renderers;
        Collider solid;
        int hits;
        bool broken;

        void Awake()
        {
            world = FindObjectOfType<UnderworldPreview>();
            renderers = GetComponentsInChildren<Renderer>(true);
            solid = GetComponent<Collider>();
            if (solid == null)
            {
                var bc = gameObject.AddComponent<BoxCollider>();
                var bounds = ComputeLocalBounds();
                bc.center = bounds.center;
                bc.size = bounds.size;
                solid = bc;
            }

            var dmg = GetComponent<Damageable>() ?? gameObject.AddComponent<Damageable>();
            dmg.maxHealth = 999f;
            dmg.IncomingHitInterceptor = OnIncomingHit;

            ApplyState();
        }

        Bounds ComputeLocalBounds()
        {
            var r = GetComponentInChildren<Renderer>();
            if (r == null) return new Bounds(Vector3.up * 1.5f, new Vector3(1.8f, 3.0f, 1.8f));
            var b = r.bounds;
            foreach (var mr in renderers) b.Encapsulate(mr.bounds);
            Vector3 localCenter = transform.InverseTransformPoint(b.center);
            Vector3 lossy = transform.lossyScale;
            Vector3 localSize = new Vector3(
                b.size.x / Mathf.Max(0.01f, Mathf.Abs(lossy.x)),
                b.size.y / Mathf.Max(0.01f, Mathf.Abs(lossy.y)),
                b.size.z / Mathf.Max(0.01f, Mathf.Abs(lossy.z)));
            return new Bounds(localCenter, localSize);
        }

        bool OnIncomingHit(DamageInfo hit)
        {
            if (broken || world == null || world.player == null) return true;
            if (hit.source != world.player.gameObject) return true;

            Vector3 contact = solid != null
                ? solid.ClosestPoint(world.player.transform.position + Vector3.up)
                : transform.position + Vector3.up;

            if (!world.NearMechanism(contact, 5.0f)) return true;

            hits += (hit.heavy || !TravelCombat.IsNormalAttack(world.combat.CurrentAction)) ? 3 : 1;
            Vfx.HitSpark(contact, new Color(0.45f, 0.84f, 1.0f), hits >= 3 ? 26 : 8, hits >= 3 ? 2.6f : 1.5f);
            Sfx.Hit(0.55f);

            if (hits >= 3)
                Shatter(contact);
            return true;
        }

        void Shatter(Vector3 contact)
        {
            broken = true;
            if (iceIndex >= 0 && iceIndex < 30)
                brokenMask |= (1 << iceIndex);

            ApplyState();
            Sfx.HeavyHit();
            Vfx.HitSpark(transform.position + Vector3.up * 1.2f, new Color(0.55f, 0.88f, 1f), 28, 3.2f);

            // 随机决定破冰事件：装备 / 丹药灵蕴 / 惊醒寒渊妖蝠
            float roll = Random.value;
            Vector3 dropPos = Vector3.Lerp(transform.position, world.player.transform.position, 0.45f);
            dropPos.y = world.player.transform.position.y + 0.25f;

            if (roll < 0.40f)
            {
                int equipId = EquipPool[Random.Range(0, EquipPool.Length)];
                ItemPickup.Spawn(dropPos, equipId, 1);
                var def = ItemDb.Get(equipId);
                Toast.Show("玄冰碎裂 · 现出 " + (def != null ? def.name : "古器"), 2.4f);
            }
            else if (roll < 0.75f)
            {
                int pillId = PillPool[Random.Range(0, PillPool.Length)];
                int count = Random.Range(1, 3);
                ItemPickup.Spawn(dropPos, pillId, count);
                Progress.AddEssence(15);
                var def = ItemDb.Get(pillId);
                Toast.Show($"玄冰碎裂 · 掉落 {(def != null ? def.name : "丹药")} ×{count} · 灵蕴 +15", 2.4f);
            }
            else
            {
                if (!SpawnFrozenBat(dropPos))
                {
                    // 若场景中无妖蝠模板，安全回退为丰厚丹药+灵蕴
                    ItemPickup.Spawn(dropPos, 91, 1);
                    Progress.AddEssence(20);
                    Toast.Show("玄冰碎裂 · 现出妖丹 · 灵蕴 +20", 2.4f);
                }
                else
                {
                    Toast.Show("玄冰碎裂 · 惊醒冰封寒渊妖蝠！", 2.6f);
                }
            }

            if (world.mainCampaign) SaveSystem.AutoSave(world.player.transform);
        }

        bool SpawnFrozenBat(Vector3 spawnPos)
        {
            if (cachedBatTemplate == null)
                cachedBatTemplate = Object.FindObjectOfType<UnderworldBat>(true);
            if (cachedBatTemplate == null) return false;

            var clone = Object.Instantiate(cachedBatTemplate.gameObject, spawnPos + Vector3.up * 1.4f, Quaternion.identity);
            clone.name = "寒渊冰封妖蝠_" + iceIndex;
            clone.SetActive(true);

            var bat = clone.GetComponent<UnderworldBat>();
            if (bat != null)
            {
                bat.player = world.player.transform;
                bat.partner = null;
                bat.floorHeight = world.player.transform.position.y;
                bat.arenaMin = new Vector2(spawnPos.x - 4.5f, spawnPos.z - 4.5f);
                bat.arenaMax = new Vector2(spawnPos.x + 4.5f, spawnPos.z + 4.5f);
                bat.firstAttackDelay = 0.75f;
            }

            var hp = clone.GetComponent<Damageable>();
            if (hp != null)
            {
                hp.maxHealth = 32f;
                hp.Died += _ =>
                {
                    ItemPickup.Spawn(clone.transform.position, 91, 1);
                    ItemPickup.Spawn(clone.transform.position, 1, 1);
                    Progress.AddEssence(20);
                    Toast.Show("诛灭寒渊妖蝠 · 掉落妖丹与小还丹 · 灵蕴 +20", 2.4f);
                };
            }
            return true;
        }

        void ApplyState()
        {
            broken = iceIndex >= 0 && iceIndex < 30 && (brokenMask & (1 << iceIndex)) != 0;
            bool intact = !broken;
            if (renderers != null)
                foreach (var r in renderers) if (r != null) r.enabled = intact;
            if (solid != null) solid.enabled = intact;
        }

        void Update()
        {
            if (broken || world == null || world.player == null || solid == null) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            Vector3 nearPt = solid.ClosestPoint(world.player.transform.position + Vector3.up);
            if ((world.player.transform.position - nearPt).sqrMagnitude <= 4.2f * 4.2f)
            {
                GuideSystem.TriggerFirstTime("ice");
            }
        }

        void OnGUI()
        {
            if (broken || world == null || world.player == null || solid == null) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            Vector3 nearPt = solid.ClosestPoint(world.player.transform.position + Vector3.up);
            if (!world.NearMechanism(nearPt, 3.6f)) return;

            InkGoldUI.DrawText(new Rect(0f, Screen.height * 0.78f, Screen.width, 32f),
                $"封魔玄冰 · 普攻 {hits}/3 或重击击碎", InkGoldUI.ScrollFont, 20,
                new Color(0.76f, 0.90f, 1.0f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        }
    }
}
