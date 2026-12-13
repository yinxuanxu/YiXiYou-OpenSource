using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 玩家战斗：J 三段普攻（带前冲、连击窗口），K 旋风斩（范围伤害 + 冷却）。
    /// 命中时触发顿帧、震屏和伤害飘字，靠这三样在没有特效的情况下撑起打击感。
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [Header("引用")]
        public Hitbox hitbox;
        public PlayerController3D controller;
        public Motor3D motor;
        public PlayerEquipment equipment;
        public CameraFollow cameraFollow;
        public CharacterWobble wobble;

        [Header("普攻三连")]
        public float[] comboDamage = { 9f, 11f, 17f };
        public float[] comboKnockback = { 4.5f, 5f, 9.5f };
        public float[] comboLunge = { 4f, 4.5f, 7.5f };
        public float[] comboDuration = { 0.24f, 0.24f, 0.34f };
        public float comboWindow = 0.55f;

        [Header("技能·旋风斩")]
        public float skillDamage = 26f;
        public float skillRadius = 3.6f;
        public float skillKnockback = 11f;
        public float skillCooldown = 6f;
        public float skillDuration = 0.5f;

        [Header("打击感")]
        public float hitStopLight = 0.035f;
        public float hitStopHeavy = 0.075f;

        public KeyCode attackKey = KeyCode.J;
        public KeyCode skillKey = KeyCode.K;

        public int ComboIndex { get; private set; }
        public float SkillCooldownRemaining { get { return Mathf.Max(0f, skillReadyAt - Time.time); } }
        public float SkillCooldownPercent { get { return skillCooldown <= 0f ? 0f : Mathf.Clamp01(SkillCooldownRemaining / skillCooldown); } }

        float busyUntil;
        float comboResetAt;
        float skillReadyAt;
        float lastHitStopAt;
        bool skillActive;
        Damageable selfHealth;

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController3D>();
            if (motor == null) motor = GetComponent<Motor3D>();
            if (equipment == null) equipment = GetComponent<PlayerEquipment>();
            selfHealth = GetComponent<Damageable>();
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.Hit += OnHitboxHit;
            if (selfHealth != null) selfHealth.Damaged += OnSelfDamaged;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.Hit -= OnHitboxHit;
            if (selfHealth != null) selfHealth.Damaged -= OnSelfDamaged;
            Time.timeScale = 1f;
        }

        void OnSelfDamaged(DamageInfo info)
        {
            if (cameraFollow != null) cameraFollow.Shake(0.15f, 0.2f);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.PopText(transform.position + Vector3.up * 2.1f, "-" + Mathf.RoundToInt(info.amount), new Color(1f, 0.35f, 0.3f));
            }
        }

        void Update()
        {
            if (controller == null) return;

            bool gameOver = GameManager.Instance != null && GameManager.Instance.IsGameOver;
            bool busy = Time.time < busyUntil;
            controller.InputLocked = busy || gameOver;

            if (gameOver) return;

            if (Input.GetKeyDown(attackKey) && !busy) DoAttack();
            if (Input.GetKeyDown(skillKey) && !busy && !skillActive && SkillCooldownRemaining <= 0f) StartCoroutine(SkillRoutine());
        }

        void DoAttack()
        {
            bool chain = Time.time <= comboResetAt;
            ComboIndex = chain ? (ComboIndex + 1) % comboDamage.Length : 0;

            int i = ComboIndex;
            float duration = comboDuration[Mathf.Clamp(i, 0, comboDuration.Length - 1)];
            busyUntil = Time.time + duration;
            comboResetAt = Time.time + duration + comboWindow;

            int facing = controller.Facing;
            controller.ForceFacing(facing);
            motor.AddImpulse(new Vector3(facing * comboLunge[i], 0f, 0f));

            float damage = comboDamage[i] + (equipment != null ? equipment.WeaponAttackBonus : 0);
            hitbox.SetFacing(facing);
            hitbox.SetDamage(damage, comboKnockback[i], i == comboDamage.Length - 1);
            hitbox.Strike(0.1f);

            if (wobble != null) wobble.Punch(0.8f + i * 0.35f);
        }

        IEnumerator SkillRoutine()
        {
            skillActive = true;
            skillReadyAt = Time.time + skillCooldown;
            busyUntil = Time.time + skillDuration;

            int facing = controller.Facing;
            motor.ClearImpulse();
            controller.StopHorizontal();
            if (wobble != null) wobble.Punch(1.6f);
            if (cameraFollow != null) cameraFollow.Shake(0.16f, 0.28f);

            SpawnSkillFx();
            AoE();

            yield return new WaitForSeconds(skillDuration * 0.55f);
            AoE();

            yield return new WaitForSeconds(skillDuration * 0.45f);
            skillActive = false;
        }

        void AoE()
        {
            Vector3 center = transform.position + Vector3.up * 0.9f;
            Collider[] cols = Physics.OverlapSphere(center, skillRadius, ~0, QueryTriggerInteraction.Ignore);
            HashSet<Damageable> already = new HashSet<Damageable>();

            float damage = skillDamage + (equipment != null ? equipment.WeaponAttackBonus : 0);

            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null) continue;
                Damageable d = c.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive) continue;
                if (d.gameObject == gameObject) continue;
                if (already.Contains(d)) continue;
                already.Add(d);

                Vector3 dir = d.transform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.right * controller.Facing;
                dir.Normalize();

                DamageInfo info = new DamageInfo(damage, d.transform.position + Vector3.up, dir * skillKnockback, gameObject, true);
                d.TakeDamage(info);

                if (GameManager.Instance != null)
                    GameManager.Instance.PopDamage(info.hitPoint, Mathf.RoundToInt(damage), true);
            }

            if (already.Count > 0)
            {
                if (cameraFollow != null) cameraFollow.Shake(0.22f, 0.22f);
                HitStop(hitStopHeavy);
            }
        }

        void SpawnSkillFx()
        {
            GameObject fx = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fx.name = "FX_Whirlwind";
            Collider col = fx.GetComponent<Collider>();
            if (col != null) Destroy(col);

            fx.transform.position = transform.position + Vector3.up * 0.35f;
            fx.transform.localScale = new Vector3(0.4f, 0.06f, 0.4f);

            MeshRenderer mr = fx.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.material = RuntimeMaterials.CreateTransparent(new Color(1f, 0.82f, 0.25f, 0.6f));

            StartCoroutine(AnimateRing(fx.transform, mr, 0.32f));
        }

        IEnumerator AnimateRing(Transform ring, MeshRenderer mr, float duration)
        {
            float t = 0f;
            Color baseColor = new Color(1f, 0.82f, 0.25f, 0.6f);
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float size = Mathf.Lerp(0.5f, skillRadius * 2f, 1f - Mathf.Pow(1f - k, 3f));
                ring.localScale = new Vector3(size, 0.06f, size);

                Color c = baseColor;
                c.a = baseColor.a * (1f - k);
                mr.material.color = c;
                yield return null;
            }
            Destroy(ring.gameObject);
        }

        void OnHitboxHit(Damageable target, DamageInfo info)
        {
            if (cameraFollow != null)
                cameraFollow.Shake(info.heavy ? 0.2f : 0.07f, info.heavy ? 0.18f : 0.1f);

            if (GameManager.Instance != null)
                GameManager.Instance.PopDamage(info.hitPoint, Mathf.RoundToInt(info.amount), info.heavy);

            HitStop(info.heavy ? hitStopHeavy : hitStopLight);
        }

        void HitStop(float duration)
        {
            if (Time.time < lastHitStopAt) return;
            lastHitStopAt = Time.time + duration + 0.04f;
            StartCoroutine(HitStopRoutine(duration));
        }

        IEnumerator HitStopRoutine(float duration)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
        }
    }
}
