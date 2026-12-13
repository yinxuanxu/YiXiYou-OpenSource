using System.Collections;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 第三人称战斗：鼠标左键三连轻击、右键重击，锁定时自动转向目标。
    /// 命中时顿帧 + 震屏 + 飘字，延续横版原型的打击感方案。
    /// </summary>
    public class PlayerCombatTP : MonoBehaviour
    {
        [Header("引用")]
        public Hitbox hitbox;
        public ThirdPersonController controller;
        public LockOnSystem lockOn;
        public PlayerEquipment equipment;
        public OrbitCamera orbitCamera;

        [Header("轻击三连")]
        public float[] comboDamage = { 10f, 12f, 19f };
        public float[] comboDuration = { 0.36f, 0.36f, 0.52f };
        public float[] comboLunge = { 2.6f, 2.6f, 4.2f };
        public float comboWindow = 0.6f;

        [Header("重击")]
        public float heavyDamage = 28f;
        public float heavyDuration = 0.86f;
        public float heavyLunge = 5.5f;
        public float heavyKnockback = 13f;

        [Header("打击感")]
        public float hitStopLight = 0.035f;
        public float hitStopHeavy = 0.08f;

        [Header("按键")]
        public KeyCode lightKey = KeyCode.Mouse0;
        public KeyCode heavyKey = KeyCode.Mouse1;

        public int ComboIndex { get; private set; }

        float busyUntil;
        float comboResetAt;
        float lastHitStopAt;
        Damageable selfHealth;

        void Awake()
        {
            if (controller == null) controller = GetComponent<ThirdPersonController>();
            if (lockOn == null) lockOn = GetComponent<LockOnSystem>();
            if (equipment == null) equipment = GetComponent<PlayerEquipment>();
            selfHealth = GetComponent<Damageable>();
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.Hit += OnHit;
            if (selfHealth != null) selfHealth.Damaged += OnSelfDamaged;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.Hit -= OnHit;
            if (selfHealth != null) selfHealth.Damaged -= OnSelfDamaged;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (controller == null) return;

            bool gameOver = GameManager.Instance != null && GameManager.Instance.IsGameOver;
            bool busy = Time.time < busyUntil;
            controller.InputLocked = busy || gameOver;

            if (gameOver) return;

            if (Input.GetKeyDown(lightKey) && !busy) LightAttack();
            else if (Input.GetKeyDown(heavyKey) && !busy) HeavyAttack();
        }

        void LightAttack()
        {
            bool chain = Time.time <= comboResetAt;
            ComboIndex = chain ? (ComboIndex + 1) % comboDamage.Length : 0;

            int i = ComboIndex;
            float dur = comboDuration[Mathf.Clamp(i, 0, comboDuration.Length - 1)];
            busyUntil = Time.time + dur;
            comboResetAt = Time.time + dur + comboWindow;

            FaceTarget();
            controller.AddImpulse(transform.forward * comboLunge[i]);

            float dmg = comboDamage[i] + (equipment != null ? equipment.WeaponAttackBonus : 0);
            hitbox.SetDamage(dmg, 6f + i * 2f, i == comboDamage.Length - 1);
            hitbox.Strike(0.12f);
        }

        void HeavyAttack()
        {
            ComboIndex = 0;
            busyUntil = Time.time + heavyDuration;
            comboResetAt = 0f;

            FaceTarget();
            controller.AddImpulse(transform.forward * heavyLunge);

            float dmg = heavyDamage + (equipment != null ? equipment.WeaponAttackBonus : 0);
            hitbox.SetDamage(dmg, heavyKnockback, true);
            hitbox.Strike(0.16f);
        }

        void FaceTarget()
        {
            if (lockOn != null && lockOn.IsLocked)
            {
                controller.ForceLookAt(lockOn.CurrentTarget.position);
                return;
            }

            // 未锁定时，攻击瞬间朝相机正前方
            if (orbitCamera != null)
            {
                Vector3 fwd = orbitCamera.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f) controller.ForceLookAt(transform.position + fwd.normalized);
            }
        }

        void OnHit(Damageable target, DamageInfo info)
        {
            if (orbitCamera != null) ShakeCamera(info.heavy ? 0.22f : 0.09f, info.heavy ? 0.2f : 0.11f);
            if (GameManager.Instance != null)
                GameManager.Instance.PopDamage(info.hitPoint, Mathf.RoundToInt(info.amount), info.heavy);

            HitStop(info.heavy ? hitStopHeavy : hitStopLight);
        }

        void OnSelfDamaged(DamageInfo info)
        {
            if (controller != null) controller.AddImpulse(info.knockback);
            if (orbitCamera != null) ShakeCamera(0.16f, 0.2f);
            if (GameManager.Instance != null)
                GameManager.Instance.PopText(transform.position + Vector3.up * 2.2f, "-" + Mathf.RoundToInt(info.amount), new Color(1f, 0.35f, 0.3f));
        }

        void ShakeCamera(float strength, float duration)
        {
            if (orbitCamera != null) orbitCamera.Shake(strength, duration);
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
