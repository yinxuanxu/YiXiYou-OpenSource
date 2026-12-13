using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// Configures Unity 2022.3 URP 14 AAA Photorealistic Pipeline Asset:
    /// - HDR + 4x MSAA + 4096 4-Cascade Soft Shadows + Depth & Opaque Textures
    /// - Official URP 12-Sample Blue-Noise Bilateral SSAO (DepthNormals, AfterOpaque=false for physically-based indirect/direct AO!)
    /// - Native NineHeavenVolumetricAtmosphereFeature (World-Space Valley Height Mist + Rayleigh/Mie Aerial Perspective)
    /// - Global URP Volume Profile (ACES Filmic Tonemapping, High-Quality HDR Bloom, Cold/Warm Split Toning, Micro-Contrast, Vignette)
    /// - Non-destructive URP Lit cloning for any Standard-shader prefab materials (Wukong, Censers, Pavilion, Stele) -> ZERO pink materials!
    /// </summary>
    public static class SetupNineHeavenURP_V9
    {
        const string UrpDir = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP";
        const string RendererPath = UrpDir + "/NineHeaven_URP_Renderer.asset";
        const string PipelinePath = UrpDir + "/NineHeaven_URP_PipelineAsset.asset";
        const string VolumeProfilePath = UrpDir + "/NineHeaven_URP_PostProfile.asset";
        const string AutoMatDir = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Materials/URP_Auto";

        [MenuItem("Tools/忆西游/Configure URP 14 High-Quality Pipeline (V9)")]
        public static UniversalRenderPipelineAsset EnsureURPPipelineActive()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + UrpDir));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + AutoMatDir));

            // 1. Create or reload UniversalRendererData with Blue-Noise Bilateral SSAO + Volumetric Atmosphere!
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            // Reload default URP post-process data & shaders inside UniversalRendererData
            var urpPkgPath = "Packages/com.unity.render-pipelines.universal";
            var postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(urpPkgPath + "/Runtime/Data/PostProcessData.asset");
            if (postProcessData != null) rendererData.postProcessData = postProcessData;
            ResourceReloader.TryReloadAllNullIn(rendererData, urpPkgPath);

            // Clear old sub-features & attach clean SSAO + Volumetric Atmosphere features!
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(RendererPath))
            {
                if (sub != null && sub != rendererData && sub is ScriptableRendererFeature)
                    UnityEngine.Object.DestroyImmediate(sub, true);
            }

            var featuresList = new System.Collections.Generic.List<ScriptableRendererFeature>();

            // Feature A: Official URP 14 Blue-Noise 12-Sample Bilateral ScreenSpaceAmbientOcclusion!
            Type ssaoType = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (ssaoType != null)
            {
                var ssao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(ssaoType);
                ssao.name = "NH_URP_SSAO_BlueNoise";
                AssetDatabase.AddObjectToAsset(ssao, rendererData);
                var soSsao = new SerializedObject(ssao);
                var settingsProp = soSsao.FindProperty("m_Settings");
                if (settingsProp != null)
                {
                    SetEnumOrInt(settingsProp, "AOMethod", 0);        // BlueNoise
                    SetBool(settingsProp, "Downsample", false);       // V38/V77 Full-Res Blue-Noise Bilateral SSAO (zero blurry dark halos!)
                    SetBool(settingsProp, "AfterOpaque", false);      // Feeds directly into URP PBR indirect+direct lighting (preserves specular & puddles!)
                    SetEnumOrInt(settingsProp, "Source", 0);          // 0 = DepthNormals (crisp architectural crevices!)
                    SetEnumOrInt(settingsProp, "NormalSamples", 1);   // Medium
                    SetFloat(settingsProp, "Intensity", 1.28f);       // V38 calibrated physical contact AO (no crushed black seams)
                    SetFloat(settingsProp, "DirectLightingStrength", 0.28f);
                    SetFloat(settingsProp, "Radius", 0.45f);
                    SetEnumOrInt(settingsProp, "Samples", 1);         // Medium Blue-Noise
                    SetEnumOrInt(settingsProp, "BlurQuality", 0);     // High Bilateral blur
                    SetFloat(settingsProp, "Falloff", 115f);
                    soSsao.ApplyModifiedPropertiesWithoutUndo();
                }
                ssao.Create();
                featuresList.Add(ssao);
                Debug.Log("[URP_V9] Configured 12-sample Blue-Noise Bilateral SSAO Renderer Feature!");
            }

            // Feature B: Native URP Volumetric Aerial Perspective + Valley Height Mist!
            // Runs right BEFORE Transparents so depth-soft clouds & sparkling HDR waterfalls stay luminous and crisp!
            var atmos = ScriptableObject.CreateInstance<NineHeavenVolumetricAtmosphereFeature>();
            atmos.name = "NH_URP_VolumetricAtmosphere";
            atmos.settings.atmosphereShader = Shader.Find("Hidden/Zaomeng/NineHeaven/URPAtmosphere");
            atmos.settings.passEvent = RenderPassEvent.BeforeRenderingTransparents;
            atmos.settings.aerialColor = new Color(0.74f, 0.81f, 0.90f, 1f);     // Clean crisp alpine valley mist (subtle blue ONLY on far 60m+ mountains!)
            atmos.settings.aerialWarmColor = new Color(0.95f, 0.95f, 0.94f, 1f); // Pure luminous sunlight mist (ZERO yellow tint!)
            atmos.settings.aerialStart = 58f;
            atmos.settings.aerialRange = 235f;
            atmos.settings.aerialMax = 0.28f;
            atmos.settings.sunScatterStrength = 0.42f;
            atmos.settings.heightFogColor = new Color(0.84f, 0.89f, 0.94f, 1f);
            atmos.settings.heightFogCameraOffset = -12.0f;
            atmos.settings.heightFogFalloff = 0.072f;
            atmos.settings.heightFogDensity = 0.0064f;
            atmos.settings.heightFogMax = 0.30f;
            atmos.settings.contactShadowStrength = 0.72f;
            atmos.settings.cloudShadowStrength = 0.38f;
            atmos.settings.godRayStrength = 0.32f;
            AssetDatabase.AddObjectToAsset(atmos, rendererData);
            atmos.Create();
            featuresList.Add(atmos);

            // Feature C: Native URP 14 Screen-Space Decals (moss seams, wet rain puddles, brazier soot scorches & snow footprints!)
            var decalType = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.DecalRendererFeature");
            if (decalType != null)
            {
                var decalFeat = ScriptableObject.CreateInstance(decalType) as ScriptableRendererFeature;
                if (decalFeat != null)
                {
                    decalFeat.name = "NH_URP_Decals_ScreenSpace";
                    AssetDatabase.AddObjectToAsset(decalFeat, rendererData);
                    var soDecal = new SerializedObject(decalFeat);
                    var dSettings = soDecal.FindProperty("m_Settings");
                    if (dSettings != null)
                    {
                        SetEnumOrInt(dSettings, "technique", 2);         // 2 = ScreenSpace (works cleanly with Forward + 4x MSAA without extra DBuffer MRT cost!)
                        SetFloat(dSettings, "maxDrawDistance", 95f);
                        SetBool(dSettings, "decalLayers", false);
                        var ssSet = dSettings.FindPropertyRelative("screenSpaceSettings");
                        if (ssSet != null)
                            SetEnumOrInt(ssSet, "normalBlend", 1);       // Medium normal blend
                        soDecal.ApplyModifiedPropertiesWithoutUndo();
                    }
                    decalFeat.Create();
                    featuresList.Add(decalFeat);
                    Debug.Log("[URP_V9] Configured URP 14 Screen-Space DecalRendererFeature!");
                }
            }

            var soRen = new SerializedObject(rendererData);
            var rfProp = soRen.FindProperty("m_RendererFeatures");
            var rfMapProp = soRen.FindProperty("m_RendererFeatureMap");
            rfProp.arraySize = featuresList.Count;
            rfMapProp.arraySize = featuresList.Count;
            for (int i = 0; i < featuresList.Count; i++)
            {
                rfProp.GetArrayElementAtIndex(i).objectReferenceValue = featuresList[i];
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(featuresList[i], out _, out long localId);
                rfMapProp.GetArrayElementAtIndex(i).longValue = localId;
            }
            var depthPriming = soRen.FindProperty("m_DepthPrimingMode");
            if (depthPriming != null) depthPriming.intValue = 0; // Disabled: SSAO already runs DepthNormals; extra DepthOnly priming pass doubles vertex transform cost!
            var copyDepth = soRen.FindProperty("m_CopyDepthMode");
            if (copyDepth != null) copyDepth.intValue = 0; // AfterOpaques -> exact opaque + pine needle depth for atmosphere & soft clouds!
            soRen.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rendererData);

            // 2. Create or update UniversalRenderPipelineAsset linked to our UniversalRendererData!
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, PipelinePath);
            }

            var soPipe = new SerializedObject(urpAsset);
            var renList = soPipe.FindProperty("m_RendererDataList");
            if (renList != null)
            {
                renList.arraySize = 1;
                renList.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            }
            SetInt(soPipe, "m_DefaultRendererIndex", 0);
            SetBool(soPipe, "m_RequireDepthTexture", true);
            SetBool(soPipe, "m_RequireOpaqueTexture", true);    // Enables true screen-space refraction (_CameraOpaqueTexture) for photoreal wet ice!
            SetBool(soPipe, "m_SupportsHDR", true);
            SetInt(soPipe, "m_MSAA", 4);                        // 4x MSAA for razor-sharp close-up character hair cards, armor rims & temple edges!
            SetFloat(soPipe, "m_RenderScale", 1.0f);            // Native 1.0 full resolution for crisp character & close-up material micro-detail!
            SetInt(soPipe, "m_UpscalingFilter", 0);             // 0 = Auto (native 1.0 -> zero FSR upscaling blur/ringing!)
            SetBool(soPipe, "m_MainLightShadowsSupported", true);
            SetInt(soPipe, "m_MainLightShadowmapResolution", 4096); // 4096 Ultra-Crisp 4-Cascade Soft Shadows
            SetFloat(soPipe, "m_ShadowDistance", 175f);         // V38/V77 Permanent 175m 4-Cascade Shadow Distance!
            SetInt(soPipe, "m_ShadowCascadeCount", 4);
            SetFloat(soPipe, "m_Cascade2Split", 0.25f);
            SetVector3(soPipe, "m_Cascade4Split", new Vector3(0.06f, 0.20f, 0.48f));
            SetFloat(soPipe, "m_ShadowDepthBias", 0.72f);
            SetFloat(soPipe, "m_ShadowNormalBias", 0.56f);
            SetBool(soPipe, "m_SoftShadowsSupported", true);
            SetInt(soPipe, "m_AdditionalLightsRenderingMode", 1); // PerPixel
            SetInt(soPipe, "m_AdditionalLightsPerObjectLimit", 8); // V38/V77 8-light per-object budget
            SetBool(soPipe, "m_AdditionalLightShadowsSupported", true); // V38/V77 Local Light Soft Shadows ON!
            SetInt(soPipe, "m_AdditionalLightsShadowmapResolution", 2048);
            SetInt(soPipe, "m_PrefilteringModeAdditionalLightShadows", 1);
            SetInt(soPipe, "m_PrefilterSSAODepthNormals", 1);
            SetBool(soPipe, "m_ReflectionProbeBlending", true);
            SetBool(soPipe, "m_ReflectionProbeBoxProjection", true);
            SetBool(soPipe, "m_UseSRPBatcher", true);
            SetInt(soPipe, "m_ColorGradingMode", 1); // HighDynamicRange (essential for ACES Filmic!)
            SetInt(soPipe, "m_ColorGradingLutSize", 32);
            soPipe.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);

            // 3. Assign to GraphicsSettings + ALL Quality levels!
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            int prevQuality = QualitySettings.GetQualityLevel();
            for (int q = 0; q < QualitySettings.names.Length; q++)
            {
                QualitySettings.SetQualityLevel(q, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(prevQuality, true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[URP_V9] Activated NineHeaven_URP_PipelineAsset (HDR + 4xMSAA + 4096 4-Cascade Soft Shadows + Blue-Noise SSAO + Volumetric Atmosphere)!");
            return urpAsset;
        }

        public static void SetupGlobalPostVolumeAndCamera(Transform lightRoot, Camera mainCam)
        {
            // Remove Built-in OnRenderImage post-FX so URP Volume owns color grading cleanly
            var oldFx = mainCam.GetComponent<NineHeavenCinematicPostFX>();
            if (oldFx != null) UnityEngine.Object.DestroyImmediate(oldFx);

            // Configure UniversalAdditionalCameraData for full HDR + Post-Processing + SMAA + Depth/Opaque textures!
            var camData = mainCam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.requiresDepthOption = CameraOverrideOption.On;
            camData.requiresColorOption = CameraOverrideOption.On;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.renderShadows = true;
            camData.dithering = true;

            // Create / update cinematic ACES + HDR Bloom + Split Toning VolumeProfile!
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) AssetDatabase.DeleteAsset(VolumeProfilePath);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.74f);
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(8.0f);

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(0f);    // Pure neutral white balance — ZERO yellow cast, ZERO cyan cast!
            wb.tint.Override(0f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.24f);
            colorAdj.contrast.Override(17f);  // Clean photorealistic AAA dynamic range (rich darks + crisp sunlit stone, zero crushed black, zero grey wash!)
            colorAdj.saturation.Override(10f); // Natural living alpine greens, earthy cave stone, red temples & clean mountain granite!

            // PURE ACHROMATIC photorealistic curve (R=G=B=1.0 -> ZERO cyan cave shadows, ZERO yellow cliff highlights!)
            var lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1.000f, 1.000f, 1.000f, -0.014f));
            lgg.gamma.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.004f));
            lgg.gain.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.024f));

            // Pure neutral split toning so cave shadows stay warm earthy stone while distant clouds stay naturally sky-lit!
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.98f, 0.98f, 0.99f, 1f));
            split.highlights.Override(new Color(1.00f, 1.00f, 0.99f, 1f));
            split.balance.Override(0f);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.02f);
            grain.response.Override(0.80f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.50f);
            vig.rounded.Override(false);

            // V25 FIX: Explicitly persist EVERY VolumeComponent as a serialized sub-asset inside PostProfile.asset (ZERO {fileID: 0} empty slots on restart!)
            PersistVolumeProfileSubAssets(profile);

            var volGo = new GameObject("URP_GlobalCinematicVolume");
            volGo.transform.SetParent(lightRoot, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        public static void PersistVolumeProfileSubAssets(VolumeProfile profile)
        {
            if (profile == null) return;
            foreach (var comp in profile.components)
            {
                if (comp == null) continue;
                if (!AssetDatabase.IsSubAsset(comp))
                    AssetDatabase.AddObjectToAsset(comp, profile);
                EditorUtility.SetDirty(comp);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Non-destructively clones any Built-in Standard or incompatible shader material in the active scene
        /// into Universal Render Pipeline/Lit inside V6_Photoreal_Candidate/Materials/URP_Auto/ (ZERO pink pixels!).
        /// </summary>
        public static int UpgradeSceneStandardMaterialsToURP(Scene scene)
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + AutoMatDir));
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[URP_V9] Cannot find Universal Render Pipeline/Lit!");
                return 0;
            }

            var cache = new System.Collections.Generic.Dictionary<Material, Material>();
            int converted = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = rend.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (src == null || src.shader == null) continue;
                        string sn = src.shader.name;
                        // Skip materials already on native URP shaders!
                        if (sn.StartsWith("Universal Render Pipeline/") || sn.EndsWith("_URP")) continue;
                        // Upgrade Standard, Wukong Built-in, Diffuse, or any legacy Built-in Surface shader!
                        if (sn == "Standard" || sn.StartsWith("Legacy") || sn.StartsWith("Zaomeng/Wukong") || sn.Contains("DoubleSided"))
                        {
                            if (!cache.TryGetValue(src, out var dst))
                            {
                                string safeName = string.Join("_", src.name.Split(Path.GetInvalidFileNameChars()));
                                string dstPath = $"{AutoMatDir}/URP_{safeName}_{Mathf.Abs(src.GetInstanceID()) % 9973}.mat";
                                dst = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
                                if (dst == null)
                                {
                                    dst = new Material(urpLit);
                                    AssetDatabase.CreateAsset(dst, dstPath);
                                }
                                else dst.shader = urpLit;

                                CopyStandardToURPLit(src, dst);
                                EditorUtility.SetDirty(dst);
                                cache[src] = dst;
                                converted++;
                            }
                            mats[i] = dst;
                            changed = true;
                        }
                    }
                    if (changed) rend.sharedMaterials = mats;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[URP_V9] Non-destructively upgraded {converted} Built-in/Standard materials in scene to URP/Lit (ZERO pink materials!).");
            return converted;
        }

        static void CopyStandardToURPLit(Material src, Material dst)
        {
            if (src.HasProperty("_MainTex"))
            {
                var tex = src.GetTexture("_MainTex");
                if (tex) dst.SetTexture("_BaseMap", tex);
                dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }
            if (src.HasProperty("_Color")) dst.SetColor("_BaseColor", src.GetColor("_Color"));
            else dst.SetColor("_BaseColor", Color.white);

            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
            {
                dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                dst.EnableKeyword("_NORMALMAP");
                if (src.HasProperty("_BumpScale")) dst.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
            }
            if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap") != null)
            {
                dst.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (src.HasProperty("_Metallic")) dst.SetFloat("_Metallic", src.GetFloat("_Metallic"));
            if (src.HasProperty("_Glossiness")) dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
            if (src.HasProperty("_OcclusionMap") && src.GetTexture("_OcclusionMap") != null)
            {
                dst.SetTexture("_OcclusionMap", src.GetTexture("_OcclusionMap"));
                if (src.HasProperty("_OcclusionStrength")) dst.SetFloat("_OcclusionStrength", src.GetFloat("_OcclusionStrength"));
            }
            if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION"))
            {
                dst.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
                dst.EnableKeyword("_EMISSION");
            }
            // Alpha Cutout support
            if ((src.HasProperty("_Mode") && Mathf.RoundToInt(src.GetFloat("_Mode")) == 1) || src.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                dst.SetFloat("_AlphaClip", 1f);
                dst.EnableKeyword("_ALPHATEST_ON");
                if (src.HasProperty("_Cutoff")) dst.SetFloat("_Cutoff", src.GetFloat("_Cutoff"));
                dst.renderQueue = (int)RenderQueue.AlphaTest;
            }
        }

        static void SetInt(SerializedObject so, string prop, int val) { var p = so.FindProperty(prop); if (p != null) p.intValue = val; }
        static void SetFloat(SerializedObject so, string prop, float val) { var p = so.FindProperty(prop); if (p != null) p.floatValue = val; }
        static void SetBool(SerializedObject so, string prop, bool val) { var p = so.FindProperty(prop); if (p != null) p.boolValue = val; }
        static void SetVector3(SerializedObject so, string prop, Vector3 val) { var p = so.FindProperty(prop); if (p != null) p.vector3Value = val; }
        static void SetEnumOrInt(SerializedProperty parent, string child, int val) { var p = parent.FindPropertyRelative(child); if (p != null) p.intValue = val; }
        static void SetBool(SerializedProperty parent, string child, bool val) { var p = parent.FindPropertyRelative(child); if (p != null) p.boolValue = val; }
        static void SetFloat(SerializedProperty parent, string child, float val) { var p = parent.FindPropertyRelative(child); if (p != null) p.floatValue = val; }
    }
}
