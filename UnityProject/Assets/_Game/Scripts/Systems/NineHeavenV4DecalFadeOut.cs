using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4DecalFadeOut : MonoBehaviour
    {
        public Material mat;
        public float duration = 4.2f;
        float age;
        Color startCol;
        float startAlpha = 1f;
        float startEmber = 0.65f;

        void Start()
        {
            if (mat == null) return;
            if (mat.HasProperty("_Alpha")) startAlpha = mat.GetFloat("_Alpha");
            if (mat.HasProperty("_EmberStrength")) startEmber = mat.GetFloat("_EmberStrength");
            startCol = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= duration)
            {
                if (mat != null) Destroy(mat);
                Destroy(gameObject);
                return;
            }
            if (mat == null) return;
            if (mat.HasProperty("_EmberStrength"))
            {
                float cool = 1f - Mathf.Clamp01(age / (duration * 0.42f));
                mat.SetFloat("_EmberStrength", startEmber * cool * cool);
            }
            if (age > duration * 0.45f)
            {
                float k = 1f - Mathf.Clamp01((age - duration * 0.45f) / (duration * 0.55f));
                if (mat.HasProperty("_Alpha"))
                    mat.SetFloat("_Alpha", startAlpha * k);
                else if (mat.HasProperty("_Color"))
                {
                    Color c = startCol; c.a *= k;
                    mat.SetColor("_Color", c);
                }
            }
        }
    }
}
