using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3AUmbrellaSpinAnim : MonoBehaviour
    {
        public Transform umbrellaTf;
        float elapsed;

        void Update()
        {
            elapsed += Time.deltaTime;
            if (umbrellaTf == null) return;
            float openEase = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / 0.35f), 3f);
            umbrellaTf.localScale = Vector3.one * Mathf.Lerp(0.15f, 1.08f, openEase);
            umbrellaTf.localRotation = Quaternion.Euler(8f, elapsed * 42f, -6f);
        }
    }
}
