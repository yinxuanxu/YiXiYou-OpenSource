using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 第三人称轨道相机：鼠标控制 yaw/pitch、滚轮缩放、碰撞避让、锁定自动对准。
    /// 不依赖 Cinemachine，先跑通手感；后期要换成 Cinemachine 时只需替换本组件。
    /// </summary>
    [DisallowMultipleComponent]
    public class OrbitCamera : MonoBehaviour
    {
        [Header("目标")]
        public Transform target;
        public Vector3 pivotOffset = new Vector3(0f, 1.55f, 0f);

        [Header("距离")]
        public float distance = 5.2f;
        public float minDistance = 2.2f;
        public float maxDistance = 9f;
        public float zoomSpeed = 1.2f;

        [Header("旋转")]
        public float mouseSensitivity = 3.2f;
        public float minPitch = -22f;
        public float maxPitch = 62f;
        public float startPitch = 14f;
        public bool invertY = false;

        [Header("平滑")]
        public float followSmooth = 0.05f;
        public float rotationSmooth = 0.08f;

        [Header("碰撞")]
        public LayerMask collisionMask = ~0;
        public float collisionRadius = 0.3f;
        public float collisionOffset = 0.15f;

        [Header("锁定")]
        public LockOnSystem lockOn;
        public float lockDistanceBoost = 3.2f;
        public float lockHeightBoost = 1.6f;
        public float lockTurnSpeed = 6f;

        [Header("震屏")]
        public float shakeDamping = 7f;

        float yaw;
        float pitch;
        float currentDistance;
        float targetDistance;
        Vector3 pivotSmooth;
        Vector3 pivotVelocity;
        Vector3 posVelocity;
        float shakeAmount;
        float shakeTime;

        public void Shake(float strength, float duration)
        {
            shakeAmount = Mathf.Max(shakeAmount, strength);
            shakeTime = Mathf.Max(shakeTime, duration);
        }

        void Start()
        {
            yaw = transform.eulerAngles.y;
            pitch = startPitch;
            currentDistance = distance;
            targetDistance = distance;
            if (target != null) pivotSmooth = target.position + pivotOffset;
        }

        void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) dt = 0.016f;

            bool locked = lockOn != null && lockOn.IsLocked;

            if (locked)
            {
                Vector3 to = lockOn.CurrentTarget.position - (target.position + pivotOffset);
                if (to.sqrMagnitude > 0.01f)
                {
                    float desiredYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float desiredPitch = Mathf.Clamp(startPitch - to.y * 2.2f, minPitch, maxPitch);
                    yaw = Mathf.LerpAngle(yaw, desiredYaw, 1f - Mathf.Exp(-lockTurnSpeed * dt));
                    pitch = Mathf.Lerp(pitch, desiredPitch, 1f - Mathf.Exp(-lockTurnSpeed * dt));
                }

                float sizeBoost = Mathf.Clamp(lockOn.TargetSize * 0.6f, 0f, 4.5f);
                targetDistance = distance + lockDistanceBoost + sizeBoost;
                pivotSmooth = Vector3.SmoothDamp(pivotSmooth, target.position + pivotOffset + Vector3.up * lockHeightBoost, ref pivotVelocity, followSmooth);
            }
            else
            {
                if (!InkGoldUI.IsInputBlocked && Time.timeScale > 0.001f)
                {
                    float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
                    float my = Input.GetAxis("Mouse Y") * mouseSensitivity * (invertY ? 1f : -1f);
                    yaw += mx;
                    pitch = Mathf.Clamp(pitch + my, minPitch, maxPitch);

                    float scroll = Input.GetAxis("Mouse ScrollWheel");
                    if (Mathf.Abs(scroll) > 0.001f)
                        distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);
                }

                targetDistance = distance;
                pivotSmooth = Vector3.SmoothDamp(pivotSmooth, target.position + pivotOffset, ref pivotVelocity, followSmooth);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            Vector3 desiredPos = pivotSmooth + back * targetDistance;

            // 碰撞避让：从 pivot 往相机方向做球形扫描
            float allowed = targetDistance;
            RaycastHit hit;
            Vector3 dir = (desiredPos - pivotSmooth).normalized;
            if (Physics.SphereCast(pivotSmooth, collisionRadius, dir, out hit, targetDistance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Damageable>() == null)
                    allowed = Mathf.Max(minDistance * 0.6f, hit.distance - collisionOffset);
            }

            currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-18f * dt));
            Vector3 finalPos = pivotSmooth + back * currentDistance;

            if (shakeTime > 0f)
            {
                shakeTime -= Time.unscaledDeltaTime;
                shakeAmount = Mathf.Lerp(shakeAmount, 0f, shakeDamping * Time.unscaledDeltaTime);
                finalPos += new Vector3(
                    Random.Range(-1f, 1f) * shakeAmount,
                    Random.Range(-1f, 1f) * shakeAmount,
                    0f);
            }

            transform.position = Vector3.SmoothDamp(transform.position, finalPos, ref posVelocity, rotationSmooth);
            transform.rotation = rot;
        }

        public void SnapBehind()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            pitch = startPitch;
            pivotSmooth = target.position + pivotOffset;
            transform.position = pivotSmooth + Quaternion.Euler(pitch, yaw, 0f) * Vector3.back * distance;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
