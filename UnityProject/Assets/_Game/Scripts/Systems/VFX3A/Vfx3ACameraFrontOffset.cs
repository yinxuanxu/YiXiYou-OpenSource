using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    public sealed class Vfx3ACameraFrontOffset : MonoBehaviour
    {
        public float forwardOffset = 0.45f;
        Camera cachedCam;

        void LateUpdate()
        {
            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedCam == null || transform.parent == null) return;
            Vector3 toCam = (cachedCam.transform.position - transform.parent.position).normalized;
            transform.position = transform.parent.position + toCam * forwardOffset;
            transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
        }
    }
}
