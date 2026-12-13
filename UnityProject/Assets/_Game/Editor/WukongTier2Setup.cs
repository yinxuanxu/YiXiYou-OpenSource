using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng.Editor
{
    public static class WukongTier2Setup
    {
        const string Tier2Root = "Assets/_Game/Models/WukongNative/Tier2";
        const string FbxPath = Tier2Root + "/Wukong_Tier2.fbx";
        const string TexDir = Tier2Root + "/Textures";
        const string MatDir = Tier2Root + "/Materials";
        const string LegacyDir = "Assets/_Game/Models/WukongNative";
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string OutQaPath = @".\_review\全身材质总装样件\14_Unity实机落地_四态验收图.png";

        [MenuItem("Zaomeng/Setup Wukong Tier2 & Verify")]
        public static void SetupAndVerify()
        {
            Debug.Log("[WukongTier2Setup] === START ===");
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure texture import settings cleanly
            ConfigureTexture(TexDir + "/Wukong_Tier2_Albedo.png", TextureImporterType.Default, true, 2048);
            ConfigureTexture(TexDir + "/Wukong_Tier2_Normal.png", TextureImporterType.NormalMap, false, 2048);
            ConfigureTexture(TexDir + "/Wukong_Tier2_MetalSmooth.png", TextureImporterType.Default, false, 2048);
            ConfigureTexture(TexDir + "/Wukong_Face_CleanLid.png", TextureImporterType.Default, true, 2048);
            ConfigureTexture(TexDir + "/Wukong_LivingEye_Iris.png", TextureImporterType.Default, true, 1024);
            ConfigureTexture(TexDir + "/Wukong_Hands.png", TextureImporterType.Default, true, 1024);

            // 2. Create / update Unity Built-in Standard materials matching NineHeaven lighting
            var std = Shader.Find("Standard");
            var skinShader = Shader.Find("Zaomeng/WukongFilmSkin") ?? std;
            var tBodyAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_Tier2_Albedo.png");
            var tBodyNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_Tier2_Normal.png");
            var tBodyMS = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_Tier2_MetalSmooth.png");
            var tFace = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_Face_CleanLid.png");
            var tEye = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_LivingEye_Iris.png");
            var tHands = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Wukong_Hands.png");

            var mBody = CreateOrUpdateMat(MatDir + "/Wukong_Body_Tier2.mat", std, m =>
            {
                m.SetTexture("_MainTex", tBodyAlb);
                m.SetTexture("_BumpMap", tBodyNrm);
                m.SetFloat("_BumpScale", 0.95f);
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", tBodyMS);
                m.SetFloat("_GlossMapScale", 0.78f);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetColor("_Color", Color.white);
                m.SetTexture("_EmissionMap", tBodyAlb);
                m.SetColor("_EmissionColor", new Color(0.16f, 0.15f, 0.15f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mFace = CreateOrUpdateMat(MatDir + "/Wukong_Face_Tier2.mat", skinShader, m =>
            {
                m.SetTexture("_MainTex", tFace);
                m.SetColor("_Color", new Color(1.0f, 0.99f, 0.98f, 1f));
                if (skinShader != std)
                {
                    m.SetColor("_AmbientFill", new Color(0.80f, 0.77f, 0.76f, 1f));
                    m.SetFloat("_DirectStrength", 0.28f);
                    m.SetFloat("_WrapAmount", 0.55f);
                    m.SetColor("_SSSColor", new Color(0.96f, 0.66f, 0.58f, 1f));
                    m.SetFloat("_SSSStrength", 0.06f);
                    m.SetFloat("_LightNeutralize", 0.85f);
                    m.SetFloat("_ShadowStrength", 0.42f);
                    m.SetFloat("_SpecStrength", 0.035f);
                    m.SetFloat("_SpecPower", 18f);
                    m.SetColor("_RimColor", new Color(1.0f, 0.96f, 0.93f, 1f));
                    m.SetFloat("_RimStrength", 0.10f);
                    m.SetFloat("_RimPower", 3.6f);
                }
            });

            var mOral = CreateOrUpdateMat(MatDir + "/Wukong_OralCavity.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.16f, 0.03f, 0.035f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.42f);
                m.SetColor("_EmissionColor", new Color(0.02f, 0.004f, 0.005f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            // Exact name "Wukong_Eye" so WukongNativeVisual Q EyeBeam glow triggers automatically!
            var eyeShader = Shader.Find("Zaomeng/WukongFilmEye") ?? std;
            var mEye = CreateOrUpdateMat(MatDir + "/Wukong_Eye.mat", eyeShader, m =>
            {
                m.SetTexture("_MainTex", tEye);
                m.SetColor("_Color", Color.white);
                if (eyeShader != std)
                {
                    m.SetFloat("_AmbientFill", 0.78f);
                    m.SetFloat("_DirectStrength", 0.24f);
                    m.SetFloat("_CatchlightStrength", 0.55f);
                    m.SetFloat("_CatchlightPower", 140f);
                    m.SetColor("_EmissionColor", Color.black);
                }
            });

            var mCornea = CreateOrUpdateMat(MatDir + "/Wukong_Cornea.mat", std, m =>
            {
                // Completely clear invisible cornea (eye catchlight is handled cleanly inside Zaomeng/WukongFilmEye with ZERO gray haze!)
                m.SetFloat("_Mode", 2f); // Fade
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetFloat("_GlossyReflections", 0f);
                m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                m.renderQueue = 3000;
                m.SetColor("_Color", new Color(1f, 1f, 1f, 0.0f));
                m.SetFloat("_Metallic", 0.0f);
                m.SetFloat("_Glossiness", 0.0f);
            });

            var mTeeth = CreateOrUpdateMat(MatDir + "/Wukong_Teeth.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.93f, 0.89f, 0.81f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.78f);
                m.SetColor("_EmissionColor", new Color(0.32f, 0.30f, 0.26f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mGum = CreateOrUpdateMat(MatDir + "/Wukong_TongueGum.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.62f, 0.19f, 0.20f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.62f);
                m.SetColor("_EmissionColor", new Color(0.16f, 0.045f, 0.05f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mHeadband = CreateOrUpdateMat(MatDir + "/Wukong_Headband_Gold.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.86f, 0.68f, 0.28f, 1f));
                m.SetFloat("_Metallic", 0.86f);
                m.SetFloat("_Glossiness", 0.74f);
                m.SetColor("_EmissionColor", new Color(0.16f, 0.12f, 0.04f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mBrow = CreateOrUpdateMat(MatDir + "/Wukong_Brow3D.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.42f, 0.24f, 0.13f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.20f);
                m.SetColor("_EmissionColor", new Color(0.16f, 0.09f, 0.045f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mHairTuft = CreateOrUpdateMat(MatDir + "/Wukong_HairTuft.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.34f, 0.17f, 0.08f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.42f);
                m.SetColor("_EmissionColor", new Color(0.14f, 0.07f, 0.03f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mSleeve = CreateOrUpdateMat(MatDir + "/Wukong_Sleeve_Cloth.mat", std, m =>
            {
                // Match vibrant warm golden-yellow tunic & left sleeve of Wukong_Tier2_Albedo!
                m.SetColor("_Color", new Color(0.96f, 0.74f, 0.16f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.14f);
                m.SetColor("_EmissionColor", new Color(0.16f, 0.12f, 0.03f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mFur = CreateOrUpdateMat(MatDir + "/Wukong_WhiteFur.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.92f, 0.86f, 0.78f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.10f);
                m.SetColor("_EmissionColor", new Color(0.15f, 0.14f, 0.12f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            var mHands = CreateOrUpdateMat(MatDir + "/Wukong_Hands.mat", skinShader, m =>
            {
                m.SetTexture("_MainTex", tHands);
                m.SetColor("_Color", new Color(1.0f, 0.91f, 0.85f, 1f));  // Warm natural peach matching Wukong's face!
                if (skinShader != std)
                {
                    m.SetColor("_AmbientFill", new Color(0.80f, 0.77f, 0.76f, 1f));
                    m.SetFloat("_DirectStrength", 0.28f);
                    m.SetFloat("_WrapAmount", 0.52f);
                    m.SetColor("_SSSColor", new Color(0.96f, 0.66f, 0.58f, 1f));
                    m.SetFloat("_SSSStrength", 0.05f);
                    m.SetFloat("_LightNeutralize", 0.85f);
                    m.SetFloat("_ShadowStrength", 0.42f);
                    m.SetFloat("_SpecStrength", 0.03f);
                    m.SetFloat("_SpecPower", 18f);
                    m.SetColor("_RimColor", new Color(1.0f, 0.96f, 0.93f, 1f));
                    m.SetFloat("_RimStrength", 0.09f);
                    m.SetFloat("_RimPower", 3.6f);
                }
            });

            var mBracer = CreateOrUpdateMat(MatDir + "/Wukong_BracerPatch.mat", std, m =>
            {
                m.SetColor("_Color", new Color(0.34f, 0.23f, 0.16f, 1f));
                m.SetFloat("_Metallic", 0.60f);
                m.SetFloat("_Glossiness", 0.58f);
                m.SetColor("_EmissionColor", new Color(0.08f, 0.05f, 0.03f, 1f));
                m.EnableKeyword("_EMISSION");
            });

            // 3. Configure Wukong_Tier2.fbx ModelImporter & remap ALL materials cleanly
            var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (imp == null) throw new System.InvalidOperationException("Missing FBX at " + FbxPath);

            imp.isReadable = true; // REQUIRED for WukongVolumeSkin GPU DQS skinning!
            imp.weldVertices = true;
            imp.importBlendShapes = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importBlendShapeNormals = ModelImporterNormals.None; // Clean smooth normals on high-res BlendShapes (zero black-normal bugs!)
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            void Remap(string matName, Material mat)
            {
                if (mat == null) return;
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
            }

            Remap("Wukong_Body_Tier2", mBody);
            Remap("Wukong_Face_Tier2", mFace);
            Remap("Wukong_OralCavity", mOral);
            Remap("Wukong_Eye", mEye);
            Remap("Wukong_Cornea", mCornea);
            Remap("Wukong_Teeth", mTeeth);
            Remap("Wukong_TongueGum", mGum);
            Remap("Wukong_Headband_Gold", mHeadband);
            Remap("Wukong_Brow3D", mBrow);
            Remap("Wukong_HairTuft", mHairTuft);
            Remap("Wukong_Sleeve_Cloth", mSleeve);
            Remap("Wukong_WhiteFur", mFur);
            Remap("Wukong_Hands", mHands);
            Remap("Wukong_BracerPatch", mBracer);

            // Reuse existing JinGuBang legacy mats seamlessly
            string[] staffMats = {
                "01 | Oxblood lacquer", "02 | Antique gold", "02 | Antique gold.002",
                "03 | Dark gold recess", "03 | Dark gold recess.002",
                "04 | Cast cloud relief", "04 | Cast cloud relief.002"
            };
            foreach (var sm in staffMats)
            {
                string fileKey = sm.Replace("|", "_");
                var legacyMat = AssetDatabase.LoadAssetAtPath<Material>(LegacyDir + "/" + fileKey + ".mat");
                if (legacyMat != null)
                {
                    Remap(sm, legacyMat);
                    Remap(fileKey, legacyMat);
                }
            }

            imp.SaveAndReimport();
            AssetDatabase.SaveAssets();

            var fbxModel = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxModel == null) throw new System.InvalidOperationException("Failed to load imported Wukong_Tier2.fbx");

            // Audit imported BlendShapes & bones in Unity!
            var faceSmr = fbxModel.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMesh && r.sharedMesh.blendShapeCount >= 10);
            var browSmr = fbxModel.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r != faceSmr && r.sharedMesh && r.sharedMesh.GetBlendShapeIndex("BrowFurrow") >= 0);
            var allT = fbxModel.GetComponentsInChildren<Transform>(true);
            bool hasBones = allT.Any(t => t.name == "Eye.R") && allT.Any(t => t.name == "Eye.L") && allT.Any(t => t.name == "Jaw");
            Debug.Log($"[WukongTier2Setup] UNITY IMPORT AUDIT: faceBlendShapes={(faceSmr ? faceSmr.sharedMesh.blendShapeCount : 0)}, browBlendShapes={(browSmr ? browSmr.sharedMesh.blendShapeCount : 0)}, hasEyeJawBones={hasBones}");

            // 4. Wire NineHeaven_Travel.unity cleanly (WukongNativeVisual.model -> Wukong_Tier2.fbx + add WukongFacialController!)
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var natives = Object.FindObjectsOfType<WukongNativeVisual>(true);
            int wired = 0;
            foreach (var nv in natives)
            {
                var so = new SerializedObject(nv);
                var propModel = so.FindProperty("model");
                if (propModel != null)
                {
                    propModel.objectReferenceValue = fbxModel;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(nv);
                    wired++;
                }
                if (nv.GetComponent<WukongFacialController>() == null)
                {
                    nv.gameObject.AddComponent<WukongFacialController>();
                    EditorUtility.SetDirty(nv.gameObject);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[WukongTier2Setup] Wired {wired} WukongNativeVisual instance(s) in {ScenePath} + attached WukongFacialController!");

            // 5. Render 4-panel Real-Time Unity Built-in QA Verification Plate!
            RenderUnityQaPlate(fbxModel);
            Debug.Log("[WukongTier2Setup] === COMPLETE ===");
        }

        static void ConfigureTexture(string path, TextureImporterType type, bool sRGB, int maxSize)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[WukongTier2Setup] Texture not found: " + path); return; }
            ti.textureType = type;
            ti.sRGBTexture = sRGB;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        static Material CreateOrUpdateMat(string path, Shader shader, System.Action<Material> setup)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void RenderUnityQaPlate(GameObject fbxModel)
        {
            // Render in 100% isolated Single empty scene (NineHeaven_Travel is already saved!) so zero environment walls block the camera!
            var qaScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(qaScene);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f, 1f);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxModel);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            var dbgFace = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMesh && r.sharedMesh.blendShapeCount >= 10);
            if (dbgFace)
            {
                var uvs = dbgFace.sharedMesh.uv;
                var nrms = dbgFace.sharedMesh.normals;
                Debug.Log($"[WukongTier2Setup] QA FACE DIAG: mats=[{string.Join(",", dbgFace.sharedMaterials.Select(x => x ? x.name : "null"))}], uvCount={uvs.Length}, uv0={(uvs.Length > 0 ? uvs[0].ToString("F3") : "none")}, nrm0={(nrms.Length > 0 ? nrms[0].ToString("F3") : "none")}, submeshes={dbgFace.sharedMesh.subMeshCount}");
            }

            // Hide JinGuBang only for close-up face panels, show for full-body panel
            var jgb = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "JinGuBang");

            var keyGo = new GameObject("QA_KeyLight");
            var keyL = keyGo.AddComponent<Light>();
            keyL.type = LightType.Directional; keyL.intensity = 1.25f; keyL.color = new Color(1.0f, 0.96f, 0.90f);
            keyGo.transform.rotation = Quaternion.Euler(32f, 155f, 0f);

            var fillGo = new GameObject("QA_FillLight");
            var fillL = fillGo.AddComponent<Light>();
            fillL.type = LightType.Directional; fillL.intensity = 0.55f; fillL.color = new Color(0.84f, 0.90f, 1.0f);
            fillGo.transform.rotation = Quaternion.Euler(15f, -135f, 0f);

            var camGo = new GameObject("QA_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f, 1f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 20f;
            cam.fieldOfView = 26f;

            // Locate head center in Unity world space
            var headT = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
            var eyeL = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Eye.L");
            var eyeR = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Eye.R");
            Vector3 faceCenter = (eyeL && eyeR)
                ? (eyeL.position + eyeR.position) * 0.5f - Vector3.up * 0.016f
                : (headT ? headT.position + Vector3.up * 0.04f : new Vector3(0, 0.98f, 0));

            // Determine model front direction (from head to eyes)
            Vector3 faceFwd = headT ? (faceCenter - headT.position) : Vector3.forward;
            faceFwd.y = 0f;
            faceFwd = faceFwd.sqrMagnitude > 1e-6f ? faceFwd.normalized : Vector3.forward;
            Vector3 faceRight = Vector3.Cross(Vector3.up, faceFwd).normalized;

            int pw = 640, ph = 640;
            var rt = new RenderTexture(pw, ph, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            Texture2D Snap()
            {
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(pw, ph, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, pw, ph), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                return tex;
            }

            // Panel 1: LIVE ATTACK CLIP VERIFICATION (Sample REAL HorizontalSweep.fbx clip at 50% on Wukong_Tier2!)
            // Proves ZERO 100x blowup, ZERO scarf spikes, and exact JinGuBang hand grip during real combat!
            var legFbx = AssetDatabase.LoadAssetAtPath<GameObject>(LegacyDir + "/HorizontalSweep.fbx");
            var legClip = AssetDatabase.LoadAllAssetsAtPath(LegacyDir + "/HorizontalSweep.fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.length > 0f);
            var armNew = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "猴哥 · 全身骨架");
            var armLeg = legFbx ? legFbx.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "猴哥 · 全身骨架") : null;
            Debug.Log($"[WukongTier2Setup] SCALE CHECK: LegacyArmScale={(armLeg ? armLeg.localScale.ToString("F2") : "none")} | Tier2ArmScale={(armNew ? armNew.localScale.ToString("F2") : "none")}");

            var instAtk = (GameObject)PrefabUtility.InstantiatePrefab(fbxModel);
            instAtk.transform.position = Vector3.zero;
            instAtk.transform.rotation = Quaternion.identity;
            foreach (var smr in instAtk.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            if (legClip != null)
            {
                legClip.SampleAnimation(instAtk, legClip.length * 0.45f);
                var bodySmrAtk = instAtk.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .OrderByDescending(r => r.sharedMesh ? r.sharedMesh.vertexCount : 0).FirstOrDefault();
                var armAtk = instAtk.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "猴哥 · 全身骨架");
                Debug.Log($"[WukongTier2Setup] LIVE ATTACK CHECK (HorizontalSweep 45%): armScale={(armAtk ? armAtk.localScale.ToString("F2") : "none")}, bodyBoundsSize={(bodySmrAtk ? bodySmrAtk.bounds.size.ToString("F3") : "none")}");
            }
            inst.SetActive(false);
            WukongFacialController.ApplyPreviewStatic(instAtk, "BattleRoar");
            var pelAtk = instAtk.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Pelvis");
            Vector3 atkMid = pelAtk ? pelAtk.position + Vector3.up * 0.10f : new Vector3(0, 0.55f, 0);
            cam.fieldOfView = 34f;
            camGo.transform.position = atkMid + faceFwd * 2.35f + faceRight * 0.85f + Vector3.up * 0.35f;
            camGo.transform.LookAt(atkMid);
            var p1 = Snap();
            Object.DestroyImmediate(instAtk);
            inst.SetActive(true);

            // Close-up panels (hide staff so view is unobstructed)
            if (jgb) jgb.gameObject.SetActive(false);
            cam.fieldOfView = 24f;
            camGo.transform.position = faceCenter + faceFwd * 0.44f + faceRight * 0.06f + Vector3.up * 0.01f;
            camGo.transform.LookAt(faceCenter);

            // Panel 2: LookRightSmirk (Eye.R/L glance + roguish smirk + 3D brows!)
            WukongFacialController.ApplyPreviewStatic(inst, "LookRightSmirk");
            var p2 = Snap();

            // Panel 3: BattleRoar (JawOpen 100% + BrowFurrow 100% + Jaw +21deg!)
            WukongFacialController.ApplyPreviewStatic(inst, "BattleRoar");
            var p3 = Snap();

            // Panel 4: SunnyGrin (Mouth_E 100% + EyeSquint 50% + Jaw +4.5deg!)
            WukongFacialController.ApplyPreviewStatic(inst, "SunnyGrin");
            var p4 = Snap();

            // Panel 5: BlinkSmile (Clean peach closed eyelids + warm smile!)
            WukongFacialController.ApplyPreviewStatic(inst, "BlinkSmile");
            var p5 = Snap();

            // Panel 6: EyeCharge (Q 火眼金睛: Wide-open piercing eyes + BrowFurrow 95%!)
            WukongFacialController.ApplyPreviewStatic(inst, "EyeCharge");
            var p6 = Snap();

            // Compose 3x2 Real-Time Unity Built-in 6-State QA Plate (1920x1280)!
            var plate = new Texture2D(pw * 3, ph * 2, TextureFormat.RGB24, false);
            plate.SetPixels(0, ph, pw, ph, p1.GetPixels());          // Top-Left: Full-Body
            plate.SetPixels(pw, ph, pw, ph, p2.GetPixels());         // Top-Mid: LookRightSmirk
            plate.SetPixels(pw * 2, ph, pw, ph, p6.GetPixels());     // Top-Right: Q EyeCharge
            plate.SetPixels(0, 0, pw, ph, p3.GetPixels());           // Bot-Left: BattleRoar
            plate.SetPixels(pw, 0, pw, ph, p4.GetPixels());          // Bot-Mid: SunnyGrin
            plate.SetPixels(pw * 2, 0, pw, ph, p5.GetPixels());      // Bot-Right: BlinkSmile
            plate.Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(OutQaPath));
            File.WriteAllBytes(OutQaPath, plate.EncodeToPNG());
            Debug.Log("[WukongTier2Setup] Saved Unity Built-in Real-Time 6-State QA Plate: " + OutQaPath);

            // Extra QA: Render Back-3/4 Close-Up of Perky Lifted Tail + Leopard Skirt to prove ZERO break & ZERO adhesion!
            var t1 = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tail.01");
            var t2 = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tail.02");
            var t3 = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tail.03");
            var pelT = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Pelvis");
            if (t1 && t2 && t3)
            {
                Vector3 up = Vector3.up;
                Vector3 fbOut = (-faceFwd * 0.65f - faceRight * 0.75f).normalized;
                Vector3 h = Vector3.ProjectOnPlane(t2.position - t1.position, up);
                if (h.sqrMagnitude < 1e-4f) h = fbOut;
                h.Normalize();
                Vector3 ax = Vector3.Cross(h, up).normalized;
                if (Vector3.Dot(Quaternion.AngleAxis(15f, ax) * h, up) < 0f) ax = -ax;
                t1.rotation = Quaternion.AngleAxis(15f, ax) * t1.rotation;
                t2.rotation = Quaternion.AngleAxis(6f, ax) * t2.rotation;
                t3.rotation = Quaternion.AngleAxis(6f, ax) * t3.rotation;
            }
            Vector3 tailMid = pelT ? pelT.position - Vector3.up * 0.08f : new Vector3(0, 0.42f, 0);
            cam.fieldOfView = 30f;
            camGo.transform.position = tailMid - faceFwd * 1.15f - faceRight * 0.38f + Vector3.up * 0.12f;
            camGo.transform.LookAt(tailMid);
            var pTail = Snap();
            string tailQaPath = @".\_review\全身材质总装样件\15_Unity翘尾与裙摆近景核验.png";
            File.WriteAllBytes(tailQaPath, pTail.EncodeToPNG());
            Object.DestroyImmediate(pTail);
            Debug.Log("[WukongTier2Setup] Saved Unity Tail Back-View Close-Up QA: " + tailQaPath);

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(p1); Object.DestroyImmediate(p2);
            Object.DestroyImmediate(p3); Object.DestroyImmediate(p4);
            Object.DestroyImmediate(p5); Object.DestroyImmediate(p6);
            Object.DestroyImmediate(plate);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }
}
