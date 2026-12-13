using System.Collections;
using UnityEngine;

namespace Zaomeng
{
    public enum EnemyState { Idle, Patrol, Chase, Windup, Recover, Hurt, Dead }

    /// <summary>
    /// 横版小怪/Boss 的轻量状态机：待机 → 巡逻 → 追击 → 前摇 → 出手 → 后摇。
    /// 前摇会变色预警，给玩家留出反应时间；Boss 有霸体，不会被普攻打断。
    /// </summary>
    [RequireComponent(typeof(Motor3D))]
    [DisallowMultipleComponent]
    public class EnemyAI : MonoBehaviour
    {
        [Header("身份")]
        public string displayName = "小妖";
        public bool isBoss;
        public bool stationary;

        [Header("感知")]
        public float detectRange = 12f;
        public float loseRange = 18f;
        public float attackRange = 2.2f;
        public float verticalTolerance = 3.5f;

        [Header("移动")]
        public float patrolSpeed = 1.6f;
        public float chaseSpeed = 4.2f;
        public float acceleration = 22f;
        public float patrolRadius = 4.5f;
        public float stopDistance = 1.5f;

        [Header("攻击")]
        public Hitbox hitbox;
        public float attackDamage = 8f;
        public float attackKnockback = 6f;
        public float windupTime = 0.5f;
        public float recoverTime = 0.55f;
        public float attackCooldown = 1.6f;
        public float attackLunge = 3.5f;

        [Header("受击")]
        public float hurtTime = 0.22f;
        public bool superArmor;

        [Header("表现")]
        public Transform visual;
        public float turnSpeed = 14f;
        public Color telegraphColor = new Color(1f, 0.35f, 0.15f);

        public EnemyState State { get; private set; }
        public Damageable Health { get; private set; }
        public int Facing { get; private set; } = -1;

        Motor3D motor;
        Transform target;
        Vector3 spawnPoint;
        float patrolTargetX;
        float idleUntil;
        float hurtUntil;
        float nextAttackAt;
        float speedX;
        float visualYaw;
        int attackVersion;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;

        void Awake()
        {
            motor = GetComponent<Motor3D>();
            Health = GetComponent<Damageable>();
            spawnPoint = transform.position;
            patrolTargetX = spawnPoint.x;
            visualYaw = -90f;

            if (hitbox == null) hitbox = GetComponentInChildren<Hitbox>();
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);

            renderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            if (Health != null)
            {
                Health.Damaged += OnDamaged;
                Health.Died += OnDied;
            }
        }

        void OnDisable()
        {
            if (Health != null)
            {
                Health.Damaged -= OnDamaged;
                Health.Died -= OnDied;
            }
        }

        void Start()
        {
            if (target == null && GameManager.Instance != null)
                target = GameManager.Instance.PlayerTransform;

            State = EnemyState.Idle;
            idleUntil = Time.time + Random.Range(0.2f, 0.9f);
        }

