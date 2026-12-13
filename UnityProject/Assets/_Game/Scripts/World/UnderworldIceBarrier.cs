using UnityEngine;

namespace Zaomeng
{
    public sealed class UnderworldIceBarrier : MonoBehaviour
    {
        public const int Flag = 2;
        public Transform visuals;
        UnderworldPreview world;
        int hits;
        Renderer[] surfaces;
        Collider solid;
        Light iceLight;

        void Awake()
        {
            world = FindObjectOfType<UnderworldPreview>();
            surfaces = (visuals ? visuals : transform).GetComponentsInChildren<Renderer>();
            solid = GetComponent<Collider>();
            iceLight = GetComponentInChildren<Light>();
            GetComponent<Damageable>().IncomingHitInterceptor = hit =>
            {
                var contact = solid.ClosestPoint(world.player.transform.position + Vector3.up);
                if (hit.source == world.player.gameObject && world.NearMechanism(contact, 4.5f)
                    && (hit.heavy || TravelCombat.IsNormalAttack(world.combat.CurrentAction)))
                {
                    hits += hit.heavy ? 4 : 1;
                    Vfx.HitSpark(contact,new Color(.45f,.80f,.96f),hits>=4?22:5,2.3f);
                    if (hits >= 4 && world.CompleteMechanism(Flag))
                    {
                        Restore();
                        Sfx.HeavyHit();
                        ItemPickup.Spawn(contact, 1, 1);
                        Toast.Show("薄冰碎裂 · 前路已开 · 掉落小还丹");
                    }
                }
                return true;
            };
            world.MechanismsRestored += Restore;
            Restore();
        }
        void OnGUI()
        {
            if (!solid || !solid.enabled || MainMenu.IsOpen || !world ||
                !world.NearMechanism(solid.ClosestPoint(world.player.transform.position), 3f)) return;
            GuideSystem.TriggerFirstTime("ice");
            InkGoldUI.DrawText(new Rect(0, Screen.height * .78f, Screen.width, 32),
                $"薄冰 · 普攻 {hits}/4 或重击破冰", InkGoldUI.SansFont, 21,
                InkGoldUI.Ivory, TextAnchor.MiddleCenter);
        }

        void OnDestroy() { if (world) world.MechanismsRestored -= Restore; }
        void Restore()
        {
            hits=0;
            bool intact = (world.Flags & Flag)==0;
            foreach (var surface in surfaces) surface.enabled=intact;
            solid.enabled=intact;
            if (iceLight) iceLight.enabled = intact;
        }
    }
}
