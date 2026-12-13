using UnityEngine;

namespace Zaomeng
{
    /// <summary>物品掉落：地上的小方块，靠近自动拾取进背包。</summary>
    public class ItemPickup : MonoBehaviour
    {
        public int itemId;
        public int count = 1;
        public float magnetRange = 3.2f;

        Transform player;
        float born;
        float bobPhase;

        public static void Spawn(Vector3 pos, int id, int count)
        {
            var def = ItemDb.Get(id);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Item_" + (def != null ? def.name : id.ToString());
            go.transform.position = pos + Vector3.up * 0.7f + Random.insideUnitSphere * 0.4f;
            go.transform.localScale = new Vector3(0.26f, 0.26f, 0.26f);

            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            var mr = go.GetComponent<MeshRenderer>();
            Color itemCol = def != null ? def.color : Color.white;
            mr.sharedMaterial = RuntimeMaterials.CreateEmissive(itemCol, itemCol * 1.6f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var p = go.AddComponent<ItemPickup>();
            p.itemId = id;
            p.count = count;
            p.born = Time.time;
            p.bobPhase = Random.Range(0f, 6f);
        }

        void Update()
        {
            if (player == null)
            {
                var go = GameObject.Find("Player");
                if (go != null) player = go.transform;
                return;
            }

            float age = Time.time - born;
            transform.Rotate(Vector3.up, 120f * Time.deltaTime, Space.World);
            transform.position += Vector3.up * Mathf.Sin((Time.time + bobPhase) * 2.4f) * 0.12f * Time.deltaTime;

            Vector3 to = player.position + Vector3.up * 0.9f - transform.position;
            float dist = to.magnitude;

            if (age > 0.3f && dist < magnetRange)
                transform.position += to.normalized * (6f + (1f - dist / magnetRange) * 6f) * Time.deltaTime;

            if (dist < 0.8f)
            {
                var def = ItemDb.Get(itemId);
                Inventory.Add(itemId, count);
                Sfx.Hit(0.3f);
                Toast.Show("获得 " + (def != null ? def.name : "物品") + (count > 1 ? " ×" + count : ""), 1.4f);
                Destroy(gameObject);
            }
        }
    }
}
