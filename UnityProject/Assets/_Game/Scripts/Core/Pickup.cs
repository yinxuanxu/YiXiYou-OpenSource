using System.Collections;
using UnityEngine;

namespace Zaomeng
{
    public enum PickupType { Coin, Health, Weapon, Armor }

    /// <summary>
    /// 掉落物。抛出去落地 → 上下浮动 → 玩家靠近时磁吸 → 拾取结算。
    /// 视觉全部用基础几何体拼，不依赖预制体。
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupType type;
        public int value = 1;

        [Header("磁吸")]
        public float magnetRange = 3.6f;
        public float magnetSpeed = 14f;
        public float collectRange = 0.9f;

        [Header("存活")]
        public float lifeTime = 60f;

        Transform visual;
        Transform player;
        float phase;
        float bornAt;
        Vector3 velocity;
        bool grounded;
        bool collected;
        MeshRenderer[] renderers;

        public static Pickup Spawn(PickupType type, int value, Vector3 position, Vector3 impulse)
        {
            GameObject go = new GameObject("Pickup_" + type);
            go.transform.position = position;
            Pickup p = go.AddComponent<Pickup>();
            p.type = type;
            p.value = value;
            p.Build();
            p.velocity = impulse;
            p.bornAt = Time.time;
            return p;
        }

