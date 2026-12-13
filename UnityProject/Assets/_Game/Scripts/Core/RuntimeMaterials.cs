using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng
{
    /// <summary>
    /// 原生 URP 14 零粉红运行时材质与 Shader 缓存中心：
    /// - 100% 采用 Universal Render Pipeline/Lit、Unlit、Particles/Unlit 与 _BaseColor/_BaseMap/_EmissionColor 属性；
    /// - 内置 Shader 缓存字典，彻底杜绝每帧或批量生成时的 Shader.Find GC 开销与 Built-in Standard 遗留。
    /// </summary>
    public static class RuntimeMaterials
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly Dictionary<string, Shader> shaderCache = new Dictionary<string, Shader>();

        static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int PropSurface = Shader.PropertyToID("_Surface");
        static readonly int PropBlend = Shader.PropertyToID("_Blend");
        static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");
        static readonly int PropZWrite = Shader.PropertyToID("_ZWrite");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            cache.Clear();
            shaderCache.Clear();
        }

        public static Shader FindCachedShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return null;
            if (shaderCache.TryGetValue(shaderName, out Shader cached) && cached != null)
                return cached;
            Shader found = Shader.Find(shaderName);
            if (found != null) shaderCache[shaderName] = found;
            return found;
        }

        public static Shader UrpLitShader
        {
            get
            {
                return FindCachedShader("Universal Render Pipeline/Lit")
                    ?? FindCachedShader("Universal Render Pipeline/Simple Lit")
                    ?? FindCachedShader("Universal Render Pipeline/Unlit");
            }
        }

        public static Shader UrpUnlitShader
        {
            get
            {
                return FindCachedShader("Universal Render Pipeline/Unlit")
                    ?? FindCachedShader("Universal Render Pipeline/Particles/Unlit")
                    ?? FindCachedShader("Sprites/Default");
            }
        }

        public static Shader UrpParticlesUnlitShader
        {
            get
            {
                return FindCachedShader("Universal Render Pipeline/Particles/Unlit")
                    ?? FindCachedShader("Universal Render Pipeline/Unlit")
                    ?? FindCachedShader("Sprites/Default");
            }
        }

        public static Shader PreferredSmokeParticleShader
        {
            get
            {
                return FindCachedShader("Zaomeng/SoftSmokeParticle")
                    ?? UrpParticlesUnlitShader;
            }
        }

        public static Shader PreferredAdditiveParticleShader
        {
            get
            {
                return FindCachedShader("Zaomeng/SoftAdditiveParticle")
                    ?? UrpParticlesUnlitShader;
            }
        }

        public static void ApplyUrpColorAndSurface(Material m, Color color, float smoothness, float metallic, Texture mainTex = null)
        {
            if (m == null) return;
            if (m.HasProperty(PropBaseColor)) m.SetColor(PropBaseColor, color);
            else m.color = color;
            if (mainTex != null)
            {
                if (m.HasProperty(PropBaseMap)) m.SetTexture(PropBaseMap, mainTex);
                else m.mainTexture = mainTex;
            }
            if (m.HasProperty(PropSmoothness)) m.SetFloat(PropSmoothness, Mathf.Clamp01(smoothness));
            if (m.HasProperty(PropMetallic)) m.SetFloat(PropMetallic, Mathf.Clamp01(metallic));
        }

        public static Material Create(Color color, float smoothness = 0.15f, float metallic = 0f)
        {
            string key = "UL_" + ColorUtility.ToHtmlStringRGBA(color) + "_" + smoothness.ToString("F2") + "_" + metallic.ToString("F2");
            if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Material m = new Material(UrpLitShader);
            ApplyUrpColorAndSurface(m, color, smoothness, metallic);
            cache[key] = m;
            return m;
        }

        public static Material CreateEmissive(Color color, Color emission, float smoothness = 0.38f, float metallic = 0f)
        {
            string key = "UE_" + ColorUtility.ToHtmlStringRGBA(color) + "_" + ColorUtility.ToHtmlStringRGBA(emission);
            if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Material m = new Material(UrpLitShader);
            ApplyUrpColorAndSurface(m, color, smoothness, metallic);
            m.EnableKeyword("_EMISSION");
            m.SetColor(PropEmissionColor, emission);
            cache[key] = m;
            return m;
        }

        public static Material CreateInstanceLit(Color color, float smoothness = 0.2f, float metallic = 0f, Color? emission = null)
        {
            Material m = new Material(UrpLitShader);
            ApplyUrpColorAndSurface(m, color, smoothness, metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(PropEmissionColor, emission.Value);
            }
            return m;
        }

        public static Material CreateTransparent(Color color)
        {
            Material m = new Material(UrpLitShader);
            m.name = "RuntimeTransparentURP";
            ConfigureUrpTransparent(m, additive: false);
            ApplyUrpColorAndSurface(m, color, 0.25f, 0f);
            return m;
        }

        public static Material CreateUrpParticleMaterial(Color color, bool additive, Texture tex = null)
        {
            Shader sh = additive ? PreferredAdditiveParticleShader : PreferredSmokeParticleShader;
            Material m = new Material(sh);
            if (m.HasProperty(PropSurface))
                ConfigureUrpTransparent(m, additive);
            ApplyUrpColorAndSurface(m, color, 0f, 0f, tex);
            return m;
        }

        public static void ConfigureUrpTransparent(Material m, bool additive)
        {
            if (m == null) return;
            if (m.HasProperty(PropSurface)) m.SetFloat(PropSurface, 1f);
            if (m.HasProperty(PropBlend)) m.SetFloat(PropBlend, additive ? 2f : 0f);
            if (m.HasProperty(PropSrcBlend)) m.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (m.HasProperty(PropDstBlend)) m.SetFloat(PropDstBlend, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty(PropZWrite)) m.SetFloat(PropZWrite, 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
        }
    }
}
