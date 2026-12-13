using UnityEngine;

namespace Zaomeng.Systems.Flight
{
    /// <summary>
    /// 九重天峡谷上升气流组件（UpdraftVolume）：
    /// - 玩家驾筋斗云穿过圆柱气流区时，平滑托升高度并回复云力，支持主脑拖入悬崖断崖打造「借风飞跃九重」爽感；
    /// - 程序化柔边螺旋上升云丝（Zaomeng/SoftSmokeParticle），留出 customUpdraftVfxPrefab 插槽供主脑替换正式体积气流特效。
    /// </summary>
    public sealed class UpdraftVolume : MonoBehaviour
    {
        [Header("气流参数")]
        public float radius = 3.2f;
        public float height = 18f;
        public float upwardLiftSpeed = 14.5f;
        public float cloudPowerRegenPerSec = 28f;

        [Header("可选替换正式气流特效 Prefab（留空自动生成柔边上升云丝）")]
        public GameObject customUpdraftVfxPrefab;

        GameObject vfxRoot;
        static Texture2D softSilkTex;

        void Start()
        {
            BuildVisual();
        }

        void Update()
        {
            var cloud = CloudSomersaultController.Instance;
            if (cloud == null || !cloud.IsFlying) return;

            Vector3 rel = cloud.transform.position - transform.position;
            if (rel.y < -1.0f || rel.y > height + 1.5f) return;

            float horizSqr = rel.x * rel.x + rel.z * rel.z;
            if (horizSqr <= radius * radius)
            {
                cloud.ApplyUpdraft(upwardLiftSpeed, cloudPowerRegenPerSec * Time.deltaTime);
            }
        }

        void BuildVisual()
        {
            if (customUpdraftVfxPrefab != null)
            {
                vfxRoot = Instantiate(customUpdraftVfxPrefab, transform);
                return;
            }

            EnsureSilkTexture();
            vfxRoot = new GameObject("Updraft_SoftSilkVFX");
            vfxRoot.transform.SetParent(transform, false);

            var ps = vfxRoot.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 9.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.86f, 0.94f, 0.92f, 0.30f),
                new Color(0.56f, 0.80f, 0.78f, 0.20f));
            main.maxParticles = 64;

            var emit = ps.emission;
            emit.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.75f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.92f, 0.96f, 0.94f), 0f), new GradientColorKey(new Color(0.54f, 0.80f, 0.78f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.32f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var pr = vfxRoot.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = softSilkTex };
            Vfx.ApplyColor(mat, Color.white);
            pr.sharedMaterial = mat;
        }

        static void EnsureSilkTexture()
        {
            if (softSilkTex != null) return;
            const int sz = 64;
            softSilkTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                // 垂直细长云丝形状
                float r = Mathf.Sqrt(u * u * 2.6f + v * v * 0.65f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.0f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
            softSilkTex.SetPixels(px);
            softSilkTex.Apply(false, true);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.48f, 0.84f, 0.80f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, radius);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * height, radius);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * height);
        }
    }
}
