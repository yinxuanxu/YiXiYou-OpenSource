using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 距离感应点亮组件：用于第八重沿廊由近及远排列的14盏青玉鎏金宫灯，
    /// 以及第五重雪岭避风亭的暖炉。玩家走近时由暗渐亮，营造登天引路的仪式感。
    /// </summary>
    public class ProximityGlow : MonoBehaviour
    {
        public float triggerDistance = 20f;
        public float fullBrightDistance = 9f;
        public float smoothSpeed = 4.5f;
        public Color baseEmission = new Color(1.00f, 0.84f, 0.42f);
        public float minIntensity = 0.25f;
        public float maxIntensity = 2.4f;
        public float maxLightIntensity = 2.2f;

        Transform player;
        Renderer[] renderers;
        Light pointLight;
        MaterialPropertyBlock mpb;
        float currentFactor = 0.2f;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            pointLight = GetComponentInChildren<Light>(true);
            mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (player == null)
            {
                var pGo = GameObject.Find("Player");
                if (pGo != null) player = pGo.transform;
            }

            float targetFactor = 0.35f;
            if (player != null)
            {
                float d = Vector3.Distance(transform.position, player.position);
                targetFactor = Mathf.Clamp01(Mathf.InverseLerp(triggerDistance, fullBrightDistance, d));
            }

            currentFactor = Mathf.MoveTowards(currentFactor, targetFactor, smoothSpeed * Time.deltaTime);
            ApplyGlow(currentFactor);
        }

        public void ApplyGlow(float factor01)
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            if (mpb == null) mpb = new MaterialPropertyBlock();

            float emitMul = Mathf.Lerp(minIntensity, maxIntensity, factor01);
            Color emit = baseEmission * emitMul;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", emit);
                r.SetPropertyBlock(mpb);
            }

            if (pointLight != null)
            {
                pointLight.intensity = Mathf.Lerp(0.2f, maxLightIntensity, factor01);
                pointLight.enabled = factor01 > 0.02f;
            }
        }
    }
}
