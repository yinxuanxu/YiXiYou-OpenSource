using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 3A「聚形散气 / 完美闪避」金烟虚影残像生命周期驱动器（单类单文件，0-GC Update）：
    /// 驱动 VFX3A_SpiritAfterimage Shader 的自下而上熔金余烬溶解进度，并在销毁时严格释放运行时克隆网格与材质。
    /// </summary>
    public sealed class Vfx3ASpiritAfterimageAnim : MonoBehaviour
    {
        static readonly int PropDissolve01 = Shader.PropertyToID("_Dissolve01");
        static readonly int PropWindDirWS = Shader.PropertyToID("_WindDirWS");
        static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int PropColor = Shader.PropertyToID("_Color");

        public Material spiritMat;
        public Mesh bakedMesh;
        public float duration = 0.42f;
        public Vector3 driftVelocity = new Vector3(0f, 0.24f, 0f);
        public Vector3 windDirWS = new Vector3(0.88f, 0.48f, 0f);
        public Color fallbackBaseColor = new Color(1f, 0.84f, 0.46f, 0.65f);

        float elapsed;
        bool propsChecked;
        bool hasDissolve;
        bool hasWindDir;
        bool hasBaseColor;
        bool hasColor;

        void EnsurePropsChecked()
        {
            if (propsChecked || spiritMat == null) return;
            propsChecked = true;
            hasDissolve = spiritMat.HasProperty(PropDissolve01);
            hasWindDir = spiritMat.HasProperty(PropWindDirWS);
            hasBaseColor = spiritMat.HasProperty(PropBaseColor);
            hasColor = spiritMat.HasProperty(PropColor);
        }

        public void ApplyWindDirection()
        {
            if (spiritMat == null) return;
            EnsurePropsChecked();
            if (!hasWindDir) return;
            Vector3 d = windDirWS.sqrMagnitude > 1e-4f ? windDirWS.normalized : new Vector3(0.88f, 0.48f, 0f);
            spiritMat.SetVector(PropWindDirWS, new Vector4(d.x, d.y, d.z, 0f));
        }

        void Start()
        {
            ApplyWindDirection();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t01 = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));

            if (spiritMat != null)
            {
                EnsurePropsChecked();
                if (hasDissolve)
                {
                    spiritMat.SetFloat(PropDissolve01, t01 * t01 * (3f - 2f * t01));
                }
                else
                {
                    Color c = fallbackBaseColor;
                    c.a = fallbackBaseColor.a * (1f - t01);
                    if (hasBaseColor) spiritMat.SetColor(PropBaseColor, c);
                    if (hasColor) spiritMat.SetColor(PropColor, c);
                }
            }

            transform.position += driftVelocity * (dt * (0.4f + 0.8f * t01));

            if (elapsed >= duration)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (spiritMat != null) Destroy(spiritMat);
            if (bakedMesh != null) Destroy(bakedMesh);
        }
    }
}
