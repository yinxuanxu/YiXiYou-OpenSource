using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3ABillboardY : MonoBehaviour
    {
        Camera cachedCam;

        void LateUpdate()
        {
            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedCam == null) return;
            Vector3 toCam = cachedCam.transform.position - transform.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }
    }
}
