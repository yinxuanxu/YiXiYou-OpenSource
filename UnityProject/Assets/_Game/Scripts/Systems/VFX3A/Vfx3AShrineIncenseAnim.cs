using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AShrineIncenseAnim : MonoBehaviour
    {
        public Material[] smokeMats;
        public Light warmLight;
        public float peakLightIntensity = 3.2f;
        public float lifeDuration = 4.5f;
        public readonly System.Collections.Generic.List<Material> extraMats = new System.Collections.Generic.List<Material>();
        float elapsed;

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float fadeIn = Mathf.Clamp01(elapsed / 0.55f);
            float fadeOut = Mathf.Clamp01((lifeDuration - elapsed) / 1.25f);
            float a = fadeIn * fadeOut;

            if (smokeMats != null)
            {
                for (int i = 0; i < smokeMats.Length; i++)
                    if (smokeMats[i] != null) smokeMats[i].SetFloat("_Fade", a);
            }
            if (warmLight != null)
                warmLight.intensity = peakLightIntensity * a * (0.90f + 0.10f * Mathf.Sin(elapsed * 9.5f));

            if (elapsed >= lifeDuration)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (smokeMats != null)
                for (int i = 0; i < smokeMats.Length; i++)
                    if (smokeMats[i] != null) Destroy(smokeMats[i]);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Destroy(extraMats[i]);
        }
    }
}
