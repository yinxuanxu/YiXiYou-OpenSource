using UnityEngine;

namespace Zaomeng
{
    [DefaultExecutionOrder(200)]
    public sealed class UnderworldWinchBridge : MonoBehaviour
    {
        public const int Flag = 1;
        const float LiftHeight = 2.1f;
        public Transform bridge;
        public Transform drum;
        public BoxCollider deck;
        public Transform[] deckPieces;
        public Transform[] suspensionLinks;
        UnderworldPreview world;
        Collider deckCollider;
        PartTravel[] movingParts;
        Vector3 down;
        Quaternion rest;
        int hits;
        float progress;
        float shake;

        readonly struct PartTravel
        {
            readonly Transform part;
            readonly Vector3 lowered;
            readonly Vector3 lift;

            public PartTravel(Transform part, float height)
            {
                this.part = part;
                lowered = part.localPosition;
                lift = part.parent.InverseTransformVector(Vector3.up * height);
            }

            public void SetHeight(float fraction)
            {
                part.localPosition = lowered + lift * fraction;
            }
        }

        void Awake()
        {
            world = FindObjectOfType<UnderworldPreview>();
            down = bridge.localPosition;
            deckCollider = deck ? deck : bridge.GetComponentInChildren<Collider>(true);
            if (deck)
            {
                float surface = deck.bounds.max.y;
                movingParts = new PartTravel[1 + deckPieces.Length + suspensionLinks.Length];
                int next = 0;
                movingParts[next++] = new PartTravel(deck.transform, LiftHeight);
                foreach (var part in deckPieces)
                    movingParts[next++] = new PartTravel(part, LiftHeight);
                foreach (var link in suspensionLinks)
                {
                    float fraction = 1f - Mathf.InverseLerp(surface, surface + LiftHeight, link.position.y);
                    movingParts[next++] = new PartTravel(link, LiftHeight * fraction);
                }
            }
            if (drum) rest = drum.localRotation;
            GetComponent<Damageable>().IncomingHitInterceptor = hit =>
            {
                if (hit.source == world.player.gameObject && TravelCombat.IsNormalAttack(world.combat.CurrentAction))
                    Strike();
                return true;
            };
            world.MechanismsRestored += Restore;
            Restore();
        }
        void OnDestroy() { if (world) world.MechanismsRestored -= Restore; }
        void Restore()
        {
            hits = (world.Flags & Flag) != 0 ? 2 : 0;
            progress = hits == 2 ? 1 : 0;
            shake = 0;
            GetComponent<Collider>().enabled = hits < 2;
            Pose();
        }
        public void Strike()
        {
            if (!world.NearMechanism(transform.position, 4f) || hits >= 2) return;
            hits++;
            Sfx.StaffContact(hits == 2);
            if (hits == 1) Toast.Show("棘齿松了一扣 · 再敲一次");
            else if (world.CompleteMechanism(Flag))
            {
                GetComponent<Collider>().enabled = false;
                Toast.Show("铁索已松 · 悬桥落下");
            }
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.G) && world.NearMechanism(transform.position,2.3f)) Strike();
            if (hits < 2 || progress >= 1) return;
            progress = Mathf.MoveTowards(progress,1,Time.deltaTime/1.2f);
            Pose();
            if (progress >= 1) { Sfx.HeavyHit(); shake = .2f; }
        }
        void Pose()
        {
            float raised = 1f - Mathf.SmoothStep(0, 1, progress);
            if (movingParts != null)
            {
                foreach (var part in movingParts) part.SetHeight(raised);
            }
            else
            {
                bridge.localPosition = down + Vector3.up * (LiftHeight * raised);
            }
            if (deckCollider) deckCollider.enabled = progress >= 0.95f;
            if (drum) drum.localRotation = rest * Quaternion.Euler(0,0, -(hits>0?18:0)-145*progress);
        }
        void LateUpdate()
        {
            if (shake<=0 || !world.playerCamera) return;
            shake = Mathf.Max(0,shake-Time.deltaTime);
            world.playerCamera.transform.position += Vector3.up * (.24f*shake*Mathf.Sin(shake*85));
        }
    }
}

