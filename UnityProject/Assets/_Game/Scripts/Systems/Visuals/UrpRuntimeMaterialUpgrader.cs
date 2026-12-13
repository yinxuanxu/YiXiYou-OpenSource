using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Zaomeng.Systems.Visuals
{
    /// <summary>
    /// URP 运行时零损材质兼容升级器（仅修改内存中的材质实例，绝不改写磁盘上的基线角色资产或 .unity 场景）：
    /// - 当项目处于 URP（GraphicsSettings.currentRenderPipeline != null）时，自动将猴哥基线模型、金箍棒、
    ///   旧 Built-in 场景（如 NineHeaven_Travel）以及运行时生成的 Standard / WukongFilmSkin / WukongFilmEye /
    ///   Legacy / Particles 材质无损映射到 URP/Lit 与 URP/Particles/Unlit；
    /// - 使用 FindObjectsOfType&lt;Renderer&gt;(true) 覆盖包括非激活攻击替身骨骼（attackVisual）在内的全部节点，
    ///   确保挥棒连招切轨瞬间也绝不闪粉红。
    /// </summary>
    public sealed class UrpRuntimeMaterialUpgrader : MonoBehaviour
    {
        public static UrpRuntimeMaterialUpgrader Instance { get; private set; }

        readonly Dictionary<Material, Material> upgradedCache = new Dictionary<Material, Material>();
        readonly HashSet<Material> generatedClones = new HashSet<Material>();

        Shader urpLit;
        Shader urpParticlesUnlit;
        float nextSweepAt;
        int lastRendererCount = -1;
        int initialFramesRemaining = 10;
        float postWarmupSweepAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static bool IsUrpActive => GraphicsSettings.currentRenderPipeline != null;

        public static UrpRuntimeMaterialUpgrader EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<UrpRuntimeMaterialUpgrader>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<UrpRuntimeMaterialUpgrader>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            CacheShaders();
            if (IsUrpActive)
            {
                SweepScene(force: true);
                nextSweepAt = Time.unscaledTime + 0.5f;
                postWarmupSweepAt = Time.unscaledTime + 1.5f;
            }
        }

        void Start()
        {
            if (IsUrpActive)
                SweepScene(force: true);
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var mat in generatedClones)
            {
                if (mat != null) Destroy(mat);
            }
            generatedClones.Clear();
            upgradedCache.Clear();
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsUrpActive) return;
            lastRendererCount = -1;
            initialFramesRemaining = 10;
            postWarmupSweepAt = Time.unscaledTime + 1.5f;
            SweepScene(force: true);
        }

        void LateUpdate()
        {
            if (!IsUrpActive) return;
            if (initialFramesRemaining > 0)
            {
                initialFramesRemaining--;
                SweepScene(force: true);
            }
        }

        void Update()
        {
            if (!IsUrpActive) return;
            float now = Time.unscaledTime;
            if (postWarmupSweepAt > 0f && now >= postWarmupSweepAt)
            {
                postWarmupSweepAt = -1f;
                SweepScene(force: true);
                return;
            }
            if (now < nextSweepAt) return;
            nextSweepAt = now + 1.0f;
            SweepScene(force: false);
        }

        void CacheShaders()
        {
            if (urpLit == null)
                urpLit = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpParticlesUnlit == null)
                urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                 ?? Shader.Find("Universal Render Pipeline/Unlit");
        }

        public void SweepScene(bool force = false)
        {
            if (!IsUrpActive) return;
            CacheShaders();
            if (urpLit == null) return;

            var renderers = FindObjectsOfType<Renderer>(true);
            if (!force && renderers.Length == lastRendererCount) return;
            lastRendererCount = renderers.Length;

            for (int i = 0; i < renderers.Length; i++)
            {
                UpgradeRenderer(renderers[i]);
            }
        }

        public static void UpgradeHierarchy(GameObject root)
        {
            if (!IsUrpActive || root == null) return;
            var upgrader = EnsureExists();
            upgrader.CacheShaders();
            if (upgrader.urpLit == null) return;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                upgrader.UpgradeRenderer(renderers[i]);
            }
        }

        void UpgradeRenderer(Renderer r)
        {
            if (r == null) return;
            var shared = r.sharedMaterials;
            if (shared == null || shared.Length == 0) return;

            bool changed = false;
            Material[] next = null;

            for (int i = 0; i < shared.Length; i++)
            {
                Material src = shared[i];
                if (src == null) continue;
                if (generatedClones.Contains(src)) continue;

                Material converted = null;
                if (NeedsUrpUpgrade(src))
                {
                    converted = GetOrCreateUpgraded(src);
                }
                else if (NeedsCharWindStabilize(src))
                {
                    converted = GetOrCreateWindStabilized(src);
                }

                if (converted == null || converted == src) continue;

                if (next == null)
                {
                    next = new Material[shared.Length];
                    for (int k = 0; k < shared.Length; k++) next[k] = shared[k];
                }
                next[i] = converted;
                changed = true;
            }

            if (changed && next != null)
            {
                r.sharedMaterials = next;
            }
        }

        static bool NeedsCharWindStabilize(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            string n = mat.shader.name;
            if (n != "Zaomeng/NineHeaven/CharAAA_URP" && n != "Zaomeng/NineHeaven/CharClothWind_URP")
                return false;
            // 抑制过大的头部/发髻顶点风场位移（防止 NPC 玉冠、发簪与头部轮廓像果冻一样剧烈拉扯变形）
            if (mat.HasProperty("_HairFlutterAmp") && mat.GetFloat("_HairFlutterAmp") > 0.0005f)
                return true;
            if (mat.HasProperty("_ClothWindAmp") && mat.GetFloat("_ClothWindAmp") > 0.010f)
                return true;
            return false;
        }

        Material GetOrCreateWindStabilized(Material src)
        {
            if (upgradedCache.TryGetValue(src, out Material cached) && cached != null)
                return cached;

            var dst = new Material(src);
            dst.name = src.name + "_WindSafe_Runtime";
            if (dst.HasProperty("_HairFlutterAmp"))
                dst.SetFloat("_HairFlutterAmp", 0f);
            if (dst.HasProperty("_ClothWindAmp"))
                dst.SetFloat("_ClothWindAmp", Mathf.Min(dst.GetFloat("_ClothWindAmp"), 0.008f));

            upgradedCache[src] = dst;
            generatedClones.Add(dst);
            return dst;
        }

        static bool NeedsUrpUpgrade(Material mat)
        {
            if (mat == null) return false;
            Shader sh = mat.shader;
            if (sh == null) return true;

            string n = sh.name;
            if (string.IsNullOrEmpty(n)) return true;

            // 已是 URP / 3A 特效 / UI / 天空盒管线着色器，绝不改动
            if (n.IndexOf("Universal Render Pipeline", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (n.IndexOf("URP", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (n.StartsWith("Custom/VFX3A/") || n.StartsWith("Zaomeng/VFX3A/")) return false;
            if (n.StartsWith("Zaomeng/NineHeaven/") || n.StartsWith("Zaomeng/Underworld/")) return false;
            if (n.StartsWith("Sprites/") || n.StartsWith("UI/") || n.StartsWith("Skybox/") || n.StartsWith("TextMeshPro/")) return false;
            if (n.StartsWith("Zaomeng/Soft") || n == "Zaomeng/InkCloudTransition" || n == "Zaomeng/TitleLiveBackdrop") return false;

            // Built-in 管线专属着色器在 URP 下会显示紫红（#FF00FF）
            if (n == "Standard" || n == "Standard (Specular setup)" || n == "Autodesk Interactive") return true;
            if (n == "Zaomeng/WukongFilmSkin" || n == "Zaomeng/WukongFilmEye" || n == "Zaomeng/DoubleSidedStandard" || n == "Zaomeng/FoliageCutout") return true;
            if (n.StartsWith("Legacy Shaders/") || n.StartsWith("Mobile/") || n.StartsWith("Particles/")) return true;
            if (n == "Hidden/InternalErrorShader" || !sh.isSupported) return true;

            return false;
        }

        Material GetOrCreateUpgraded(Material src)
        {
            if (upgradedCache.TryGetValue(src, out Material cached) && cached != null)
                return cached;

            string shName = src.shader != null ? src.shader.name : string.Empty;
            Material dst;

            if (shName.StartsWith("Particles/") || shName.StartsWith("Legacy Shaders/Particles/"))
            {
                dst = ConvertParticleMaterial(src, shName);
            }
            else if (shName == "Zaomeng/WukongFilmSkin")
            {
                dst = ConvertWukongSkinMaterial(src);
            }
            else if (shName == "Zaomeng/WukongFilmEye")
            {
                dst = ConvertWukongEyeMaterial(src);
            }
            else
            {
                dst = ConvertStandardLikeMaterial(src, shName);
            }

            if (dst != null)
            {
                dst.name = src.name + "_URP_Runtime";
                upgradedCache[src] = dst;
                generatedClones.Add(dst);
            }
            return dst;
        }

        Material ConvertWukongSkinMaterial(Material src)
        {
            var dst = new Material(urpLit);
            Texture mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            Color tint = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            if (mainTex != null)
            {
                dst.SetTexture("_BaseMap", mainTex);
                dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }
            dst.SetColor("_BaseColor", tint);
            dst.SetFloat("_Metallic", 0f);
            dst.SetFloat("_Smoothness", 0.24f);
            dst.SetFloat("_Surface", 0f);
            dst.SetFloat("_EnvironmentReflections", 1f);
            dst.SetFloat("_SpecularHighlights", 1f);
            return dst;
        }

        Material ConvertWukongEyeMaterial(Material src)
        {
            var dst = new Material(urpLit);
            Texture mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            Color tint = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            if (mainTex != null)
            {
                dst.SetTexture("_BaseMap", mainTex);
                dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }
            dst.SetColor("_BaseColor", tint);
            dst.SetFloat("_Metallic", 0.04f);
            dst.SetFloat("_Smoothness", 0.90f);
            dst.SetFloat("_Surface", 0f);
            return dst;
        }

        Material ConvertParticleMaterial(Material src, string shName)
        {
            Shader target = urpParticlesUnlit != null ? urpParticlesUnlit : urpLit;
            var dst = new Material(target);

            Texture mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            if (mainTex != null)
            {
                dst.SetTexture("_BaseMap", mainTex);
                dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }

            Color col = Color.white;
            if (src.HasProperty("_TintColor")) col = src.GetColor("_TintColor");
            else if (src.HasProperty("_Color")) col = src.GetColor("_Color");
            dst.SetColor("_BaseColor", col);

            bool isAdditive = shName.IndexOf("Additive", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (dst.HasProperty("_Surface")) dst.SetFloat("_Surface", 1f);
            if (dst.HasProperty("_Blend")) dst.SetFloat("_Blend", isAdditive ? 2f : 0f);
            if (dst.HasProperty("_SrcBlend")) dst.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (dst.HasProperty("_DstBlend")) dst.SetFloat("_DstBlend", (float)(isAdditive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (dst.HasProperty("_ZWrite")) dst.SetFloat("_ZWrite", 0f);
            dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dst.renderQueue = (int)RenderQueue.Transparent;
            return dst;
        }

        Material ConvertStandardLikeMaterial(Material src, string shName)
        {
            var dst = new Material(urpLit);

            // BaseMap & BaseColor
            if (src.HasProperty("_MainTex"))
            {
                Texture tex = src.GetTexture("_MainTex");
                if (tex != null)
                {
                    dst.SetTexture("_BaseMap", tex);
                    dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                    dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
                }
            }

            Color baseCol = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            dst.SetColor("_BaseColor", baseCol);

            // Metallic & Smoothness
            if (src.HasProperty("_Metallic"))
                dst.SetFloat("_Metallic", src.GetFloat("_Metallic"));
            if (src.HasProperty("_Glossiness"))
                dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
            else if (src.HasProperty("_Smoothness"))
                dst.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));

            if (src.HasProperty("_MetallicGlossMap"))
            {
                Texture mg = src.GetTexture("_MetallicGlossMap");
                if (mg != null)
                {
                    dst.SetTexture("_MetallicGlossMap", mg);
                    dst.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (src.HasProperty("_GlossMapScale"))
                        dst.SetFloat("_Smoothness", src.GetFloat("_GlossMapScale"));
                }
            }

            // Normal Map
            if (src.HasProperty("_BumpMap"))
            {
                Texture bump = src.GetTexture("_BumpMap");
                if (bump != null)
                {
                    dst.SetTexture("_BumpMap", bump);
                    dst.EnableKeyword("_NORMALMAP");
                    if (src.HasProperty("_BumpScale"))
                        dst.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
                }
            }

            // Occlusion
            if (src.HasProperty("_OcclusionMap"))
            {
                Texture occ = src.GetTexture("_OcclusionMap");
                if (occ != null)
                {
                    dst.SetTexture("_OcclusionMap", occ);
                    dst.EnableKeyword("_OCCLUSIONMAP");
                    if (src.HasProperty("_OcclusionStrength"))
                        dst.SetFloat("_OcclusionStrength", src.GetFloat("_OcclusionStrength"));
                }
            }

            // Emission
            bool hasEmission = src.IsKeywordEnabled("_EMISSION");
            if (src.HasProperty("_EmissionColor"))
            {
                Color emCol = src.GetColor("_EmissionColor");
                if (emCol.maxColorComponent > 0.001f) hasEmission = true;
                if (hasEmission)
                {
                    dst.EnableKeyword("_EMISSION");
                    dst.SetColor("_EmissionColor", emCol);
                }
            }
            if (src.HasProperty("_EmissionMap"))
            {
                Texture emTex = src.GetTexture("_EmissionMap");
                if (emTex != null)
                {
                    dst.SetTexture("_EmissionMap", emTex);
                    dst.EnableKeyword("_EMISSION");
                }
            }

            // Surface Mode: Opaque / Cutout / Transparent
            int mode = src.HasProperty("_Mode") ? Mathf.RoundToInt(src.GetFloat("_Mode")) : 0;
            bool isCornea = src.name != null && src.name.IndexOf("Cornea", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isFoliageCutout = shName == "Zaomeng/FoliageCutout";
            bool isDoubleSided = shName == "Zaomeng/DoubleSidedStandard" || isFoliageCutout
                              || (src.HasProperty("_Cull") && Mathf.RoundToInt(src.GetFloat("_Cull")) == 0);

            if (isDoubleSided && dst.HasProperty("_Cull"))
                dst.SetFloat("_Cull", 0f);

            if (mode >= 2 || isCornea)
            {
                dst.SetFloat("_Surface", 1f);
                dst.SetFloat("_Blend", 0f);
                dst.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                dst.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                dst.SetFloat("_ZWrite", 0f);
                dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                dst.SetOverrideTag("RenderType", "Transparent");
                dst.renderQueue = (int)RenderQueue.Transparent;
                if (isCornea)
                {
                    // 角膜镜面透亮，避免发白遮挡虹膜
                    Color corneaCol = baseCol;
                    corneaCol.a = Mathf.Min(corneaCol.a, 0.14f);
                    dst.SetColor("_BaseColor", corneaCol);
                    dst.SetFloat("_Smoothness", 0.96f);
                }
            }
            else if (mode == 1 || isFoliageCutout || src.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                dst.SetFloat("_Surface", 0f);
                dst.SetFloat("_AlphaClip", 1f);
                float cutoff = src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.45f;
                dst.SetFloat("_Cutoff", cutoff);
                dst.EnableKeyword("_ALPHATEST_ON");
                dst.SetOverrideTag("RenderType", "TransparentCutout");
                dst.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                dst.SetFloat("_Surface", 0f);
                dst.SetFloat("_AlphaClip", 0f);
                dst.SetFloat("_SrcBlend", (float)BlendMode.One);
                dst.SetFloat("_DstBlend", (float)BlendMode.Zero);
                dst.SetFloat("_ZWrite", 1f);
                dst.SetOverrideTag("RenderType", "Opaque");
                dst.renderQueue = (int)RenderQueue.Geometry;
            }

            return dst;
        }
    }
}
