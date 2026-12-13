using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 攻击判定盒。挂在攻击者身上，调用 Strike() 打开一个短暂的判定窗口，
    /// 窗口内每帧做一次 OverlapBox，同一次挥击对同一目标只结算一次。
    /// 角色根节点不旋转，所以判定盒按 facing 手动翻到前方。
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        [Header("归属")]
        public GameObject owner;

        [Header("判定形状（本地偏移，X 为前方）")]
        public Vector3 localCenter = new Vector3(0.95f, 0.9f, 0f);
        public Vector3 halfExtents = new Vector3(0.85f, 0.8f, 0.9f);

        [Header("目标")]
        public LayerMask targetMask = ~0;
        public int maxTargets = 8;

        [Header("伤害")]
        public float damage = 10f;
        public float knockback = 5f;
        public bool heavy;

        public event Action<Damageable, DamageInfo> Hit;

        readonly Collider[] buffer = new Collider[32];
        readonly HashSet<Damageable> hitThisSwing = new HashSet<Damageable>();
        Coroutine swing;
        int facing = 1;

        public void SetFacing(int f)
        {
            facing = f >= 0 ? 1 : -1;
        }

        public void SetDamage(float amount, float knockbackForce, bool isHeavy)
        {
            damage = amount;
            knockback = knockbackForce;
            heavy = isHeavy;
        }

        /// <summary>开始一次挥击判定。window 为判定持续时长，建议 0.06~0.12 秒。</summary>
        public void Strike(float window = 0.09f)
        {
            if (!isActiveAndEnabled) return;
            if (swing != null) StopCoroutine(swing);
            hitThisSwing.Clear();
            swing = StartCoroutine(SwingRoutine(Mathf.Max(0.01f, window)));
        }

        public void Cancel()
        {
            if (swing != null) StopCoroutine(swing);
            swing = null;
            hitThisSwing.Clear();
        }

        IEnumerator SwingRoutine(float window)
        {
            float end = Time.time + window;
            while (Time.time < end)
            {
                Detect();
                yield return null;
            }
            swing = null;
        }

        void Detect()
        {
            Vector3 center = transform.TransformPoint(new Vector3(localCenter.x * facing, localCenter.y, localCenter.z));
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, buffer, Quaternion.identity, targetMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider col = buffer[i];
                if (col == null) continue;
                if (owner != null && col.transform.IsChildOf(owner.transform)) continue;

                Damageable target = col.GetComponentInParent<Damageable>();
                if (target == null || !target.IsAlive) continue;
                if (hitThisSwing.Contains(target)) continue;
                if (hitThisSwing.Count >= maxTargets) break;

                hitThisSwing.Add(target);

                Vector3 from = owner != null ? owner.transform.position : transform.position;
                Vector3 dir = target.transform.position - from;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.right * facing;
                dir.Normalize();

                DamageInfo info = new DamageInfo(
                    damage,
                    col.ClosestPoint(center),
                    dir * knockback,
                    owner != null ? owner : gameObject,
                    heavy
                );

                target.TakeDamage(info);
                if (Hit != null) Hit(target, info);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.55f);
            Vector3 center = transform.TransformPoint(new Vector3(localCenter.x * facing, localCenter.y, localCenter.z));
            Gizmos.DrawWireCube(center, halfExtents * 2f);
        }
    }
}
