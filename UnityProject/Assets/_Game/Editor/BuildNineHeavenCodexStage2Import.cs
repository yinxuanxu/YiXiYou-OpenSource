using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    internal static class BuildNineHeavenCodexStage2Import
    {
        internal const string Pack = "Assets/_Game/Models/Realms/NineHeavenKit/CodexHardSurfacePack";
        [Serializable] internal sealed class Entry
        {
            public string id;
            public string[] material_slots;
            public float[] dimensions_width_depth_height_m;
        }
        [Serializable] internal sealed class Manifest { public Entry[] assets; public string[] materials; }

        internal static Dictionary<string, GameObject> Run()
        {
            var data = JsonUtility.FromJson<Manifest>(AssetDatabase.LoadAssetAtPath<TextAsset>(Pack+"/ImportManifest.json").text);
            if (data.assets.Length != 10 || data.assets.Any(e => e.id.Contains("GoldenHuabiao")))
                throw new InvalidOperationException("Unexpected landmark manifest.");
            foreach (string folder in new[] { "Materials", "Prefabs", "SceneMeshes" })
                if (!AssetDatabase.IsValidFolder(Pack+"/"+folder)) AssetDatabase.CreateFolder(Pack,folder);
            var materials = data.materials.ToDictionary(slot => slot, MaterialFor);
            var result = new Dictionary<string, GameObject>();
            foreach (Entry asset in data.assets)
            {
                string model = $"{Pack}/assets/{asset.id}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(model);
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.importNormals = ModelImporterNormals.Import;
                importer.isReadable = true;
                importer.useFileScale = true;
                importer.SaveAndReimport();

                var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model));
                root.name = asset.id;
                var found = new HashSet<string>();
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string name = slots[i].name;
                        if (!materials.TryGetValue(name,out var material))
                            throw new InvalidOperationException($"{asset.id} material {name}");
                        slots[i] = material;
                        found.Add(name);
                    }
                    renderer.sharedMaterials = slots;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
                if (!found.SetEquals(asset.material_slots))
                    throw new InvalidOperationException($"{asset.id} material slots do not match B.");
                var size = BoundsOf(root).size;
                var a = asset.dimensions_width_depth_height_m;
                if (Vector3.Distance(size,new Vector3(a[0],a[2],a[1])) > .04f)
                    throw new InvalidOperationException($"{asset.id} FBX bounds {size:F3}m differ from B.");
                result.Add(asset.id,PrefabUtility.SaveAsPrefabAsset(root,$"{Pack}/Prefabs/{asset.id}.prefab"));
                UnityEngine.Object.DestroyImmediate(root);
                Debug.Log($"[Stage2 Import] {asset.id} {size:F3}m and {found.Count} slots");
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        internal static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            Bounds result = renderers[0].bounds;
            foreach (var renderer in renderers) result.Encapsulate(renderer.bounds);
            return result;
        }

        static Material MaterialFor(string slot)
        {
            string path = $"{Pack}/Materials/{slot}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material,path);
            }
            material.color = Color.white;
            material.enableInstancing = true;
            material.SetTexture("_MainTex", Read("albedo", true));
            material.SetTexture("_BumpMap", Read("normal", false, true));
            material.SetTexture("_OcclusionMap", Read("ao",false));
            material.SetTexture("_MetallicGlossMap", Read("metallic_smoothness",false));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.SetFloat("_GlossMapScale",slot.EndsWith("Core",StringComparison.Ordinal) ? .42f : .29f);
            material.SetFloat("_BumpScale",1);
            material.SetFloat("_OcclusionStrength",.28f);

            switch (slot)
            {
                case "CDX_WarmCore":
                    Emission(new Color(1,.66f,.33f)*.72f);
                    break;
                case "CDX_IceCore":
                    Emission(new Color(.65f,.85f,1)*.58f);
                    break;
                case "CDX_Lava":
                    Emission(new Color(1,.33f,.11f)*.56f);
                    break;
            }
            EditorUtility.SetDirty(material);
            return material;

            void Emission(Color color)
            {
                material.SetTexture("_EmissionMap",material.mainTexture);
                material.SetColor("_EmissionColor",color);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            Texture2D Read(string suffix,bool srgb,bool normal=false)
            {
                string image = $"{Pack}/textures/{slot}_{suffix}.png";
                var importer = AssetImporter.GetAtPath(image) as TextureImporter;
                if (!importer) throw new InvalidOperationException(image);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != type || importer.sRGBTexture != srgb || importer.anisoLevel != 8)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = srgb;
                    importer.anisoLevel = 8;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(image);
            }
        }
    }
}