        void Update()
        {
            if (State == EnemyState.Dead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (target == null && GameManager.Instance != null)
                target = GameManager.Instance.PlayerTransform;

            if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            {
                speedX = Mathf.MoveTowards(speedX, 0f, acceleration * dt);
                motor.SetPlanarX(speedX);
                motor.Tick(dt);
                UpdateVisual(dt);
                return;
            }

            float dist = DistanceToTarget();
            bool canSee = CanSee(dist);

            float desiredSpeed = 0f;

            switch (State)
            {
                case EnemyState.Hurt:
                    if (Time.time >= hurtUntil) State = EnemyState.Chase;
                    break;

                case EnemyState.Windup:
                case EnemyState.Recover:
                    break;

                case EnemyState.Idle:
                    if (canSee) State = EnemyState.Chase;
                    else if (Time.time >= idleUntil)
                    {
                        State = EnemyState.Patrol;
                        PickPatrolTarget();
                    }
                    break;

                case EnemyState.Patrol:
                    if (canSee)
                    {
                        State = EnemyState.Chase;
                        break;
                    }
                    if (stationary) break;
                    {
                        float dx = patrolTargetX - transform.position.x;
                        if (Mathf.Abs(dx) < 0.35f)
                        {
                            State = EnemyState.Idle;
                            idleUntil = Time.time + Random.Range(0.8f, 2f);
                        }
                        else
                        {
                            float dir = Mathf.Sign(dx);
                            desiredSpeed = dir * patrolSpeed;
                            Face(dir);
                        }
                    }
                    break;

                case EnemyState.Chase:
                    if (target == null || dist > loseRange || !Health.IsAlive)
                    {
                        State = EnemyState.Patrol;
                        PickPatrolTarget();
                    }
                    else if (dist <= attackRange && Time.time >= nextAttackAt)
                    {
                        StartCoroutine(AttackRoutine());
                    }
                    else if (!stationary && dist > stopDistance)
                    {
                        float dir = Mathf.Sign(target.position.x - transform.position.x);
                        desiredSpeed = dir * chaseSpeed;
                        Face(dir);
                    }
                    else
                    {
                        Face(target.position.x - transform.position.x);
                    }
                    break;
            }

            speedX = Mathf.MoveTowards(speedX, desiredSpeed, acceleration * dt);
            motor.SetPlanarX(speedX);
            motor.Tick(dt);
            UpdateVisual(dt);
        }

        bool CanSee(float dist)
        {
            if (target == null) return false;
            if (!Health.IsAlive) return false;
            if (dist > detectRange) return false;
            return Mathf.Abs(target.position.y - transform.position.y) <= verticalTolerance;
        }

        float DistanceToTarget()
        {
            if (target == null) return 9999f;
            Vector3 a = target.position;
            Vector3 b = transform.position;
            return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
        }

        void PickPatrolTarget()
        {
            if (stationary)
            {
                patrolTargetX = spawnPoint.x;
                return;
            }
            patrolTargetX = spawnPoint.x + Random.Range(-patrolRadius, patrolRadius);
        }

        void Face(float dx)
        {
            if (dx > 0.01f) Facing = 1;
            else if (dx < -0.01f) Facing = -1;
        }

        void UpdateVisual(float dt)
        {
            if (visual == null) return;
            float targetYaw = Facing > 0 ? 90f : -90f;
            visualYaw = Mathf.LerpAngle(visualYaw, targetYaw, 1f - Mathf.Exp(-turnSpeed * dt));
            visual.rotation = Quaternion.Euler(0f, visualYaw, 0f);
        }

        IEnumerator AttackRoutine()
        {
            int version = ++attackVersion;
            State = EnemyState.Windup;
            nextAttackAt = Time.time + attackCooldown;

            if (target != null) Face(target.position.x - transform.position.x);
            SetTelegraph(true);

            float t = 0f;
            while (t < windupTime)
            {
                if (State == EnemyState.Dead || version != attackVersion) { SetTelegraph(false); yield break; }
                t += Time.deltaTime;
                yield return null;
            }

            SetTelegraph(false);
            if (State == EnemyState.Dead || version != attackVersion) yield break;

            motor.AddImpulse(new Vector3(Facing * attackLunge, 0f, 0f));
            if (hitbox != null)
            {
                hitbox.SetFacing(Facing);
                hitbox.SetDamage(attackDamage, attackKnockback, isBoss);
                hitbox.Strike(0.1f);
            }

            State = EnemyState.Recover;
            yield return new WaitForSeconds(recoverTime);

            if (State != EnemyState.Dead && version == attackVersion)
                State = EnemyState.Chase;
        }

        void SetTelegraph(bool on)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (on)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_Color", telegraphColor);
                    r.SetPropertyBlock(mpb);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (State == EnemyState.Dead) return;

            motor.AddImpulse(info.knockback);

            if (superArmor || State == EnemyState.Windup) return;

            State = EnemyState.Hurt;
            hurtUntil = Time.time + hurtTime;
            attackVersion++;
        }

        void OnDied(DamageInfo info)
        {
            if (State == EnemyState.Dead) return;

            State = EnemyState.Dead;
            attackVersion++;
            StopAllCoroutines();
            SetTelegraph(false);

            if (hitbox != null) hitbox.Cancel();
            motor.SetPlanarX(0f);
            motor.ClearImpulse();

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            LootDropper dropper = GetComponent<LootDropper>();
            if (dropper != null) dropper.Drop();

            if (GameManager.Instance != null) GameManager.Instance.RegisterKill(this);

            StartCoroutine(DeathRoutine());
        }

        IEnumerator DeathRoutine()
        {
            float t = 0f;
            float duration = isBoss ? 1.1f : 0.5f;
            Vector3 startScale = visual != null ? visual.localScale : transform.localScale;
            Quaternion startRot = visual != null ? visual.localRotation : Quaternion.identity;

            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                if (visual != null)
                {
                    visual.localRotation = startRot * Quaternion.Euler(0f, 0f, -85f * k * Facing);
                    visual.localScale = Vector3.Lerp(startScale, startScale * 0.7f, k);
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.5f);

            t = 0f;
            Vector3 startPos = transform.position;
            while (t < 0.4f)
            {
                t += Time.deltaTime;
                transform.position = startPos + Vector3.down * (t / 0.4f) * 1.2f;
                yield return null;
            }

            gameObject.SetActive(false);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, detectRange);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
