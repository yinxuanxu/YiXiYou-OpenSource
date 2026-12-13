using UnityEngine;

namespace Zaomeng.Systems
{
    public sealed class NineHeavenV4LightningBoltFader : MonoBehaviour
    {
        public LineRenderer[] lines;
        public float[] baseWidths;
        public bool[] isGroundCrawler;
        public float duration = 0.44f;
        float age;

        public void Evaluate(float t)
        {
            if (lines == null) return;
            float u = Mathf.Clamp01(t / Mathf.Max(0.08f, duration));
            float pulse1 = Mathf.Exp(-Mathf.Pow((u - 0.08f) / 0.13f, 2f));
            float pulse2 = 0.85f * Mathf.Exp(-Mathf.Pow((u - 0.42f) / 0.11f, 2f));
            float pulse3 = 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.72f) / 0.14f, 2f));
            float skyEnv = Mathf.Clamp01(pulse1 + pulse2 * 0.92f) * (1f - Mathf.SmoothStep(0.62f, 0.82f, u));
            float groundEnv = Mathf.Clamp01(pulse1 * 0.90f + pulse2 + pulse3) * (1f - Mathf.SmoothStep(0.84f, 1.0f, u));

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null) continue;
                bool isGnd = isGroundCrawler != null && i < isGroundCrawler.Length && isGroundCrawler[i];
                float env = isGnd ? groundEnv : skyEnv;
                float flicker = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(t * 95f + i * 2.17f));
                float baseW = (baseWidths != null && i < baseWidths.Length) ? baseWidths[i] : 1f;
                float wMul = Mathf.Clamp01(env * flicker) * baseW;
                lines[i].enabled = wMul > 0.10f;
                lines[i].widthMultiplier = wMul;
            }
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            age += Time.deltaTime;
            Evaluate(age);
        }
    }
}
