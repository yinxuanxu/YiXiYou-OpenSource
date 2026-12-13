using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4GroundDecalFader : MonoBehaviour
    {
        public Material mat;
        public float baseAlpha = 0.94f;
        public float baseEmber = 1.0f;
        public float fadeIn = 0.10f;
        public float hold = 0.90f;
        public float fadeOut = 0.80f;
        float age;

        public void Evaluate(float t)
        {
            if (mat == null) return;
            float a = t < fadeIn
                ? Mathf.Clamp01(t / Mathf.Max(0.01f, fadeIn))
                : (t < fadeIn + hold ? 1f : 1f - Mathf.Clamp01((t - fadeIn - hold) / Mathf.Max(0.05f, fadeOut)));
            float emb = a * Mathf.Clamp01(1f - Mathf.Max(0f, t - fadeIn) / Mathf.Max(0.15f, hold + fadeOut * 0.75f));
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", baseAlpha * a);
            if (mat.HasProperty("_EmberStrength")) mat.SetFloat("_EmberStrength", baseEmber * (0.25f + 0.75f * emb));
            gameObject.SetActive(a > 0.01f);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            age += Time.deltaTime;
            Evaluate(age);
        }
    }
}
