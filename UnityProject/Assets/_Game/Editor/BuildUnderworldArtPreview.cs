using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    public static class BuildUnderworldArtPreview
    {
        const string Folder = "Assets/_Game/Generated/UnderworldArtPreview";
        const string Whitebox = "Assets/_Game/Scenes/Underworld_Whitebox.unity";
        const string Preview = "Assets/_Game/Scenes/Underworld_ArtPreview.unity";
        const string Campaign = "Assets/_Game/Scenes/Underworld_Travel.unity";

        [Serializable] sealed class Part { public float[] color; public int[] indices; }
        [Serializable] sealed class Model { public float[] vertices, normals; public Part[] groups; }

        public static void Build() => BuildScene(false);

        public static void BuildFull() => BuildScene(true);

        static void BuildScene(bool full)
        {
            var scene = full ? BuildUnderworldPreview.Prepare(true) : EditorSceneManager.OpenScene(Whitebox);
            var controls = UnityEngine.Object.FindObjectOfType<UnderworldPreview>();
            if (!controls) throw new InvalidOperationException("Ground route preview is missing.");
            var character = controls.player.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.name == "MonkeyMesh");
            if (!character || !AssetDatabase.GetAssetPath(character.sharedMesh).EndsWith("/MonkeyFinal3.fbx"))
                throw new InvalidOperationException("正式猴哥未找到。");
            var sourceRoot = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/九重天与地府_方案评审/地府资产品质样板/UnityExport"));
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var shader = Shader.Find("Zaomeng/Underworld Preview Surface");
            if (!shader || !shader.isSupported && !Application.isBatchMode)
                throw new InvalidOperationException("Underworld preview surface is missing or unsupported.");

            var stair = LoadModel(sourceRoot, "DF-02", shader, out Material[] stone);
            var cliff = LoadModel(sourceRoot, "DF-05", shader, out Material[] rock);
            var lamp = LoadModel(sourceRoot, "DF-08", shader, out Material[] metal);
            var root = new GameObject("地府 · 底层美术样板").transform;
            root.SetParent(controls.transform);
            for (int i = 1; i <= 16; i++)
            {
                var step = controls.transform.Find("第一跑 " + i);
                if (!step) throw new InvalidOperationException("第一跑既有白盒走面缺少第 " + i + " 级。");
                step.GetComponent<MeshRenderer>().enabled = false;
            }
            Place(root, "崖壁石阶 A", stair, stone, new Vector3(-6f, -8f, -59f), 90f);
            Place(root, "崖壁石阶 B", stair, stone, new Vector3(-2.64f, -6.4f, -59f), 90f);

            var firstLamp = controls.lanterns[0].transform;
            foreach (var visual in firstLamp.GetComponentsInChildren<MeshRenderer>())
                visual.enabled = false;
            var lampShell = Place(root, "铜环冥灯", lamp, metal, firstLamp.position, 180f);
            int glassSlot = Array.FindIndex(metal, m => m.GetFloat("_LampGlass") > .5f);
            if (glassSlot < 0) throw new InvalidOperationException("冥灯材质未包含独立灯罩。");
            var lampLight = controls.lanternLights[0];
            lampLight.transform.position = firstLamp.position + Vector3.up * .90f;
            lampLight.intensity = .92f;
            lampShell.gameObject.AddComponent<UnderworldLanternGlow>().Bind(lampLight, lampShell, glassSlot);

            Place(root, "低段洞壁", cliff, rock, new Vector3(-6f, -8.28f, -62f), 0f);
            Place(root, "登阶后侧石壁", cliff, rock, new Vector3(-2.06f, -6.85f, -62.38f), -8f);
            Place(root, "折返台背崖", cliff, rock, new Vector3(3.26f, -5.56f, -62.06f), 172f);
            Place(root, "登阶外侧背岩", cliff, rock, new Vector3(-4.3f, -9.03f, -55.47f), 164f);

            if (full)
            {
                var kits = new Dictionary<string, (Mesh mesh, Material[] materials)> {
                    ["DF-02"] = (stair, stone), ["DF-05"] = (cliff, rock), ["DF-08"] = (lamp, metal)
                };
                foreach (int n in new[] { 1, 3, 4, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16 })
                {
                    string code = "DF-" + n.ToString("00");
                    var mesh = LoadModel(sourceRoot, code, shader, out Material[] materials);
                    kits.Add(code, (mesh, materials));
                }
                DressFullRoute(controls, root, kits, glassSlot, shader);
                UnderworldBatBuilder.Place(root, controls.player.transform);
            }

            if (controls.playerCamera)
            {
                controls.playerCamera.yaw = 83f;
                controls.playerCamera.distance = 4.65f;
            }
            AssetDatabase.SaveAssets();
            string output = full ? Campaign : Preview;
            if (!EditorSceneManager.SaveScene(scene, output, true))
                throw new InvalidOperationException("Failed to save Underworld art preview.");
            if (full)
            {
                var scenes = EditorBuildSettings.scenes.Where(s => s.path != Campaign).ToList();
                scenes.Insert(0, new EditorBuildSettingsScene(Campaign, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Debug.Log("UNDERWORLD ART READY: " + output);
        }

        static void DressFullRoute(UnderworldPreview controls, Transform root,
            Dictionary<string, (Mesh mesh, Material[] materials)> kits, int glassSlot, Shader shader)
        {
            Transform sceneRoot = controls.transform;
            MeshRenderer Model(string code, string name, Vector3 pos, float yaw = 0, Vector3? scale = null)
            {
                var kit = kits[code];
                var result = Place(root, name, kit.mesh, kit.materials, pos, yaw);
                if (scale.HasValue) result.transform.localScale = scale.Value;
                return result;
            }
            Transform Old(string name) => sceneRoot.Find(name);
            void Hide(string name)
            {
                var placeholder = Old(name);
                if (placeholder && placeholder.TryGetComponent(out MeshRenderer renderer)) renderer.enabled = false;
            }
            void TileDeck(string placeholder, string kit, float tileWidth, float tileLength, int across, int along)
            {
                var item = Old(placeholder);
                Vector3 size = item.localScale;
                Vector3 cell = new Vector3(size.x/across, 0, size.z/along);
                Vector3 from = item.position + new Vector3(-size.x/2, size.y/2, -size.z/2);
                Hide(placeholder);
                for (int x = 0; x < across; x++)
                    for (int z = 0; z < along; z++)
                        Model(kit, placeholder + " · 石面",
                            from + new Vector3((x+.5f)*cell.x,0,z*cell.z),
                            0, new Vector3(cell.x/tileWidth,1,cell.z/tileLength));
            }

            for (int i = 1; i <= 16; i++) Hide("第二跑 " + i);
            for (int i = 1; i <= 8; i++) Hide("出冥短阶 " + i);
            Model("DF-02","第二跑石阶 A",new Vector3(.72f,-4.8f,-55),270);
            Model("DF-02","第二跑石阶 B",new Vector3(-2.64f,-3.2f,-55),270);
            Model("DF-02","出冥短阶",new Vector3(-7.8f,-1.6f,-49));
            TileDeck("殿外与灯座平台","DF-01",3.2f,4,2,1);
            TileDeck("第一折返台","DF-03",4,3.2f,1,2);
            TileDeck("第二折返台","DF-03",4,3.2f,1,2);
            TileDeck("洞口外侧走道","DF-01",3.2f,4,1,2);
            TileDeck("露天转向接台","DF-01",3.2f,4,3,1);
            TileDeck("第一重入口接缝","DF-12",3.2f,6,1,4);

            // Preserve every main-route collider. Open only the branch-facing rail span.
            var barrier = Old("第二跑上方外沿");
            UnityEngine.Object.DestroyImmediate(barrier.gameObject);
            Solid(root,"栈道入口左石栏",new Vector3(1.46f,-4.34f,-53.4f),new Vector3(1.47f,.92f,.24f));
            Solid(root,"栈道入口右石栏",new Vector3(4.16f,-4.34f,-53.4f),new Vector3(.68f,.92f,.24f));
            Model("DF-04","栈道入口左栏",new Vector3(1.46f,-4.80f,-53.4f),0,new Vector3(.73f,.91f,.72f));
            Model("DF-04","栈道入口右栏",new Vector3(4.16f,-4.80f,-53.4f),0,new Vector3(.34f,.91f,.72f));

            foreach (Transform item in sceneRoot.Cast<Transform>().ToArray())
            {
                if (!item.name.EndsWith("栏") && !item.name.EndsWith("外沿") && item.name != "低处水岸")
                    continue;
                if (!item.TryGetComponent(out BoxCollider bounds)) continue;
                item.GetComponent<MeshRenderer>().enabled = false;
                Vector3 worldSize = Vector3.Scale(bounds.size,item.localScale);
                int segments = Mathf.CeilToInt(worldSize.z / 2f);
                float step = worldSize.z / segments;
                for (int i = 0; i < segments; i++)
                {
                    Vector3 center = item.position - Vector3.up*.46f +
                        item.forward * ((i+.5f)*step-worldSize.z*.5f);
                    var railing = Model("DF-04",item.name + " · 栏板",center,0,
                        new Vector3(step/2f,.91f,.72f));
                    railing.transform.rotation = Quaternion.LookRotation(-item.right, item.up);
                }
            }

            // Lamp assemblies keep their independent strike colliders and stationary light sources.
            Transform middleLamp = controls.lanterns[1].transform;
            foreach (var renderer in middleLamp.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = false;
            var middleShell = Model("DF-08","中层铜环冥灯",middleLamp.position,180);
            var middleLight = controls.lanternLights[1];
            middleLight.transform.position = middleLamp.position + Vector3.up*.90f;
            middleShell.gameObject.AddComponent<UnderworldLanternGlow>().Bind(middleLight, middleShell, glassSlot);
            foreach (string name in new[] { "始发照明", "第一跑照明", "第二跑照明", "高处照明" })
            {
                var post = Old(name);
                foreach (var renderer in post.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = false;
                var luminaire = Model("DF-07",name + " · 吊灯",post.position, name == "第二跑照明" ? 180 : 0, Vector3.one*.84f);
                var light = post.GetComponentInChildren<Light>();
                light.transform.position = luminaire.bounds.center + Vector3.up*.47f;
                light.intensity = 1.33f;
            }

            Hide("转轮殿残台占位");
            foreach (Transform item in sceneRoot)
                if (item.name == "残殿立柱") item.GetComponent<MeshRenderer>().enabled = false;
            Model("DF-09","转轮殿残构",new Vector3(-11.5f,-7.93f,-64.9f),180,new Vector3(1.10f,1.04f,1.03f));
            Model("DF-10","断裂转轮",new Vector3(-9.3f,-8.6f,-62.8f),37,new Vector3(.83f,.83f,.83f));
            Model("DF-15","冥河岸石",new Vector3(-10.6f,-8.94f,-55.5f),31,Vector3.one*1.45f);
            Model("DF-15","残殿落岩",new Vector3(-12.8f,-8.62f,-62.4f),167,new Vector3(1.67f,1.9f,1.2f));
            Model("DF-15","第二岸石",new Vector3(-2.2f,-8.98f,-56.6f),267,Vector3.one*1.65f);

            var shell = PreviewMaterial("Cave", shader, new[] { .112f, .129f, .147f });
            foreach (string name in new[] { "地底背岩","地底西崖","地底东崖","地底岩顶","上行窟封岩",
                "出口岩唇","裂隙左壁","裂隙右壁" })
                Old(name).GetComponent<MeshRenderer>().sharedMaterial = shell;
            for (int i = 0; i < 6; i++)
                Model("DF-05","南侧岩层 " + i,new Vector3(-14.8f+3.9f*i,-6.7f,-65.8f), i%2==0 ? 0 : 180,
                    new Vector3(1.30f,1.87f,.92f));
            for (int i = 0; i < 4; i++)
            {
                Model("DF-05","东侧断层 " + i,new Vector3(6.18f,-7.2f,-63.2f+i*4.1f),90+13*i,
                    new Vector3(1.25f,2.37f,.83f));
                Model("DF-05","西侧断层 " + i,new Vector3(-14.7f,-7.15f,-63.25f+i*4f),268-11*i,
                    new Vector3(1.28f,2.43f,.88f));
                Model("DF-06","洞顶石脊 " + i,new Vector3(-12.3f+i*5.4f,3.24f,-58f+(i%2)*3.7f),
                    21+i*17,new Vector3(1.33f,1.61f,1.37f));
            }
            Model("DF-06","上层转弯岩脊",new Vector3(-7.1f,3.3f,-49.4f),65,Vector3.one*1.13f);
            Model("DF-11","出冥岩口",new Vector3(-8.53f,-.10f,-46.1f),0,new Vector3(1.19f,.81f,.74f));
            MakeExitShelf(root, shader);
            Model("DF-15","地面露头岩",new Vector3(-11.7f,-.13f,-36.8f),71f,Vector3.one*2.35f);
            Model("DF-15","地面风化碎岩",new Vector3(4.13f,-.17f,-37.4f),221f,Vector3.one*1.7f);
            Model("DF-15","接台山脚岩",new Vector3(-3.08f,-.14f,-30.4f),184f,Vector3.one*2f);
            Model("DF-16","地面裂石植被",new Vector3(-9.68f,.047f,-39.3f),38);
            Model("DF-16","第一重接台草根",new Vector3(1.80f,.052f,-35.76f),148,Vector3.one*1.16f);
            Model("DF-16","陆地边草",new Vector3(-11.6f,-.09f,-37.1f),73,Vector3.one*1.64f);
            Model("DF-16","出口岩下枯根",new Vector3(-4.55f,-.14f,-42.62f),28,Vector3.one*1.4f);
            Model("DF-16","云阶左坡碎草",new Vector3(-4.7f,-.11f,-33.1f),222,Vector3.one*1.30f);

            Vector3 bridge = new Vector3(3.05f,-4.80f,-53.46f);
            Model("DF-13","中层旧栈道",bridge,0,new Vector3(1.03f,1f,.86f));
            Solid(root,"栈道承重",new Vector3(3.05f,-4.93f,-51.88f),new Vector3(1.67f,.26f,3.31f));
            Solid(root,"栈道右栏",new Vector3(3.88f,-4.35f,-51.91f),new Vector3(.14f,.91f,3.2f));
            Solid(root,"栈道左栏",new Vector3(2.22f,-4.35f,-51.91f),new Vector3(.125f,.91f,3.2f));
            Model("DF-04","栈道左栏石墩",new Vector3(2.24f,-4.80f,-51.55f),90,new Vector3(1.37f,.78f,.62f));
            Model("DF-14","转轮殿残录壁龛",new Vector3(3.10f,-4.81f,-50.06f),0,Vector3.one*.58f);
            Solid(root,"栈道尽头拦挡",new Vector3(3.05f,-4.35f,-50.28f),new Vector3(1.72f,.91f,.16f));
            controls.branchReward = Marker(root,"转轮殿残录",new Vector3(3.18f,-3.83f,-50.68f));
            var seal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seal.name = "石龛残录";
            seal.transform.SetParent(controls.branchReward,false);
            seal.transform.localScale = new Vector3(.27f,.18f,.12f);
            seal.transform.localRotation = Quaternion.Euler(6,14,-12);
            UnityEngine.Object.DestroyImmediate(seal.GetComponent<Collider>());
            seal.GetComponent<Renderer>().sharedMaterial = PreviewMaterial("Inscription", shader, new[] { .36f,.31f,.22f });
            var reveal = Marker(root,"栈道显露冷白照明",new Vector3(3.15f,-3.11f,-51.08f)).gameObject.AddComponent<Light>();
            reveal.type = LightType.Point;
            reveal.color = new Color(.82f,.9f,1f);
            reveal.range = 5.4f;
            reveal.intensity = 1.55f;
            reveal.enabled = false;
            controls.branchLight = reveal;
            controls.upperPoint = Marker(root,"上层重生落脚",new Vector3(-7.80f,-1.52f,-52.1f));

            var water = Old("黑水面").GetComponent<MeshRenderer>();
            var waterShader = Shader.Find("Zaomeng/Underworld Water");
            if (!waterShader) throw new InvalidOperationException("River water shader is missing.");
            var waterPath = Folder + "/UnderworldWater.mat";
            var waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
            if (!waterMaterial)
            {
                waterMaterial = new Material(waterShader);
                AssetDatabase.CreateAsset(waterMaterial, waterPath);
            }
            water.sharedMaterial = waterMaterial;
        }

        static void MakeExitShelf(Transform root, Shader shader)
        {
            var rim = new Vector2[] {
                new Vector2(-13.1f,-40.62f), new Vector2(-10.28f,-43.76f), new Vector2(-4.04f,-43.70f),
                new Vector2(.48f,-42.45f), new Vector2(4.98f,-40.03f), new Vector2(6.35f,-37.10f),
                new Vector2(4.77f,-33.58f), new Vector2(2.35f,-29.02f), new Vector2(.90f,-26.4f),
                new Vector2(-1.85f,-26.92f), new Vector2(-4.70f,-30.23f), new Vector2(-8.68f,-31.06f),
                new Vector2(-12.10f,-33.8f), new Vector2(-14.31f,-36.14f)
            };
            var vertices = new List<Vector3> { new Vector3(-4.15f,-.13f,-37.53f) };
            for (int layer = 0; layer < 3; layer++)
            {
                for (int i = 0; i < rim.Length; i++)
                {
                    Vector2 v = Vector2.Lerp(rim[i], new Vector2(-4.15f,-37.53f), layer*.10f);
                    float height = layer == 0 ? -.12f - (i%3)*.029f : -layer*1.4f + (i%4)*.19f;
                    vertices.Add(new Vector3(v.x,height,v.y));
                }
            }
            var top = new List<int>();
            var sides = new List<int>();
            for (int i = 0; i < rim.Length; i++)
            {
                int a = 1+i, b = 1+(i+1)%rim.Length;
                top.AddRange(new[] { 0,b,a });
                for (int layer = 0; layer < 2; layer++)
                {
                    int offset = layer*rim.Length;
                    int lower = offset+rim.Length;
                    sides.AddRange(new[] { a+offset,b+offset,b+lower,a+offset,b+lower,a+lower });
                }
            }
            string path = Folder + "/ExitShelf.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !mesh;
            if (isNew) mesh = new Mesh { name = "出冥露天地面与岩基" };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(sides, 1);
            mesh.RecalculateNormals();
            if (isNew) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);

            var soil = PreviewMaterial("ExitSoil", shader, new[] { .245f,.230f,.175f });
            var face = PreviewMaterial("ExitCliff", shader, new[] { .137f,.152f,.142f });
            var platform = Place(root,"人间山脊接台",mesh,new[] { soil,face },Vector3.zero,0);
            platform.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static Transform Marker(Transform root, string name, Vector3 pos)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root);
            marker.position = pos;
            return marker;
        }

        static void Solid(Transform root, string name, Vector3 pos, Vector3 size)
        {
            var marker = Marker(root, name, pos);
            marker.gameObject.AddComponent<BoxCollider>().size = size;
        }

        static Mesh LoadModel(string directory, string code, Shader shader, out Material[] materials)
        {
            Model model = JsonUtility.FromJson<Model>(File.ReadAllText(Path.Combine(directory, code + ".json")));
            if (model.vertices.Length == 0 || model.normals.Length != model.vertices.Length)
                throw new InvalidOperationException("Invalid Blender export for " + code);

            var path = Folder + "/" + code + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !mesh;
            if (isNew) mesh = new Mesh { name = code };
            mesh.Clear();
            mesh.indexFormat = model.vertices.Length / 3 > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = Vectors(model.vertices);
            mesh.normals = Vectors(model.normals);
            mesh.subMeshCount = model.groups.Length;
            materials = new Material[model.groups.Length];
            for (int i = 0; i < model.groups.Length; i++)
            {
                Part part = model.groups[i];
                mesh.SetTriangles(part.indices, i, false);
                materials[i] = PreviewMaterial(code, shader, part.color);
            }
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Vector3[] Vectors(float[] flat)
        {
            var result = new Vector3[flat.Length / 3];
            for (int i = 0; i < result.Length; i++)
                result[i] = new Vector3(flat[3 * i], flat[3 * i + 1], flat[3 * i + 2]);
            return result;
        }

        static Material PreviewMaterial(string code, Shader shader, float[] rgb)
        {
            var linear = new Color(rgb[0], rgb[1], rgb[2]);
            var id = string.Join("_", rgb.Select(value => value.ToString("F4", CultureInfo.InvariantCulture)));
            string path = Folder + "/" + code + "_" + id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            bool bronze = rgb[0] > rgb[1] * 1.3f && rgb[1] > rgb[2] * 1.45f;
            bool glass = rgb[2] > 0.60f;
            material.SetColor("_Color", linear.gamma);
            material.SetFloat("_Metallic", bronze ? .62f : 0f);
            material.SetFloat("_Smoothness", bronze ? .48f : .25f);
            material.SetColor("_Glow", glass && code == "DF-07" ? new Color(.20f,.23f,.28f) : Color.black);
            material.SetFloat("_LampGlass", glass && code == "DF-08" ? 1f : 0f);
            material.SetFloat("_Weathering", glass ? .12f : bronze ? .27f : .54f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static MeshRenderer Place(Transform root, string name, Mesh mesh, Material[] materials, Vector3 position, float yaw)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            return renderer;
        }
    }
}
