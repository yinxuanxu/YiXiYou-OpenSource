using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier1Review
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string Root = Kit + "/Tier1";
        static readonly Dictionary<int, GameObject> Parts = new Dictionary<int, GameObject>();

        [MenuItem("Zaomeng/NineHeaven/Build Tier 1 Realism Candidate")]
        public static void Run()
        {
            Parts.Clear();
            foreach (var fbx in Directory.GetFiles(Root, "*.fbx", SearchOption.AllDirectories))
            {
                var path = fbx.Replace('\\', '/');
                var stem = Path.GetFileNameWithoutExtension(path);
                Parts[int.Parse(stem.Substring(3, 2))] = ImportPart(path);
            }
            Parts[2] = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "/StoneLion/StoneLion_NineHeaven.prefab");
            BuildCandidate();
        }

        internal static GameObject ImportPart(string path)
        {
            var stem = Path.GetFileNameWithoutExtension(path);
            var directory = Path.GetDirectoryName(path).Replace('\\', '/');
            var modelImport = (ModelImporter)AssetImporter.GetAtPath(path);
            modelImport.importTangents = ModelImporterTangents.CalculateMikk;
            modelImport.importNormals = ModelImporterNormals.Import;
            modelImport.materialImportMode = ModelImporterMaterialImportMode.None;
            modelImport.SaveAndReimport();
            var albedo = Texture(directory + "/" + stem + "_albedo.png", true);
            var normal = Texture(directory + "/" + stem + "_normal.png", false, true);
            var packed = Texture(directory + "/" + stem + "_metallic_smoothness.png", false);
            var ao = Texture(directory + "/" + stem + "_ao.png", false);
            string materialPath = directory + "/" + stem + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            mat.mainTexture = albedo;
            mat.SetTexture("_BumpMap", normal);
            mat.SetTexture("_MetallicGlossMap", packed);
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_BumpScale", .96f);
            mat.SetFloat("_GlossMapScale", .27f);
            mat.SetFloat("_OcclusionStrength", .25f);
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_METALLICGLOSSMAP");
            EditorUtility.SetDirty(mat);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), preview);
                foreach (var r in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = mat;
                    r.sharedMaterials = slots;
                }
                return
                    PrefabUtility.SaveAsPrefabAsset(instance, directory + "/" + stem + ".prefab");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static Texture2D Texture(string path, bool srgb, bool normal = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) throw new FileNotFoundException(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t.width != 2048 || t.height != 2048) throw new InvalidOperationException(path);
            return t;
        }

        static GameObject Place(int id, Vector3 position, Vector3 dimensions, float yaw = 0)
        {
            var o = (GameObject)PrefabUtility.InstantiatePrefab(Parts[id]);
            var renderers = o.GetComponentsInChildren<Renderer>();
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var scale = Vector3.one;
            for (int i = 0; i < 3; i++)
                if (dimensions[i] > 0) scale[i] = dimensions[i] / b.size[i];
            o.transform.localScale = scale;
            o.transform.rotation = Quaternion.Euler(0, yaw, 0);
            o.transform.position = position - o.transform.rotation * Vector3.Scale(scale, new Vector3(b.center.x,b.min.y,b.center.z));
            if (id == 3 || id == 5 || id == 9)
                foreach(var mesh in o.GetComponentsInChildren<MeshFilter>())
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh.sharedMesh;
            return o;
        }

        static void BuildCandidate()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const float rise = .14f;
            for (int i = 0; i < 50; i++)
            {
                float y = Mathf.Clamp(i - 13, 0, 14) * rise;
                float z = i * .52f;
                var stair = i > 13 && i <= 27;
                for (int side = -1; side <= 1; side += 2)
                    Place(stair ? 11 : 12, new Vector3(side*1.4f,y-(stair ? .60f : .22f),z),
                        new Vector3(2.8f,stair ? .60f : .22f,.525f), side < 0 ? 0 : 180);
                var floor = new GameObject("Walking surface");
                floor.transform.position = new Vector3(0,y-.20f,z);
                floor.AddComponent<BoxCollider>().size = new Vector3(5.6f,.4f,.522f);
            }
            Place(5,new Vector3(0,-.9f,2.4f),new Vector3(10,7,4));
            Place(3,new Vector3(0,1.96f,16.8f),new Vector3(7.8f,6.2f,0));
            Place(9,new Vector3(0,1.96f,23.2f),new Vector3(7f,5.4f,0));
            Place(4,new Vector3(-7,-.22f,5),new Vector3(5.7f,0,0),25);
            for(int j=0;j<6;j++)
            for(int i=0;i<6;i++)
            {
                var center=new Vector3(-3.14f-i*.91f,-.22f,3.18f+j*.73f);
                Place(12,center,new Vector3(.92f,.22f,.74f),(i+j)%2*180);
            }
            var sideCourt=new GameObject("Pavilion court walking surface");
            sideCourt.transform.position=new Vector3(-5.4f,-.20f,5);
            sideCourt.AddComponent<BoxCollider>().size=new Vector3(5.3f,.4f,4.4f);
            for (int i=0; i<7; i++)
            {
                float z=2+i*3.6f;
                float deck=Mathf.Clamp((z/.52f)-13,0,14)*rise;
                Place(6,new Vector3(-4.5f,deck-4.3f,z),new Vector3(5,6.1f,6),i*19);
                Place(6,new Vector3(3.9f,deck-5.8f,z),new Vector3(5,4.7f,5.6f),180+i*17);
                if (i % 2 == 0) Place(7,new Vector3(-5,deck+.40f,z),new Vector3(4,4.7f,4),i*33);
                Place(8,new Vector3(-3.5f,deck,z),new Vector3(0,1.4f,0),i*23);
            }
            for (int i=2;i<45;i++)
            {
                float y=Mathf.Clamp(i-13,0,14)*rise;
                Place(12,new Vector3(2.94f,y-.46f,i*.52f),new Vector3(.54f,.46f,.53f));
            }
            for (int i=0;i<11;i++)
            {
                float z=2+i*2.01f;
                float y=Mathf.Clamp((z/.52f)-13,0,14)*rise;
                y-=.04f;
                var rail=Place(10,new Vector3(2.92f,y-.03f,z),Vector3.zero,90);
                if (z > 7 && z < 14) rail.transform.Rotate(Vector3.right, -15, Space.World);
            }
            Place(2,new Vector3(-3.55f,0,5.9f),Vector3.zero);
            Place(2,new Vector3(3.55f,0,5.9f),Vector3.zero,24);
            for (int i=0;i<14;i++)
                Place(6,new Vector3(17+i*4.8f,-15+(i%3)*3,13+(i%4)*16),
                    new Vector3(8+i%4*3,16+i%5*5,9+i%3*3),i*47);
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.70f,.77f,.88f);
            RenderSettings.ambientEquatorColor=new Color(.52f,.52f,.54f);
            RenderSettings.ambientGroundColor=new Color(.26f,.24f,.23f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.77f,.80f,.84f);RenderSettings.fogDensity=.018f;
            var light=new GameObject("Warm mountain sunlight").AddComponent<Light>();
            light.type=LightType.Directional;light.color=new Color(1f,.91f,.78f);light.intensity=1.45f;
            light.shadows=LightShadows.Soft;light.transform.rotation=Quaternion.Euler(32,-34,0);
            RenderSettings.sun=light;
            var fill=new GameObject("Cool sky bounce").AddComponent<Light>();
            fill.type=LightType.Directional;fill.color=new Color(.73f,.82f,.96f);fill.intensity=.42f;
            fill.transform.rotation=Quaternion.Euler(27,147,0);
            var cloudShader = Shader.Find("Zaomeng/NineHeaven/Tier1 Cloud Sea");
            if (cloudShader)
            {
                string path = Root + "/CloudSea.mat";
                var cloud = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!cloud)
                {
                    cloud = new Material(cloudShader);
                    AssetDatabase.CreateAsset(cloud,path);
                }
                for (int i=0;i<5;i++)
                {
                    var layer=GameObject.CreatePrimitive(PrimitiveType.Plane);
                    layer.name="Cloud sea layer";
                    UnityEngine.Object.DestroyImmediate(layer.GetComponent<Collider>());
                    layer.transform.position=new Vector3(10,-1.8f-i*1.35f,22);
                    layer.transform.localScale=new Vector3(26,1,26);
                    layer.GetComponent<Renderer>().sharedMaterial=cloud;
                }
            }
            var camera=new GameObject("Route review camera").AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=RenderSettings.fogColor;
            camera.fieldOfView=57;camera.farClipPlane=180;camera.transform.position=new Vector3(-1.7f,1.8f,4.0f);
            camera.transform.LookAt(new Vector3(.65f,2.8f,16));
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene,Root+"/Tier1_RealismCandidate.unity");
            var report=Path.GetFullPath("../output/九重天写实概念/第一重实机收口");
            Directory.CreateDirectory(report);
            Capture(camera,report,"00_洞口",new Vector3(.2f,1.60f,.15f),new Vector3(.1f,1.67f,4.8f));
            Capture(camera,report,"01_入山",new Vector3(-.7f,1.73f,4.8f),new Vector3(.8f,3.1f,16));
            Capture(camera,report,"02_栏阶",new Vector3(1.56f,2.02f,7),new Vector3(2.7f,2.2f,12));
            Capture(camera,report,"03_回望",new Vector3(.45f,3.7f,20.6f),new Vector3(-1f,1.6f,5));
            Physics.SyncTransforms();
            var probe=new GameObject("Traversal probe");
            probe.transform.position=new Vector3(0,.92f,.15f);
            var cc=probe.AddComponent<CharacterController>();
            cc.height=1.75f;cc.radius=.26f;cc.stepOffset=.26f;
            Physics.SyncTransforms();
            for(int i=0;i<620;i++) cc.Move(new Vector3(0,-.027f,.04f));
            var turn=probe.transform.position;
            for(int i=0;i<620;i++) cc.Move(new Vector3(0,-.027f,-.04f));
            var back=probe.transform.position;
            bool pass=turn.z>24.7f && Mathf.Abs(back.z-.15f)<.11f && back.y>.78f;
            File.WriteAllText(Path.Combine(report,"往返验收.txt"),$"Forward {turn}\nReturn {back}\nNo jump pass = {pass}\n");
            UnityEngine.Object.DestroyImmediate(probe);
            if(!pass) throw new InvalidOperationException("Tier 1 candidate traversal failed");
        }

        internal static void Capture(Camera camera,string folder,string name,Vector3 pos,Vector3 target)
        {
            camera.transform.position=pos;camera.transform.LookAt(target);
            var rt=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            var rgb=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                rgb.ReadPixels(new Rect(0,0,1600,900),0,0);rgb.Apply();
                File.WriteAllBytes(Path.Combine(folder,name+".png"),rgb.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(rgb);
            }
        }
    }
}







