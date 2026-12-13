using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    [InitializeOnLoad]
    public static class VerifyNineHeavenStoneLion
    {
        const string FlagPath = "Temp/verify_stone_lion.flag";
        const string AssetDir = "Assets/_Game/Models/Realms/NineHeavenKit/StoneLion";
        const string OutDir = "./output/九重天实机验证/石狮子";

        static VerifyNineHeavenStoneLion()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(FlagPath))
                {
                    try { File.Delete(FlagPath); } catch { }
                    RunVerify();
                }
            };
        }

        [MenuItem("Zaomeng/NineHeaven/Verify Stone Lion PBR")]
        public static void RunVerify()
        {
            Directory.CreateDirectory(OutDir);

            string fbxPath = $"{AssetDir}/StoneLion_NineHeaven.fbx";
            string albPath = $"{AssetDir}/stone_lion_albedo.png";
            string nrmPath = $"{AssetDir}/stone_lion_normal.png";
            string msPath  = $"{AssetDir}/stone_lion_metallic_smoothness.png";
            string aoPath  = $"{AssetDir}/stone_lion_ao.png";
            string matPath = $"{AssetDir}/StoneLion_NineHeaven.mat";
            string prePath = $"{AssetDir}/StoneLion_NineHeaven.prefab";

            // 1. Configure exact Unity Built-in Render Pipeline texture importers
            ConfigureTex(albPath, TextureImporterType.Default, true);
            ConfigureTex(nrmPath, TextureImporterType.NormalMap, false);
            ConfigureTex(msPath,  TextureImporterType.Default, false);
            ConfigureTex(aoPath,  TextureImporterType.Default, false);

            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi != null)
            {
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.SaveAndReimport();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            var ms  = AssetDatabase.LoadAssetAtPath<Texture2D>(msPath);
            var ao  = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);

            // 2. Create / update Unity Built-in Standard Material
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = Shader.Find("Standard");
            mat.SetColor("_Color", new Color(1.0f, 1.0f, 1.0f, 1f));
            mat.SetTexture("_MainTex", alb);
            mat.SetTexture("_BumpMap", nrm);
            mat.SetFloat("_BumpScale", 0.92f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_GlossMapScale", 0.24f);
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_OcclusionStrength", 0.22f);
            EditorUtility.SetDirty(mat);

            // 3. Build clean Prefab with material assigned and BoxCollider
            var fbxObj = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxObj == null)
            {
                Debug.LogError("[VerifyStoneLion] Failed to load FBX: " + fbxPath);
                return;
            }

            var previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxObj, previewScene);
                inst.name = "StoneLion_NineHeaven";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;

                int totalTris = 0;
                Bounds totalBounds = new Bounds();
                bool hasBounds = false;
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        totalTris += mf.sharedMesh.triangles.Length / 3;
                    if (!hasBounds) { totalBounds = mr.bounds; hasBounds = true; }
                    else totalBounds.Encapsulate(mr.bounds);
                }

                // Ground bottom exactly at y=0
                if (hasBounds && Mathf.Abs(totalBounds.min.y) > 0.001f)
                {
                    inst.transform.position -= new Vector3(0f, totalBounds.min.y, 0f);
                    totalBounds.center -= new Vector3(0f, totalBounds.min.y, 0f);
                }

                // Save prefab
                PrefabUtility.SaveAsPrefabAsset(inst, prePath);
                AssetDatabase.SaveAssets();

                // Check facing: Blender -Y maps to Unity -Z or +Z depending on FBX export; check via renders!
                // Create weathered stone ground plinth beneath lion
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ground, previewScene);
                ground.transform.position = new Vector3(0f, -0.25f, 0f);
                ground.transform.localScale = new Vector3(12f, 0.5f, 12f);
                var gMat = new Material(Shader.Find("Standard"));
                gMat.color = new Color(0.46f, 0.44f, 0.41f);
                gMat.SetFloat("_Glossiness", 0.14f);
                ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;

                // Nine Heavens bright mountain daylight + cool sky ambient (calibrated for Unity Built-in Standard)
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.68f, 0.73f, 0.80f);
                RenderSettings.ambientEquatorColor = new Color(0.56f, 0.56f, 0.55f);
                RenderSettings.ambientGroundColor = new Color(0.38f, 0.36f, 0.34f);

                var sunGo = new GameObject("SunLight");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sunGo, previewScene);
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.0f, 0.95f, 0.87f);
                sun.intensity = 1.65f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.72f;
                sun.transform.rotation = Quaternion.Euler(44f, 38f, 0f);

                var fillGo = new GameObject("SkyFill");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fillGo, previewScene);
                var fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(0.76f, 0.84f, 0.95f);
                fill.intensity = 0.55f;
                fill.shadows = LightShadows.None;
                fill.transform.rotation = Quaternion.Euler(28f, -135f, 0f);

                var rimGo = new GameObject("BackRim");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rimGo, previewScene);
                var rim = rimGo.AddComponent<Light>();
                rim.type = LightType.Directional;
                rim.color = new Color(0.92f, 0.94f, 0.98f);
                rim.intensity = 0.45f;
                rim.shadows = LightShadows.None;
                rim.transform.rotation = Quaternion.Euler(22f, 165f, 0f);

                // Offscreen Camera
                var camGo = new GameObject("PreviewCam");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, previewScene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = previewScene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.66f, 0.70f, 0.75f, 1f);
                cam.fieldOfView = 34f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 100f;
                cam.allowHDR = true;

                Vector3 center = new Vector3(0f, totalBounds.size.y * 0.48f, 0f);
                float dist = 3.35f;

                RenderView(cam, center + new Vector3(0f, 0.12f, dist), center, Path.Combine(OutDir, "01_unity_front.png"));
                RenderView(cam, center + new Vector3(dist * 0.72f, 0.36f, dist * 0.72f), center, Path.Combine(OutDir, "02_unity_34.png"));
                RenderView(cam, center + new Vector3(-dist, 0.12f, 0f), center, Path.Combine(OutDir, "03_unity_side.png"));
                RenderView(cam, center + new Vector3(0f, 0.12f, -dist), center, Path.Combine(OutDir, "04_unity_back.png"));

                // Paired gateway view (left + mirrored right lion flanking mountain steps)
                var inst2 = (GameObject)PrefabUtility.InstantiatePrefab(fbxObj, previewScene);
                inst2.transform.rotation = inst.transform.rotation;
                foreach (var mr in inst2.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
                inst.transform.position = new Vector3(-1.35f, inst.transform.position.y, 0f);
                inst2.transform.position = new Vector3(1.35f, inst.transform.position.y, 0f);
                inst2.transform.localScale = new Vector3(-1f, 1f, 1f);
                RenderView(cam, new Vector3(0f, 1.45f, 5.4f), new Vector3(0f, 0.72f, 0f), Path.Combine(OutDir, "05_unity_pair_gate.png"));

                string report =
                    $"FBX: {fbxPath}\n" +
                    $"Triangles: {totalTris}\n" +
                    $"Bounds Size (m): {totalBounds.size.x:F3} x {totalBounds.size.y:F3} x {totalBounds.size.z:F3}\n" +
                    $"Material: {matPath} (Shader={mat.shader.name})\n" +
                    $"Textures: Albedo={(alb != null ? alb.width + "x" + alb.height : "MISSING")}, " +
                    $"Normal={(nrm != null ? nrm.width + "x" + nrm.height : "MISSING")}, " +
                    $"MS={(ms != null ? ms.width + "x" + ms.height : "MISSING")}, " +
                    $"AO={(ao != null ? ao.width + "x" + ao.height : "MISSING")}\n" +
                    $"Prefab: {prePath}\n";
                File.WriteAllText(Path.Combine(OutDir, "_report.txt"), report);
                Debug.Log("[VerifyStoneLion] DONE\n" + report);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        static void ConfigureTex(string path, TextureImporterType type, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        static void RenderView(Camera cam, Vector3 pos, Vector3 target, string outPath)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(target);
            var rt = new RenderTexture(960, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 960), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);

            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
