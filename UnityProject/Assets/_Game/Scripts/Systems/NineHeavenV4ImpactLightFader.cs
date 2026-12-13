using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>冲击点光源：极快拉起 + 指数衰减 + 可选业火/天雷实时跳动闪烁。</summary>
    public sealed class NineHeavenV4ImpactLightFader : MonoBehaviour
    {
        public float peak = 6f;
        public float duration = 0.45f;
        public float flickerAmp = 0f;
        float age;
        Light lt;

        void Awake() { lt = GetComponent<Light>(); }

        public void Evaluate(float t)
        {
            if (lt == null) lt = GetComponent<Light>();
            if (lt == null) return;
            float k = t < 0.03f ? t / 0.03f : Mathf.Exp(-(t - 0.03f) / Mathf.Max(0.05f, duration * 0.35f));
            float flk = flickerAmp > 0.001f ? (1f + flickerAmp * (Mathf.Sin(t * 29f) * 0.6f + Mathf.Cos(t * 47f) * 0.4f)) : 1f;
            lt.intensity = peak * Mathf.Clamp01(k) * flk;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            age += Time.deltaTime;
            Evaluate(age);
            if (age > duration * 2.5f && lt != null) lt.enabled = false;
        }
    }
}
