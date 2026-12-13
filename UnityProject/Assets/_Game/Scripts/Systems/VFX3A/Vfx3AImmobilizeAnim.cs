using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AImmobilizeAnim : MonoBehaviour
    {
        public Transform sealTf;
        public float baseSealScale = 1.25f;
        public Material sealMat;
        public Transform threadTf;
        public Material threadMat;
        public Transform pulseTf;
        public Material pulseMat;
        public Light armorLight;
        public readonly System.Collections.Generic.List<Material> extraMats = new System.Collections.Generic.List<Material>();

        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            float inT = Mathf.Clamp01(elapsed / 0.22f);

            if (sealMat != null)
                sealMat.SetFloat("_Dissolve", Mathf.Lerp(0.95f, 0.0f, inT));
            if (sealTf != null)
            {
                float snap = Mathf.Lerp(1.28f, 1.0f, 1f - Mathf.Pow(1f - inT, 3f));
                sealTf.localScale = Vector3.one * (baseSealScale * snap);
            }

            if (threadTf != null)
                threadTf.Rotate(0f, 14f * Time.deltaTime, 0f);
            if (threadMat != null)
                threadMat.SetFloat("_Dissolve", Mathf.Lerp(0.95f, 0.12f, inT));

            if (pulseTf != null && pulseMat != null)
            {
                float pt = Mathf.Clamp01(elapsed / 0.30f);
                pulseTf.localScale = Vector3.one * Mathf.Lerp(2.1f, 0.72f, pt);
                pulseMat.SetFloat("_Opacity", (1f - pt) * 0.85f);
            }

            if (armorLight != null)
                armorLight.intensity = (2.1f + 0.45f * Mathf.Sin(elapsed * 6.5f)) * inT;
        }

        void OnDestroy()
        {
            if (sealMat != null) Destroy(sealMat);
            if (threadMat != null) Destroy(threadMat);
            if (pulseMat != null) Destroy(pulseMat);
            for (int i = 0; i < extraMats.Count; i++)
                if (extraMats[i] != null) Destroy(extraMats[i]);
        }
    }
}
