using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 灵蕴光球（避免和旧版 Pickup 重名）
    /// 灵蕴掉落物：打死敌人后掉出的小光球，靠近会被吸过来并加灵蕴。
    /// 纯程序化生成，不依赖美术资源。
    /// </summary>
    public class EssenceOrb : MonoBehaviour
    {
        public int value = 5;
        public float magnetRange = 3.2f;
        public float attractSpeed = 9f;

        Transform target;
        float born;
        float bobPhase;

        public static EssenceOrb Spawn(Vector3 pos, int value, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "LingYun";
            go.transform.position = pos + Vector3.up * 0.6f;
            go.transform.localScale = Vector3.one * 0.22f;

            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = RuntimeMaterials.CreateEmissive(color, color * 2.5f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var p = go.AddComponent<EssenceOrb>();
            p.value = value;
            p.born = Time.time;
            p.bobPhase = Random.Range(0f, 6f);
            return p;
        }

        void Start()
        {
            var player = GameObject.Find("Player");
            if (player != null) target = player.transform;
        }

        void Update()
        {
            if (target == null)
            {
                var player = GameObject.Find("Player");
                if (player != null) target = player.transform;
                return;
            }

            float age = Time.time - born;

            // 刚掉出来时向上弹出一点，然后开始浮动
            float bob = Mathf.Sin((Time.time + bobPhase) * 3f) * 0.08f;
            transform.Rotate(Vector3.up, 180f * Time.deltaTime, Space.World);

            Vector3 toPlayer = target.position + Vector3.up * 0.9f - transform.position;
            float dist = toPlayer.magnitude;

            if (age > 0.35f && dist < magnetRange)
            {
                // 吸附：越近越快
                float speed = attractSpeed * Mathf.Clamp01(1.2f - dist / magnetRange) + 4f;
                transform.position += toPlayer.normalized * speed * Time.deltaTime;
            }
            else
            {
                transform.position += Vector3.up * bob * Time.deltaTime;
            }

            if (dist < 0.65f)
            {
                Progress.AddEssence(value);
                Sfx.Hit(0.25f);
                Destroy(gameObject);
            }
        }
    }
}
