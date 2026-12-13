using UnityEngine;

namespace Zaomeng.Systems.Flight
{
    /// <summary>
    /// 可选上升气流体积（挂在 Trigger Collider 上，筋斗云穿过时提供升力并快速回复云力）。
    /// </summary>
    public sealed class CloudUpdraftVolume : MonoBehaviour
    {
        public float updraftSpeed = 12f;
        public float cloudPowerRegenPerSec = 42f;

        void OnTriggerStay(Collider other)
        {
            if (other == null) return;
            var flight = other.GetComponentInParent<CloudSomersaultController>();
            if (flight != null && flight.IsFlying)
            {
                flight.ApplyUpdraft(updraftSpeed, cloudPowerRegenPerSec * Time.deltaTime);
            }
        }
    }
}
