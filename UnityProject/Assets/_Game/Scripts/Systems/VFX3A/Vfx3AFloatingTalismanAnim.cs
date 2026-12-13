using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AFloatingTalismanAnim : MonoBehaviour
    {
        public Transform followTarget;
        public Transform modelTf;
        public Light glowLight;
        public float peakLightIntensity = 3.6f;
        public float lifeDuration = 2.8f;
        public bool ringShakeMode;
        public Vector3 shoulderOffset = new Vector3(0.68f, 1.72f, 0.42f);
        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            float fadeIn = Mathf.Clamp01(elapsed / 0.22f);
            float fadeOut = Mathf.Clamp01((lifeDuration - elapsed) / 0.55f);
            float a = fadeIn * fadeOut;

            if (followTarget != null)
            {
                Vector3 targetPos = followTarget.position + followTarget.right * shoulderOffset.x
                                  + Vector3.up * (shoulderOffset.y + Mathf.Sin(elapsed * 5.2f) * 0.06f)
                                  + followTarget.forward * shoulderOffset.z;
                transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            if (modelTf != null)
            {
                if (ringShakeMode)
                {
                    float sway = Mathf.Sin(elapsed * 26f) * 28f * Mathf.Exp(-elapsed * 1.15f);
                    modelTf.localRotation = Quaternion.Euler(sway, elapsed * 140f, sway * 0.6f);
                }
                else
                {
                    modelTf.localRotation = Quaternion.Euler(0f, elapsed * 65f, 0f);
                }
                modelTf.localScale = Vector3.one * (0.72f * Mathf.Lerp(0.15f, 1f, fadeIn) * Mathf.Lerp(0.25f, 1f, fadeOut));
            }
            if (glowLight != null)
                glowLight.intensity = peakLightIntensity * a * (0.85f + 0.15f * Mathf.Sin(elapsed * 22f));

            if (elapsed >= lifeDuration)
                Destroy(gameObject);
        }
    }
}