        void Build()
        {
            GameObject root = new GameObject("Visual");
            root.transform.SetParent(transform, false);
            visual = root.transform;

            Color color;
            float emission;
            PrimitiveType shape;
            Vector3 scale;

            switch (type)
            {
                case PickupType.Coin:
                    color = new Color(1f, 0.82f, 0.25f);
                    emission = 0.5f;
                    shape = PrimitiveType.Sphere;
                    scale = Vector3.one * 0.34f;
                    break;
                case PickupType.Health:
                    color = new Color(0.95f, 0.3f, 0.35f);
                    emission = 0.6f;
                    shape = PrimitiveType.Sphere;
                    scale = Vector3.one * 0.4f;
                    break;
                case PickupType.Weapon:
                    color = new Color(0.75f, 0.85f, 1f);
                    emission = 0.45f;
                    shape = PrimitiveType.Cube;
                    scale = new Vector3(0.16f, 0.75f, 0.16f);
                    break;
                default:
                    color = new Color(0.4f, 0.75f, 1f);
                    emission = 0.45f;
                    shape = PrimitiveType.Cube;
                    scale = new Vector3(0.55f, 0.55f, 0.3f);
                    break;
            }

            GameObject body = GameObject.CreatePrimitive(shape);
            body.name = "Body";
            body.transform.SetParent(visual, false);
            body.transform.localScale = scale;
            Collider c = body.GetComponent<Collider>();
            if (c != null) Destroy(c);

            MeshRenderer mr = body.GetComponent<MeshRenderer>();
            mr.material = RuntimeMaterials.CreateEmissive(color, color * emission);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (type == PickupType.Weapon)
            {
                GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tip.name = "Tip";
                tip.transform.SetParent(visual, false);
                tip.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                tip.transform.localScale = new Vector3(0.3f, 0.12f, 0.3f);
                Destroy(tip.GetComponent<Collider>());
                MeshRenderer tmr = tip.GetComponent<MeshRenderer>();
                tmr.material = RuntimeMaterials.CreateEmissive(new Color(1f, 0.9f, 0.5f), new Color(0.8f, 0.6f, 0.1f));
                tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else if (type == PickupType.Armor)
            {
                GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                trim.name = "Trim";
                trim.transform.SetParent(visual, false);
                trim.transform.localPosition = new Vector3(0f, 0f, 0.16f);
                trim.transform.localScale = new Vector3(0.28f, 0.28f, 0.06f);
                Destroy(trim.GetComponent<Collider>());
                MeshRenderer tmr = trim.GetComponent<MeshRenderer>();
                tmr.material = RuntimeMaterials.CreateEmissive(new Color(1f, 0.9f, 0.5f), new Color(0.7f, 0.55f, 0.1f));
                tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        }

        void Start()
        {
            phase = Random.Range(0f, 6.28f);
            if (GameManager.Instance != null) player = GameManager.Instance.PlayerTransform;
        }

        void Update()
        {
            if (collected) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) dt = 0.016f;

            if (player == null && GameManager.Instance != null) player = GameManager.Instance.PlayerTransform;

            if (Time.time - bornAt > lifeTime)
            {
                Destroy(gameObject);
                return;
            }

            if (!grounded)
            {
                velocity.y += -32f * dt;
                Vector3 next = transform.position + velocity * dt;

                if (velocity.y < 0f)
                {
                    RaycastHit hit;
                    Vector3 origin = transform.position + Vector3.up * 0.3f;
                    if (Physics.Raycast(origin, Vector3.down, out hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.GetComponentInParent<Damageable>() == null && next.y <= hit.point.y + 0.35f)
                        {
                            next.y = hit.point.y + 0.35f;
                            grounded = true;
                            velocity = Vector3.zero;
                        }
                    }
                }

                transform.position = next;
            }

            // 浮动 + 自转
            phase += dt * 3f;
            if (visual != null)
            {
                visual.localPosition = new Vector3(0f, Mathf.Sin(phase) * 0.12f, 0f);
                visual.Rotate(Vector3.up, 150f * dt, Space.Self);
            }

            // 磁吸与拾取
            if (player != null)
            {
                Vector3 toPlayer = (player.position + Vector3.up * 0.8f) - transform.position;
                float dist = toPlayer.magnitude;

                if (dist < collectRange)
                {
                    Collect();
                    return;
                }

                if (dist < magnetRange)
                {
                    float pull = Mathf.Lerp(magnetSpeed, 2f, dist / magnetRange);
                    transform.position += toPlayer.normalized * pull * dt;
                    grounded = false;
                }
            }
        }

        void Collect()
        {
            if (collected) return;
            collected = true;

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.PlayerTransform != null)
            {
                switch (type)
                {
                    case PickupType.Coin:
                        gm.AddCoins(value);
                        gm.PopText(transform.position + Vector3.up * 0.6f, "+" + value, new Color(1f, 0.85f, 0.3f));
                        break;

                    case PickupType.Health:
                        Damageable hp = gm.PlayerTransform.GetComponent<Damageable>();
                        if (hp != null) hp.Heal(value);
                        gm.PopText(transform.position + Vector3.up * 0.6f, "+" + value + " 气血", new Color(0.45f, 1f, 0.55f));
                        break;

                    case PickupType.Weapon:
                        PlayerEquipment eqW = gm.PlayerTransform.GetComponent<PlayerEquipment>();
                        if (eqW != null && eqW.EquipWeapon())
                            gm.PopText(transform.position + Vector3.up * 0.6f, eqW.WeaponName, new Color(1f, 0.9f, 0.4f));
                        else
                            gm.AddCoins(8);
                        break;

                    case PickupType.Armor:
                        PlayerEquipment eqA = gm.PlayerTransform.GetComponent<PlayerEquipment>();
                        if (eqA != null && eqA.EquipArmor())
                            gm.PopText(transform.position + Vector3.up * 0.6f, eqA.ArmorName, new Color(0.5f, 0.85f, 1f));
                        else
                            gm.AddCoins(8);
                        break;
                }
            }

            StartCoroutine(CollectFx());
        }

        IEnumerator CollectFx()
        {
            float t = 0f;
            Vector3 start = visual != null ? visual.localScale : Vector3.one;
            while (t < 0.16f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.16f);
                if (visual != null) visual.localScale = start * (1f + k * 0.9f);
                if (renderers != null)
                {
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] == null) continue;
                        Color c = renderers[i].material.color;
                        c.a = 1f - k;
                        renderers[i].material.color = c;
                    }
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
