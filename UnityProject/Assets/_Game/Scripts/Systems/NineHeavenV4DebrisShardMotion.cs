using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4DebrisShardMotion : MonoBehaviour
    {
        public Vector3 velocity;
        public Vector3 angVel;
        public float floorY;
        public float lifetime = 1.2f;
        float age;
        Vector3 initScale;

        void Start() { initScale = transform.localScale; }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age >= lifetime) { Destroy(gameObject); return; }

            velocity.y -= 19.5f * dt;
            Vector3 p = transform.position + velocity * dt;
            if (p.y < floorY)
            {
                p.y = floorY;
                velocity.y = -velocity.y * 0.34f;
                velocity.x *= 0.65f;
                velocity.z *= 0.65f;
                angVel *= 0.6f;
            }
            transform.position = p;
            transform.Rotate(angVel * dt, Space.Self);
            if (age > lifetime * 0.65f)
            {
                float k = 1f - Mathf.Clamp01((age - lifetime * 0.65f) / (lifetime * 0.35f));
                transform.localScale = initScale * k;
            }
        }
    }
}
