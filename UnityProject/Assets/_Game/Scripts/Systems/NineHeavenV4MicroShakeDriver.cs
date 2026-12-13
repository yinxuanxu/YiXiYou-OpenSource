using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4MicroShakeDriver : MonoBehaviour
    {
        float trauma;
        Vector3 lastOffset;

        public void AddTrauma(float t) { trauma = Mathf.Clamp01(trauma + t); }

        void LateUpdate()
        {
            if (lastOffset.sqrMagnitude > 1e-8f)
            {
                transform.localPosition -= lastOffset;
                lastOffset = Vector3.zero;
            }
            if (trauma <= 0.001f) return;
            trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 2.4f);
            float amp = trauma * trauma * 0.24f;
            float t = Time.unscaledTime * 42f;
            lastOffset = new Vector3(
                (Mathf.PerlinNoise(t, 1.1f) - 0.5f) * 2f * amp,
                (Mathf.PerlinNoise(2.3f, t) - 0.5f) * 2f * amp,
                0f);
            transform.localPosition += lastOffset;
        }
    }
}
