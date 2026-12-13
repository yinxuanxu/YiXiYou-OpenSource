using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AParryAnim : MonoBehaviour
    {
        static readonly int IdOpacity = Shader.PropertyToID("_Opacity");
        static readonly int IdExpand01 = Shader.PropertyToID("_Expand01");
        static readonly int IdFade = Shader.PropertyToID("_Fade");

        public Transform domeTf;
        public Material domeMat;
        public Transform domeFrontTf;
        public Material domeFrontMat;
        public float startDomeScale = 0.35f;
        public float domeDuration = 0.36f;
        public Transform[] dustTransforms;
        public Material[] dustMats;
        public Light flashLight;
        public readonly System.Collections.Generic.List<Material> extraMats = new System.Collections.Generic.List<Material>();
        public float maxDomeScale = 3.4f;
        public float maxRingScale = 2.6f;
        public float dustLocalY = 0.02f;
        public float totalDuration = 1.25f;

        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / totalDuration);

            if (domeTf != null && domeMat != null)
            {
                float dt = Mathf.Clamp01(elapsed / Mathf.Max(0.12f, domeDuration));
                float ease = 1f - Mathf.Pow(1f - dt, 3f);
                Vector3 sc = Vector3.one * Mathf.Lerp(startDomeScale, maxDomeScale, ease);
                domeTf.localScale = sc;
                if (domeMat.HasProperty(IdExpand01))
                {
                    domeMat.SetFloat(IdExpand01, Mathf.Lerp(0.12f, 1.0f, dt));
                    domeMat.SetFloat(IdOpacity, 0.96f);
                }
                else
                {
                    domeMat.SetFloat(IdOpacity, (1f - dt) * (1f - dt));
                }
                if (domeFrontTf != null && domeFrontMat != null)
                {
                    domeFrontTf.localScale = sc * 1.015f;
                    domeFrontMat.SetFloat(IdExpand01, Mathf.Lerp(0.12f, 1.0f, dt));
                    domeFrontMat.SetFloat(IdOpacity, 0.96f);
                }
            }

            if (dustTransforms != null)
            {
                int n = dustTransforms.Length;
                for (int i = 0; i < n; i++)
                {
                    if (dustTransforms[i] == null) continue;
                    float ang = (Mathf.PI * 2f * i) / n;
                    float ease = 1f - Mathf.Pow(1f - t, 2.2f);
                    float dist = Mathf.Lerp(0.35f, maxRingScale * 0.85f, ease);
                    dustTransforms[i].localPosition = new Vector3(Mathf.Cos(ang) * dist, dustLocalY, Mathf.Sin(ang) * dist);
                    float sz = Mathf.Lerp(0.55f, 1.55f, ease);
                    dustTransforms[i].localScale = new Vector3(sz, sz * 0.65f, sz);
                    if (dustMats != null && i < dustMats.Length && dustMats[i] != null)
                        dustMats[i].SetFloat(IdFade, Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI));
                }
            }

            if (flashLight != null)
                flashLight.intensity = Mathf.Lerp(4.2f, 0f, Mathf.Clamp01(elapsed / 0.24f));

            if (elapsed >= totalDuration)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (domeMat != null) Destroy(domeMat);
            if (domeFrontMat != null) Destroy(domeFrontMat);
            if (dustMats != null)
                for (int i = 0; i < dustMats.Length; i++)
                    if (dustMats[i] != null) Destroy(dustMats[i]);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Destroy(extraMats[i]);
        }
    }
}
