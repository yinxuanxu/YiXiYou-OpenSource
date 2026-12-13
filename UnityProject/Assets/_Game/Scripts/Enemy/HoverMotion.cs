using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 静态网格敌人的程序化动作：上下浮动 + 轻微摇摆 + 受击抖动。
    /// AI 生成的模型没有骨骼，靠整体位移/旋转做出「活着」的感觉。
    /// </summary>
    public class HoverMotion : MonoBehaviour
    {
        [Header("浮动")]
        public float bobAmplitude = 0.10f;
        public float bobSpeed = 2.0f;
        [Tooltip("翅膀张开角度的静止偏移（度），用来微调造型")]
        public float idleTiltDeg = 0f;

        [Header("摇摆")]
        public float swayDeg = 4f;
        public float swaySpeed = 1.3f;

        [Header("受击抖动")]
        public float hitShake = 0.18f;

        Transform visual;
        Vector3 baseLocalPos;
        float t;
        float shake;
        Damageable health;

        void Awake()
        {
            // 找第一个带 Renderer 的子物体做视觉节点；找不到就动自己
            visual = null;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.transform != transform) { visual = r.transform; break; }
            }
            if (visual == null) visual = transform;
            baseLocalPos = visual.localPosition;

            health = GetComponent<Damageable>();
            if (health != null) health.Damaged += OnDamaged;
        }

        void OnDestroy()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo info)
        {
            shake = hitShake;
        }

        void Update()
        {
            t += Time.deltaTime;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.6f);

            float bob = Mathf.Sin(t * bobSpeed) * bobAmplitude;
            Vector3 jitter = Random.insideUnitSphere * shake * 0.35f;

            if (visual != transform)
            {
                visual.localPosition = baseLocalPos + new Vector3(jitter.x * 0.4f, bob + jitter.y, jitter.z * 0.4f);
                float sway = Mathf.Sin(t * swaySpeed) * swayDeg;
                visual.localRotation = Quaternion.Euler(idleTiltDeg + Mathf.Sin(t * 1.7f) * sway * 0.35f, 0f, sway);
            }
            else
            {
                transform.position += new Vector3(0f, bob * Time.deltaTime * 4f, 0f);
            }
        }
    }
}
