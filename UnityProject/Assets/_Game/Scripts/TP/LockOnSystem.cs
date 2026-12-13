using System;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 锁定系统：Tab 锁定最近的可见敌人，Q 切换目标，目标死亡/超距/按 Tab 脱锁。
    /// 锁定后角色面向目标，相机自动绕到目标方向并拉远。
    /// </summary>
    [DisallowMultipleComponent]
    public class LockOnSystem : MonoBehaviour
    {
        [Header("搜索")]
        public float maxDistance = 22f;
        public float maxAngle = 75f;
        public LayerMask enemyMask = ~0;
        public float breakDistance = 28f;

        [Header("按键")]
        public KeyCode lockKey = KeyCode.Tab;
        public KeyCode switchKey = KeyCode.Q;

        [Header("表现")]
        public bool drawGizmos = true;

        public Transform CurrentTarget { get; private set; }
        public bool IsLocked { get { return CurrentTarget != null; } }
        public float TargetSize { get; private set; }
        public event Action<Transform> TargetChanged;

        readonly Collider[] buffer = new Collider[48];

        void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            {
                if (IsLocked) Clear();
                return;
            }

            if (Input.GetKeyDown(lockKey))
            {
                if (IsLocked) Clear();
                else AcquireBest();
            }

            if (IsLocked && Input.GetKeyDown(switchKey)) SwitchTarget();

            if (IsLocked)
            {
                if (!IsValid(CurrentTarget) || FlatDistance(CurrentTarget) > breakDistance)
                    Clear();
            }
        }

        void AcquireBest()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, maxDistance, buffer, enemyMask, QueryTriggerInteraction.Ignore);

            Transform best = null;
            float bestScore = float.MaxValue;
            float bestSize = 0f;

            Vector3 forward = transform.forward;

            for (int i = 0; i < count; i++)
            {
                Collider c = buffer[i];
                if (c == null) continue;
                Damageable d = c.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive) continue;

                Vector3 to = d.transform.position - transform.position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.1f || dist > maxDistance) continue;

                float angle = Vector3.Angle(forward, to);
                if (angle > maxAngle) continue;

                // 评分：距离权重 + 角度权重（优先正前方近处）
                float score = dist + angle * 0.16f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = d.transform;
                    Renderer r = d.GetComponentInChildren<Renderer>();
                    bestSize = r != null ? r.bounds.size.magnitude : 1.8f;
                }
            }

            if (best != null) SetTarget(best, bestSize);
        }

        void SwitchTarget()
        {
            if (CurrentTarget == null) return;

            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, maxDistance, buffer, enemyMask, QueryTriggerInteraction.Ignore);

            Transform best = null;
            float bestDelta = 360f;
            float bestSize = TargetSize;
            float currentAngle = AngleFromCamera(CurrentTarget);

            for (int i = 0; i < count; i++)
            {
                Collider c = buffer[i];
                if (c == null) continue;
                Damageable d = c.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive) continue;
                if (d.transform == CurrentTarget) continue;
                if (FlatDistance(d.transform) > maxDistance) continue;

                float a = AngleFromCamera(d.transform);
                float delta = Mathf.DeltaAngle(currentAngle, a);
                if (delta <= 0f) delta += 360f;
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = d.transform;
                    Renderer r = d.GetComponentInChildren<Renderer>();
                    bestSize = r != null ? r.bounds.size.magnitude : 1.8f;
                }
            }

            if (best != null) SetTarget(best, bestSize);
            else Clear();
        }

        float AngleFromCamera(Transform t)
        {
            Camera cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : transform.forward;
            fwd.y = 0f;
            Vector3 to = t.position - transform.position;
            to.y = 0f;
            return Vector3.Angle(fwd, to);
        }

        bool IsValid(Transform t)
        {
            if (t == null) return false;
            Damageable d = t.GetComponentInParent<Damageable>();
            return d != null && d.IsAlive;
        }

        float FlatDistance(Transform t)
        {
            Vector3 a = t.position - transform.position;
            a.y = 0f;
            return a.magnitude;
        }

        void SetTarget(Transform t, float size)
        {
            CurrentTarget = t;
            TargetSize = size;
            if (TargetChanged != null) TargetChanged(t);
        }

        public void Clear()
        {
            if (CurrentTarget == null) return;
            CurrentTarget = null;
            TargetSize = 0f;
            if (TargetChanged != null) TargetChanged(null);
        }

        void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, maxDistance);
            if (CurrentTarget != null)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
                Gizmos.DrawLine(transform.position + Vector3.up * 1.5f, CurrentTarget.position + Vector3.up * 1.5f);
            }
        }
    }
}
