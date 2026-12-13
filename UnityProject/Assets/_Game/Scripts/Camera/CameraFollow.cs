using UnityEngine;

namespace Zaomeng
{
    /// <summary>平滑跟随 + 朝向前瞻 + 边界限制 + 震屏。</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 3.4f, -12f);

        [Header("跟随")]
        public float smoothTime = 0.12f;
        public float lookAhead = 2.2f;
        public float lookAheadSmooth = 0.35f;

        [Header("边界")]
        public float minX = -6f;
        public float maxX = 62f;
        public float minY = 3f;
        public float maxY = 8f;

        [Header("震屏")]
        public float shakeDamping = 6f;

        [Header("纵向跑图模式（自动检测，无需手动设置）")]
        [Tooltip("true: 相机跟随目标 Z 前进并始终看向目标（TravelController 场景自动开启）；false: 旧 2.5D 横版行为")]
        public bool followZ = false;
        public bool lookAtTarget = false;

        Camera cam;
        Vector3 velocity;
        float currentLookAhead;
        float lookAheadVelocity;
        float shakeAmount;
        float shakeTime;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (target == null && GameManager.Instance != null)
                target = GameManager.Instance.PlayerTransform;

            // 纵向跑图场景（TravelController）自动切换：跟随 Z 前进 + 看向角色
            if (target != null && target.GetComponent<TravelController>() != null)
            {
                followZ = true;
                lookAtTarget = true;
            }
        }

        void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) dt = 0.016f;

            float facing = 1f;
            PlayerController3D pc = target.GetComponent<PlayerController3D>();
            if (pc != null) facing = pc.Facing;

            currentLookAhead = Mathf.SmoothDamp(currentLookAhead, facing * lookAhead, ref lookAheadVelocity, lookAheadSmooth);

            Vector3 desired = target.position + offset;
            if (followZ) desired.z += currentLookAhead;   // 纵向：沿前进方向(Z)前瞻
            else desired.x += currentLookAhead;           // 横版：沿 X 前瞻

            desired.x = Mathf.Clamp(desired.x, minX, maxX);
            desired.y = Mathf.Clamp(desired.y, minY, maxY);

            Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
            if (!followZ) pos.z = offset.z;               // 仅横版锁 Z

            // 防穿墙：从角色往相机方向做球形检测，被挡住就把相机拉近（隧道/贴墙时不再穿进内壁）
            if (followZ && target != null)
            {
                Vector3 origin = target.position + Vector3.up * 1.2f;
                Vector3 dir = pos - origin;
                float dist = dir.magnitude;
                if (dist > 0.01f)
                {
                    dir /= dist;
                    if (Physics.SphereCast(origin, 0.35f, dir, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                        pos = origin + dir * Mathf.Max(0.6f, hit.distance - 0.1f);
                }
            }

            if (shakeTime > 0f)
            {
                shakeTime -= Time.unscaledDeltaTime;
                shakeAmount = Mathf.Lerp(shakeAmount, 0f, shakeDamping * Time.unscaledDeltaTime);
                pos += new Vector3(
                    Random.Range(-1f, 1f) * shakeAmount,
                    Random.Range(-1f, 1f) * shakeAmount,
                    followZ ? Random.Range(-1f, 1f) * shakeAmount : 0f);
            }

            transform.position = pos;

            if (lookAtTarget)
            {
                Vector3 lookPoint = target.position + new Vector3(0f, 1.2f, 0f);
                Quaternion look = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, look, 1f - Mathf.Exp(-10f * dt));
            }
        }

        public void Shake(float strength, float duration)
        {
            shakeAmount = Mathf.Max(shakeAmount, strength);
            shakeTime = Mathf.Max(shakeTime, duration);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            desired.x = Mathf.Clamp(desired.x, minX, maxX);
            desired.y = Mathf.Clamp(desired.y, minY, maxY);
            desired.z = offset.z;
            transform.position = desired;
            velocity = Vector3.zero;
        }
    }
}
