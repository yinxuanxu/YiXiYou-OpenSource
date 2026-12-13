using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4DustPuffMotion : MonoBehaviour
    {
        public Vector3 velocity;
        public Material mat;
        public Color startColor;
        public float startScale = 0.6f;
        public float lifetime = 0.8f;
        float age;

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age >= lifetime)
            {
                if (mat != null) Destroy(mat);
                Destroy(gameObject);
                return;
            }
            float k = age / lifetime;
            velocity *= Mathf.Clamp01(1f - dt * 3.2f);
            velocity.y += 0.65f * dt;
            transform.position += velocity * dt;
            transform.localScale = Vector3.one * (startScale * Mathf.Lerp(0.75f, 2.35f, k));
            var cam = Camera.main;
            if (cam != null) transform.forward = cam.transform.forward;
            if (mat != null && mat.HasProperty("_Color"))
            {
                Color c = startColor;
                c.a *= (1f - k) * (1f - k);
                mat.SetColor("_Color", c);
            }
        }
    }
}
