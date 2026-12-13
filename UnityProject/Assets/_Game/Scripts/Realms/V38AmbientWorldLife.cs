using System;
using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V38 Ultra-Lightweight Runtime Ambient World Life Driver:
    /// - Smooth organic flicker on hero braziers/lanterns/magma bounce lights
    /// - Graceful high-altitude circling & wing-glide motion on distant soaring mountain cranes
    /// Zero GC allocations per frame.
    /// </summary>
    public sealed class V38AmbientWorldLife : MonoBehaviour
    {
        [Serializable]
        public struct FlickerLightEntry
        {
            public Light target;
            public float baseIntensity;
            public float amplitude;
            public float speed;
            public float phase;
        }

        [Serializable]
        public struct SoaringCraneEntry
        {
            public Transform crane;
            public Vector3 orbitCenter;
            public float orbitRadius;
            public float angularSpeed;
            public float verticalBob;
            public float phase;
        }

        public FlickerLightEntry[] flickerLights = Array.Empty<FlickerLightEntry>();
        public SoaringCraneEntry[] soaringCranes = Array.Empty<SoaringCraneEntry>();

        void Update()
        {
            float t = Time.time;

            if (flickerLights != null)
            {
                for (int i = 0; i < flickerLights.Length; i++)
                {
                    var e = flickerLights[i];
                    if (e.target == null || !e.target.enabled) continue;
                    float wave = Mathf.Sin(t * e.speed + e.phase) * 0.55f
                               + Mathf.Sin(t * e.speed * 2.31f + e.phase * 1.7f) * 0.30f
                               + Mathf.Cos(t * e.speed * 4.17f - e.phase * 0.9f) * 0.15f;
                    float todMul = NineHeavenTimeOfDayController.ActivePracticalLightMultiplier;
                    e.target.intensity = Mathf.Max(0.1f, e.baseIntensity * todMul * (1.0f + wave * e.amplitude));
                }
            }

            if (soaringCranes != null)
            {
                for (int i = 0; i < soaringCranes.Length; i++)
                {
                    var c = soaringCranes[i];
                    if (c.crane == null || !c.crane.gameObject.activeInHierarchy) continue;
                    float ang = t * c.angularSpeed + c.phase;
                    float nx = Mathf.Cos(ang) * c.orbitRadius;
                    float nz = Mathf.Sin(ang) * c.orbitRadius;
                    float ny = Mathf.Sin(t * 0.45f + c.phase * 2.1f) * c.verticalBob;
                    Vector3 pos = c.orbitCenter + new Vector3(nx, ny, nz);
                    Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)).normalized;
                    if (c.angularSpeed < 0f) tangent = -tangent;
                    c.crane.position = pos;
                    if (tangent.sqrMagnitude > 0.001f)
                    {
                        Quaternion look = Quaternion.LookRotation(tangent, Vector3.up);
                        float bank = (c.angularSpeed >= 0f ? 14f : -14f) + Mathf.Sin(t * 0.9f + c.phase) * 4f;
                        c.crane.rotation = look * Quaternion.Euler(0f, 0f, bank) * Quaternion.Euler(-90f, 0f, 0f);
                    }
                }
            }
        }
    }
}
