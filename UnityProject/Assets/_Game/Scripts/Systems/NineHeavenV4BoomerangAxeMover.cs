using System;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 巨灵神 3A「回旋飞斧·金风倒卷」3D 宣花神斧投掷与回旋接斧驱动器（独立单类 MonoScript，0-GC）。
    /// </summary>
    public sealed class NineHeavenV4BoomerangAxeMover : MonoBehaviour
    {
        static readonly Collider[] HitBuf = new Collider[12];

        Transform ownerTransform;
        GameObject ownerGo;
        Transform spinVisual;
        Vector3 startPos;
        Vector3 forwardDir;
        Vector3 rightDir;
        float maxRange = 13.5f;
        float arcWidth = 3.2f;
        float flightDuration = 1.65f;
        float damage = 26f;
        float elapsed;
        float nextHitAllowedAt;
        Action onCaughtCallback;

        public void Initialize(
            Transform ownerTr, GameObject ownerObj, Transform visualToSpin,
            Vector3 origin, Vector3 dir, float range, float duration, float dmg, Action onCaught)
        {
            ownerTransform = ownerTr;
            ownerGo = ownerObj;
            spinVisual = visualToSpin != null ? visualToSpin : transform;
            startPos = origin;
            forwardDir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            rightDir = Vector3.Cross(Vector3.up, forwardDir).normalized;
            maxRange = Mathf.Clamp(range, 6f, 22f);
            arcWidth = maxRange * 0.22f;
            flightDuration = Mathf.Clamp(duration, 0.8f, 3.0f);
            damage = dmg;
            onCaughtCallback = onCaught;
            transform.position = origin;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            float dt = Time.deltaTime;
            elapsed += dt;
            float u = Mathf.Clamp01(elapsed / flightDuration);

            // 去程微向右弧甩出 -> 顶点悬停蓄力回切 -> 沿左侧弧线高速飞回巨灵神手中！
            Vector3 catchPos = ownerTransform != null
                ? ownerTransform.position + Vector3.up * 2.15f + ownerTransform.forward * 1.1f
                : startPos;

            float fwdK = Mathf.Sin(u * Mathf.PI); // 0 -> 1 -> 0
            float latK = Mathf.Sin(u * Mathf.PI * 2f) * 0.55f;
            Vector3 baseAnchor = Vector3.Lerp(startPos, catchPos, u * u);
            Vector3 pos = baseAnchor + forwardDir * (fwdK * maxRange) + rightDir * (latK * arcWidth);
            transform.position = pos;

            if (spinVisual != null)
                spinVisual.Rotate(Vector3.up, 1080f * dt, Space.Self);

            if (Time.time >= nextHitAllowedAt)
            {
                int n = Physics.OverlapSphereNonAlloc(pos, 2.05f, HitBuf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var col = HitBuf[i];
                    if (col == null) continue;
                    var dm = col.GetComponentInParent<Damageable>();
                    if (dm == null || !dm.IsAlive) continue;
                    if (ownerGo != null && dm.gameObject == ownerGo) continue;
                    if (dm.GetComponent<MythEnemyBase>() != null || dm.GetComponent<TravelEnemyAI>() != null) continue;

                    nextHitAllowedAt = Time.time + 0.48f;
                    Vector3 push = (dm.transform.position - pos); push.y = 0f;
                    dm.TakeDamage(new DamageInfo(damage, pos, (push.sqrMagnitude > 0.01f ? push.normalized : forwardDir) * 11f, ownerGo, heavy: true));
                    Sfx.HeavyHit();
                    Vfx.HitSpark(pos, InkGoldUI.GoldBright, 16, 5.2f);
                    break;
                }
            }

            if (u >= 1f)
            {
                onCaughtCallback?.Invoke();
                Vfx.HitSpark(catchPos, InkGoldUI.GoldBright, 12, 4.0f);
                Destroy(gameObject);
            }
        }
    }
}
