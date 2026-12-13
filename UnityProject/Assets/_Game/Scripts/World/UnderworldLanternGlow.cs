using UnityEngine;

namespace Zaomeng
{
    public sealed class UnderworldLanternGlow : MonoBehaviour
    {
        static readonly int GlassPower = Shader.PropertyToID("_GlassPower");

        [SerializeField] Light source;
        [SerializeField] MeshRenderer glass;
        [SerializeField] int materialSlot;

        MaterialPropertyBlock properties;
        float previousIntensity = -1f;

        public void Bind(Light lamp, MeshRenderer renderer, int slot)
        {
            source = lamp;
            glass = renderer;
            materialSlot = slot;
        }

        void OnEnable()
        {
            previousIntensity = -1f;
            Sync();
        }

        void LateUpdate() => Sync();

        void Sync()
        {
            if (!source || !glass || Mathf.Approximately(source.intensity, previousIntensity)) return;

            previousIntensity = source.intensity;
            float power = Mathf.InverseLerp(.92f, 3.08f, source.intensity);
            properties ??= new MaterialPropertyBlock();
            glass.GetPropertyBlock(properties, materialSlot);
            properties.SetFloat(GlassPower, .22f + 1.65f * power);
            glass.SetPropertyBlock(properties, materialSlot);
        }
    }
}
