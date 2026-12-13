using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3ASafeCircleAnim : MonoBehaviour
    {
        public float duration = 9.5f;
        public Material scorchMat;
        public Material[] flameMats;
        public Material[] smokeMats;
        public ParticleSystem emberPs;
        public Light hearthLight;
        public readonly System.Collections.Generic.List<Material> extraMats = new System.Collections.Generic.List<Material>();

        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            float drawT = Mathf.Clamp01(elapsed / 0.45f);
            float fadeIn = Mathf.Clamp01(elapsed / 0.42f);
            float fadeOut = Mathf.Clamp01((duration - elapsed) / 0.95f);
            float env = fadeIn * fadeOut;

            if (scorchMat != null)
            {
                scorchMat.SetFloat("_Reveal", drawT);
                scorchMat.SetFloat("_Fade", fadeOut);
            }

            if (flameMats != null)
            {
                for (int i = 0; i < flameMats.Length; i++)
                    if (flameMats[i] != null) flameMats[i].SetFloat("_Fade", env);
            }

            if (smokeMats != null)
            {
                for (int i = 0; i < smokeMats.Length; i++)
                    if (smokeMats[i] != null) smokeMats[i].SetFloat("_Fade", env * 0.95f);
            }

            if (emberPs != null)
            {
                var em = emberPs.emission;
                em.rateOverTime = 42f * env;
            }

            if (hearthLight != null)
            {
                float flicker = 0.78f + 0.42f * Mathf.PerlinNoise(Time.time * 6.4f, 1.7f);
                hearthLight.intensity = 3.2f * env * flicker;
            }
        }

        void OnDestroy()
        {
            if (scorchMat != null) Destroy(scorchMat);
            if (flameMats != null)
                for (int i = 0; i < flameMats.Length; i++)
                    if (flameMats[i] != null) Destroy(flameMats[i]);
            if (smokeMats != null)
                for (int i = 0; i < smokeMats.Length; i++)
                    if (smokeMats[i] != null) Destroy(smokeMats[i]);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Destroy(extraMats[i]);
        }
    }
}
