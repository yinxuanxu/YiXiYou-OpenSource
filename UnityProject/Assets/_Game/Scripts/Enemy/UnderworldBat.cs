using UnityEngine;

namespace Zaomeng
{
    [RequireComponent(typeof(Damageable), typeof(SphereCollider))]
    public sealed class UnderworldBat : MonoBehaviour
    {
        public enum Flight { Roost, Circle, Windup, Dive, Recover, Hurt, Dead }

        public Transform player;
        public Transform leftWing;
        public Transform rightWing;
        public GameObject warning;
        public UnderworldBat partner;
        public Vector2 arenaMin;
        public Vector2 arenaMax;
        public float floorHeight;
        public float wingOffset;
        public float firstAttackDelay = 1f;
        public Flight State { get; private set; }

        Damageable health, playerHealth;
        SphereCollider hitbox;
        Vector3 home, diveEnd, diveStart;
        float until, nextAttack, waveTime;
        bool dealtDamage;

        void Awake()
        {
            home = transform.position;
            health = GetComponent<Damageable>();
            hitbox = GetComponent<SphereCollider>();
            playerHealth = player.GetComponent<Damageable>();
            health.Damaged += Stagger;
            health.Died += Die;
            // The combat overlap still finds this collider. It cannot body-block the player.
            if (player.TryGetComponent(out CharacterController body)) Physics.IgnoreCollision(hitbox, body);
            SetState(Flight.Roost);
        }

        void OnDestroy()
        {
            if (!health) return;
            health.Damaged -= Stagger;
            health.Died -= Die;
        }

        bool InArena(Vector3 p) => p.x >= arenaMin.x && p.x <= arenaMax.x
            && p.z >= arenaMin.y && p.z <= arenaMax.y
            && p.y >= floorHeight - .4f && p.y <= floorHeight + 1.85f;

        void Update()
        {
            if (Time.deltaTime <= 0 || State == Flight.Dead || !playerHealth) return;
            float now = Time.time;
            bool canEngage = playerHealth.IsAlive && InArena(player.position);
            if (!canEngage)
            {
                if (State != Flight.Roost) SetState(Flight.Roost);
                FlyTo(home, 3.6f);
                Pose(-57f);
                return;
            }

            waveTime += Time.deltaTime;
            switch (State)
            {
                case Flight.Roost:
                    nextAttack = now + firstAttackDelay;
                    SetState(Flight.Circle);
                    break;
                case Flight.Circle:
                    float angle = waveTime * 1.7f + wingOffset;
                    Vector3 orbit = player.position + new Vector3(Mathf.Cos(angle) * 1.35f,
                        1.42f + .21f * Mathf.Sin(angle * 2f), Mathf.Sin(angle) * 1.35f);
                    FlyTo(ClampFlight(orbit), 3f);
                    Face(player.position);
                    if (now >= nextAttack && (!partner || (partner.State != Flight.Windup && partner.State != Flight.Dive)))
                    {
                        diveEnd = ClampFlight(player.position + Vector3.up * .98f);
                        diveStart = transform.position;
                        SetState(Flight.Windup, .68f);
                    }
                    break;
                case Flight.Windup:
                    Face(diveEnd);
                    if (now >= until)
                    {
                        dealtDamage = false;
                        SetState(Flight.Dive, .34f);
                    }
                    break;
                case Flight.Dive:
                    Vector3 before = transform.position;
                    transform.position = Vector3.Lerp(diveStart, diveEnd, 1f - Mathf.Clamp01((until - now) / .34f));
                    TryDiveHit(before, transform.position);
                    if (now >= until)
                    {
                        nextAttack = now + 2.35f;
                        SetState(Flight.Recover, .76f);
                    }
                    break;
                case Flight.Recover:
                    // The bat stays at staff height for a readable counterattack window.
                    if (now >= until) SetState(Flight.Circle);
                    break;
                case Flight.Hurt:
                    if (now >= until) SetState(Flight.Circle);
                    break;
            }

            float frequency = State == Flight.Dive ? 23f : 15f;
            if (State == Flight.Windup) Pose(11f + Mathf.Sin(waveTime * 21f) * 9f);
            else Pose(Mathf.Sin(waveTime * frequency) * (State == Flight.Recover ? 17f : 48f));
        }

        Vector3 ClampFlight(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, arenaMin.x + .15f, arenaMax.x - .15f);
            p.z = Mathf.Clamp(p.z, arenaMin.y + .15f, arenaMax.y - .15f);
            p.y = Mathf.Clamp(p.y, floorHeight + .95f, home.y);
            return p;
        }

        void TryDiveHit(Vector3 start, Vector3 end)
        {
            if (dealtDamage) return;
            Vector3 target = player.position + Vector3.up * .98f;
            Vector3 move = end - start;
            float t = move.sqrMagnitude > .0001f
                ? Mathf.Clamp01(Vector3.Dot(target - start, move) / move.sqrMagnitude) : 0;
            if ((Vector3.Lerp(start, end, t) - target).sqrMagnitude > .59f * .59f) return;

            dealtDamage = true;
            Vector3 away = Vector3.ProjectOnPlane(target - diveStart, Vector3.up).normalized;
            playerHealth.TakeDamage(new DamageInfo(6f, target, away * .7f, gameObject));
        }

        void FlyTo(Vector3 point, float speed) =>
            transform.position = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);

        void Face(Vector3 point)
        {
            Vector3 forward = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (forward.sqrMagnitude > .0025f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(forward), 560f * Time.deltaTime);
        }

        void Pose(float pitch)
        {
            leftWing.localRotation = Quaternion.Euler(0, 0, pitch);
            rightWing.localRotation = Quaternion.Euler(0, 0, -pitch);
        }

        void SetState(Flight state, float duration = 0)
        {
            State = state;
            until = Time.time + duration;
            if (warning) warning.SetActive(state == Flight.Windup);
        }

        void Stagger(DamageInfo _)
        {
            if (!health.IsAlive) return;
            nextAttack = Time.time + 1.5f;
            SetState(Flight.Hurt, .26f);
        }

        void Die(DamageInfo hit)
        {
            SetState(Flight.Dead);
            hitbox.enabled = false;
            Sfx.EnemyDeath(false);
            if (hit.source == player.gameObject)
            {
                SkillProgress.NotifyKill();
                EssenceOrb.Spawn(new Vector3(transform.position.x, floorHeight + .08f, transform.position.z),
                    4, new Color(.64f, .79f, .92f));
            }
            Destroy(gameObject);
        }
    }
}
