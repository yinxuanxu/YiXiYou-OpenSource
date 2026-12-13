using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V40 Destructible Arena Prop (Stone Braziers, Boundary Lanterns & Cracked Verdict Tablets)
    /// placed around the Act 1 Ghost Gate Boss Terrace.
    /// When Cui Jue's heavy slams, leap verdicts, or phase shockwaves strike nearby, props shatter
    /// into tumbling stone/bronze chunks + ash-spark bursts like Black Myth: Wukong!
    /// </summary>
    public sealed class UnderworldBossDestructibleProp : MonoBehaviour
    {
        static readonly List<UnderworldBossDestructibleProp> ActiveProps = new List<UnderworldBossDestructibleProp>();

        public float shatterRadiusPad = 1.15f;
        public int debrisCount = 9;
        public Color debrisTint = new Color(0.24f, 0.25f, 0.27f, 1f);
        public Color sparkTint = new Color(0.32f, 0.92f, 0.88f, 1f);

        bool shattered;

        void OnEnable()
        {
            if (!ActiveProps.Contains(this)) ActiveProps.Add(this);
        }

        void OnDisable()
        {
            ActiveProps.Remove(this);
        }

        public static int TryShatterInRadius(Vector3 impactWorld, float radius, float impulse = 7.5f)
        {
            int broken = 0;
            for (int i = ActiveProps.Count - 1; i >= 0; i--)
            {
                var prop = ActiveProps[i];
                if (prop == null || prop.shattered) continue;
                Vector3 d = prop.transform.position - impactWorld;
                d.y *= 0.35f;
                float r = radius + prop.shatterRadiusPad;
                if (d.sqrMagnitude <= r * r)
                {
                    prop.Shatter(impactWorld, impulse);
                    broken++;
                }
            }
            return broken;
        }

        public void Shatter(Vector3 epicentre, float impulse)
        {
            if (shattered) return;
            shattered = true;

            Vector3 origin = transform.position + Vector3.up * 0.65f;
            Vector3 away = (origin - epicentre);
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away.Normalize();

            // Grab existing material for authentic matching stone/bronze fragments
            var firstRenderer = GetComponentInChildren<Renderer>();
            Material shardMat = firstRenderer != null ? firstRenderer.sharedMaterial : null;

            // Hide intact renderers & disable colliders while keeping subtle broken rubble base if named "Base"
            foreach (var col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;
            foreach (var lt in GetComponentsInChildren<Light>(true))
                lt.enabled = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.Contains("RubbleBase"))
                    r.enabled = false;
            }

            // Spawn physical tumbling stone debris chunks
            int count = Mathf.Clamp(debrisCount, 5, 14);
            for (int i = 0; i < count; i++)
            {
                var chunk = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere);
                chunk.name = "UW_ShatteredChunk_" + i;
                chunk.transform.position = origin + new Vector3(
                    Random.Range(-0.42f, 0.42f),
                    Random.Range(-0.22f, 0.55f),
                    Random.Range(-0.42f, 0.42f));
                chunk.transform.rotation = Random.rotation;
                chunk.transform.localScale = new Vector3(
                    Random.Range(0.14f, 0.34f),
                    Random.Range(0.10f, 0.26f),
                    Random.Range(0.14f, 0.32f));

                var mr = chunk.GetComponent<MeshRenderer>();
                if (shardMat != null) mr.sharedMaterial = shardMat;

                var rb = chunk.AddComponent<Rigidbody>();
                rb.mass = Random.Range(1.2f, 3.0f);
                rb.drag = 0.45f;
                rb.angularDrag = 0.6f;
                Vector3 dir = (away + new Vector3(Random.Range(-0.65f, 0.65f), Random.Range(0.45f, 1.05f), Random.Range(-0.65f, 0.65f))).normalized;
                rb.AddForce(dir * Random.Range(impulse * 0.7f, impulse * 1.35f), ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.Impulse);

                Destroy(chunk, Random.Range(7.5f, 11.5f));
            }

            Vfx3AEffectsRuntime.SpawnStaffImpact3A(origin, Vector3.up, 1);
            Vfx.HitSpark(origin, sparkTint, 16, 4.5f);
            Sfx.HeavyHit();
        }
    }
}
