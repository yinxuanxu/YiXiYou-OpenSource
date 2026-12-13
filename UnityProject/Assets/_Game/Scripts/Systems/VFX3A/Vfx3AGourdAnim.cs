using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AGourdAnim : MonoBehaviour
    {
        public Transform followTarget;
        public Transform gourdTf;
        public Transform stopperTf;
        public Material gourdMat;
        public Material[] incenseMats;
        public Light spiritLight;
        public readonly System.Collections.Generic.List<Material> extraMats = new System.Collections.Generic.List<Material>();

        const float TotalDuration = 3.2f;
        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            float fadeIn = Mathf.Clamp01(elapsed / 0.32f);
            float fadeOut = Mathf.Clamp01((TotalDuration - elapsed) / 0.65f);
            float env = fadeIn * fadeOut;

            if (followTarget != null)
            {
                Vector3 desired = followTarget.position + followTarget.right * 0.68f - followTarget.forward * 0.08f
                    + Vector3.up * (1.56f + Mathf.Sin(elapsed * 2.8f) * 0.05f);
                transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }

            if (gourdTf != null)
                gourdTf.Rotate(0f, 22f * Time.deltaTime, 0f, Space.World);
            if (stopperTf != null)
                stopperTf.localPosition = new Vector3(0f, 0.78f + Mathf.Sin(elapsed * 4.2f) * 0.04f, 0f);
            if (gourdMat != null)
                gourdMat.SetFloat("_Fade", env);

            if (incenseMats != null)
            {
                for (int i = 0; i < incenseMats.Length; i++)
                    if (incenseMats[i] != null) incenseMats[i].SetFloat("_Fade", env);
            }

            if (spiritLight != null)
                spiritLight.intensity = 1.15f * env;

            if (elapsed >= TotalDuration)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (gourdMat != null) Destroy(gourdMat);
            if (incenseMats != null)
                for (int i = 0; i < incenseMats.Length; i++)
                    if (incenseMats[i] != null) Destroy(incenseMats[i]);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Destroy(extraMats[i]);
        }
    }
}
