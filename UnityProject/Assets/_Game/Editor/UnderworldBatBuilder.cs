using UnityEditor;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    static class UnderworldBatBuilder
    {
        const string Folder = "Assets/_Game/Generated/UnderworldArtPreview/";

        public static void Place(Transform root, Transform player)
        {
            var roost = new GameObject("地府 · 洞蝠").transform;
            roost.SetParent(root);
            var wing = WingShape();
            var coat = Surface("BatFur", new Color(.20f,.216f,.264f), .13f);
            var membrane = Surface("BatWing", new Color(.32f,.248f,.271f), .16f);
            var tendons = Surface("BatWingBone", new Color(.36f,.32f,.35f), .17f);
            var ears = Surface("BatEar", new Color(.28f,.215f,.251f), .15f);
            var eye = Surface("BatEye", new Color(.69f,.83f,.92f), .24f);
            var threat = Surface("BatWindup", new Color(.89f,.93f,1f), 1.02f);
            var bottomMin = new Vector2(-12.45f,-61.0f);
            var bottomMax = new Vector2(-10.02f,-57.65f);
            var left = Bat("转轮殿外 · 岩蝠一",new Vector3(-11.5f,-5.52f,-61.0f),
                bottomMin,bottomMax,-8f,.9f,0f);
            var right = Bat("转轮殿外 · 岩蝠二",new Vector3(-12.12f,-5.70f,-58.36f),
                bottomMin,bottomMax,-8f,1.6f,2.14f);
            left.partner = right;
            right.partner = left;
            Bat("折返台 · 岩蝠",new Vector3(3.05f,-2.29f,-59.38f),
                new Vector2(1.15f,-60.05f),new Vector2(3.80f,-56.35f),-4.8f,1.15f,1.13f);

            UnderworldBat Bat(string name, Vector3 home, Vector2 min, Vector2 max, float floor, float delay, float offset)
            {
                var go = new GameObject(name);
                go.transform.SetParent(roost);
                go.transform.position = home;
                go.transform.rotation = Quaternion.Euler(0, 125, 0);
                var brain = go.AddComponent<UnderworldBat>();
                brain.player = player;
                brain.arenaMin = min;
                brain.arenaMax = max;
                brain.floorHeight = floor;
                brain.firstAttackDelay = delay;
                brain.wingOffset = offset;
                var hitbox = go.GetComponent<SphereCollider>();
                hitbox.radius = .32f;
                var health = go.GetComponent<Damageable>();
                health.maxHealth = floor < -6f ? 25f : 31f;
                health.flashColor = new Color(.91f,.81f,.82f);
                Shape(go.transform,"躯干",PrimitiveType.Sphere,new Vector3(0,0,-.08f),new Vector3(.37f,.36f,.53f),coat);
                Shape(go.transform,"短颌",PrimitiveType.Sphere,new Vector3(0,.033f,.201f),new Vector3(.29f,.28f,.285f),coat);
                Shape(go.transform,"鼻",PrimitiveType.Sphere,new Vector3(0,-.01f,.33f),new Vector3(.115f,.077f,.08f),ears);
                var warning = Child(go.transform,"蓄势眼光",Vector3.zero);
                foreach (int side in new[] { -1, 1 })
                {
                    var ear = Shape(go.transform,"尖耳",PrimitiveType.Sphere,
                        new Vector3(side*.109f,.166f,.19f),new Vector3(.103f,.302f,.086f),ears);
                    ear.localRotation = Quaternion.Euler(0,side*13f,-side*23f);
                    Shape(go.transform,"眼睛",PrimitiveType.Sphere,new Vector3(side*.076f,.066f,.309f),new Vector3(.047f,.029f,.044f),eye);
                    Shape(warning,"短暂亮眼",PrimitiveType.Sphere,new Vector3(side*.076f,.066f,.317f),new Vector3(.067f,.038f,.065f),threat);
                    var pivot = Child(go.transform,"翼根",new Vector3(side*.148f,.005f,.032f));
                    var panel = Child(pivot,"薄翼膜",Vector3.zero);
                    panel.localScale = new Vector3(side,1,1);
                    panel.gameObject.AddComponent<MeshFilter>().sharedMesh = wing;
                    panel.gameObject.AddComponent<MeshRenderer>().sharedMaterial = membrane;
                    Vector3 joint = new Vector3(side*.39f,.055f,.175f);
                    Strut(pivot,Vector3.zero,joint,tendons);
                    foreach (Vector3 tip in new[] {
                        new Vector3(side*.93f,.025f,.085f), new Vector3(side*.70f,-.19f,-.43f),
                        new Vector3(side*.36f,-.21f,-.46f)
                    }) Strut(pivot,joint,tip,tendons);
                    if (side == -1) brain.leftWing = pivot;
                    else brain.rightWing = pivot;
                }
                warning.gameObject.SetActive(false);
                brain.warning = warning.gameObject;
                return brain;
            }
        }

        static Mesh WingShape()
        {
            const string path = Folder + "CaveBatWing.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !mesh;
            if (isNew) mesh = new Mesh { name = "CaveBatWing" };
            var edge = new[] {
                new Vector3(0f,0f,.02f), new Vector3(.39f,.055f,.175f),
                new Vector3(.93f,.025f,.085f), new Vector3(.715f,-.109f,-.18f),
                new Vector3(.70f,-.19f,-.43f), new Vector3(.49f,-.164f,-.29f),
                new Vector3(.36f,-.21f,-.46f), new Vector3(.24f,-.173f,-.31f),
                new Vector3(.13f,-.145f,-.375f), new Vector3(.035f,-.054f,-.185f)
            };
            int count = edge.Length+1;
            var vertices = new Vector3[count*2];
            var faces = new int[(edge.Length-2)*6];
            Vector3 apex = new Vector3(.39f,.055f,.175f);
            // Fan starts at the shoulder joint. The back has independent normals.
            for (int i = 0; i < count; i++)
                vertices[i] = vertices[i+count] = i == 0 ? apex : edge[i-1];
            for (int i = 0; i < edge.Length-2; i++)
            {
                int a = 1 + (i+2)%edge.Length;
                int b = 1 + (i+3)%edge.Length;
                int p = i*6;
                faces[p] = 0; faces[p+1] = a; faces[p+2] = b;
                faces[p+3] = count; faces[p+4] = b+count; faces[p+5] = a+count;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = faces;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material Surface(string name, Color color, float emission = 0)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material,path);
            }
            material.color = color;
            material.SetFloat("_Glossiness", .30f);
            if (emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color*emission);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent,false);
            item.localPosition = localPos;
            return item;
        }

        static Transform Shape(Transform parent, string name, PrimitiveType primitive,
            Vector3 pos, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        static void Strut(Transform parent, Vector3 a, Vector3 b, Material material)
        {
            var bone = Shape(parent,"翼骨",PrimitiveType.Cylinder,(a+b)*.5f,
                new Vector3(.023f,Vector3.Distance(a,b)*.5f,.023f),material);
            bone.localRotation = Quaternion.FromToRotation(Vector3.up,b-a);
        }
    }
}
