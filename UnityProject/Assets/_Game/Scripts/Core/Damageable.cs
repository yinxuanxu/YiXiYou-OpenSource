using System;
using System.Collections;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 通用生命值组件。玩家和敌人共用，只负责扣血、发事件、闪白。
    /// 死亡后的表现（倒地、掉落、结算）交给各自的业务脚本处理。
    /// 注意：MonoBehaviour 的类名必须与文件名一致，否则无法序列化到场景。
    /// </summary>
    [DisallowMultipleComponent]
    public class Damageable : MonoBehaviour, IDamageable
    {
        [Header("生命值")]
        public float maxHealth = 100f;

        [Header("受击保护")]
        [Tooltip("受击后的无敌时间，防止一次挥击被重复结算")]
        public float invulnerableAfterHit = 0.1f;
        [Tooltip("永久无敌，调试用")]
        public bool invulnerable;
        internal bool FireFormActive { get; set; }
        /// <summary>外部减伤/增伤倍率（供葫芦泡酒「铁骨银针/火枣冰莲」或识破霸体叠加，1=常态）。</summary>
        public float ExternalDamageTakenMultiplier { get; set; } = 1f;
        /// <summary>当前是否处于霸体护身态（免疫轻受击硬直与打断）。</summary>
        public bool HasSuperArmor { get; set; }

        [Header("受击反馈")]
        public Color flashColor = new Color(1f, 0.55f, 0.55f, 1f);
        public float flashDuration = 0.09f;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;
        public event Action<float, float> HealthChanged;
        public Func<DamageInfo, bool> IncomingHitInterceptor;

        float health;
        float invulnerableUntil;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        Coroutine flashRoutine;
        bool dead;

        public float Health { get { return health; } }
        public float CurrentHealth { get { return health; } }
        public float MaxHealth { get { return maxHealth; } }
        public float HealthPercent { get { return maxHealth <= 0f ? 0f : Mathf.Clamp01(health / maxHealth); } }
        public bool IsAlive { get { return !dead && health > 0f; } }

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
            health = maxHealth;
        }

        void Start()
        {
            RaiseHealthChanged();
        }

        public void ResetHealth()
        {
            dead = false;
            health = maxHealth;
            invulnerableUntil = 0f;
            ClearFlash();
            RaiseHealthChanged();
        }

        public void SetMaxHealth(float value, bool healToFull)
        {
            maxHealth = Mathf.Max(1f, value);
            health = healToFull ? maxHealth : Mathf.Min(health, maxHealth);
            RaiseHealthChanged();
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            health = Mathf.Min(maxHealth, health + amount);
            RaiseHealthChanged();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive || invulnerable || FireFormActive) return;
            if (!info.isDot && IncomingHitInterceptor != null && IncomingHitInterceptor(info)) return;
            if (!info.isDot && Time.time < invulnerableUntil) return;

            var status = GetComponent<RealmStatus>();
            if (status != null) info.amount *= status.IncomingDamageMultiplier;
            float extMul = Mathf.Clamp(ExternalDamageTakenMultiplier, 0.10f, 3.0f);
            if (!Mathf.Approximately(extMul, 1f)) info.amount *= extMul;

            if (!info.isDot) invulnerableUntil = Time.time + invulnerableAfterHit;
            health = Mathf.Max(0f, health - Mathf.Max(0f, info.amount));

            if (Damaged != null) Damaged(info);
            RaiseHealthChanged();

            if (!info.isDot)
            {
                if (flashRoutine != null) StopCoroutine(flashRoutine);
                flashRoutine = StartCoroutine(FlashRoutine());
            }

            if (health <= 0f && !dead)
            {
                dead = true;
                if (Died != null) Died(info);
            }
        }

        internal void KillFromFall()
        {
            if (!IsAlive) return;
            var info = new DamageInfo(health, transform.position, Vector3.zero, null);
            health = 0f;
            dead = true;
            Damaged?.Invoke(info);
            RaiseHealthChanged();
            Died?.Invoke(info);
        }

        void RaiseHealthChanged()
        {
            if (HealthChanged != null) HealthChanged(health, maxHealth);
        }

        IEnumerator FlashRoutine()
        {
            SetFlash(flashColor);
            yield return new WaitForSeconds(flashDuration);
            ClearFlash();
            flashRoutine = null;
        }

        void SetFlash(Color c)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_Color", c);
                mpb.SetColor("_EmissionColor", c * 0.35f);
                r.SetPropertyBlock(mpb);
            }
        }

        void ClearFlash()
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].SetPropertyBlock(null);
            }
        }
    }
}
