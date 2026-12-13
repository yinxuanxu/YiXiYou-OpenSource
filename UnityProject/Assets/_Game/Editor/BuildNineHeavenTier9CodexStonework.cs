using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier9CodexStonework
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string Tier = Kit + "/Tier9";
        const string Folder = Tier + "/CodexStoneworkCandidate";
        const string Scene = Folder + "/Tier9_CodexStoneworkCandidate.unity";
        const string Source = Tier + "/QueRework_Candidate/Tier9_QueRework_Candidate.unity";
        const string OldRail = Kit + "/Tier1/T1_10_LotusRail/T1_10_LotusRail.prefab";
        const float PortalStop = 290.1f;

        [Serializable] internal sealed class View { public string id; public Vector3 position; public Vector3 target; public float fov; }
        [Serializable] internal sealed class Layout { public Vector3[] road; public Vector3[] branch; public View[] views; }

        [MenuItem("Zaomeng/Nine Heavens/Build T9 Codex Stonework Candidate")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, Scene))
                throw new InvalidOperationException("Could not copy the T9 building candidate.");
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Tier + "/RouteLayout.json"));
            string output = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/九重天写实概念/搭景参考包/第九重/Codex石作候选"));
            Directory.CreateDirectory(output);

            var camera = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!camera) camera = new GameObject("Stonework review camera").AddComponent<Camera>();
            camera.farClipPlane = 1200f;
            camera.fieldOfView = 56f;
            CaptureLayout("Before");

            Material paving = Stone("Paving", 2.4f);
            Material trim = Stone("Trim", 1f);
            SetWalk("Trial Main", paving, trim, true);
            SetWalk("Trial Branch Walk", paving, trim, false);
            GameObject.Find("T9_AG_CentralThresholdSlab").GetComponent<Renderer>().sharedMaterial = trim;

            var roots = scene.GetRootGameObjects();
            foreach (var obj in roots.Where(go => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == OldRail))
                UnityEngine.Object.DestroyImmediate(obj);

            DressSupportingCourses(roots, Folder, AssetDatabase.LoadAssetAtPath<Material>(
                Tier + "/QueRework_Candidate/M_T9_AG_StonePlinth.mat"));

            Mesh beam = ImportPiece("BalustradeSpan", new Vector3(1f, .87f, .36f));
            Mesh post = ImportPiece("LotusPost", new Vector3(.41f, 1.196f, .41f));
            var sections = new Dictionary<int, RailSection>();
            var postPositions = new List<Vector3>();
            var terminal = new Dictionary<int, Vector3>();
            var proxies = roots.Where(go => go && go.name == "Provisional parapet").ToArray();
            if (proxies.Length == 0) throw new InvalidOperationException("Missing T9 parapet guide transforms.");
            foreach (var proxy in proxies)
            {
                Vector3 center = proxy.transform.position - Vector3.up * .39f;
                Vector3 half = proxy.transform.forward * proxy.transform.lossyScale.z * .5f;
                UnityEngine.Object.DestroyImmediate(proxy);
                Vector3 a = center - half;
                Vector3 b = center + half;
                if (a.z > b.z) (a, b) = (b, a);
                if (a.z >= PortalStop && a.z < 301.6f)
                {
                    if (a.z <= 291f) RememberEnd(new Vector3(a.x, 22f, PortalStop));
                    continue;
                }
                if (a.z < PortalStop && b.z > PortalStop)
                {
                    b = Vector3.Lerp(a, b, Mathf.InverseLerp(a.z, b.z, PortalStop));
                    RememberEnd(b);
                }
                Span(a, b);
            }

            if (terminal.Count != 2) throw new InvalidOperationException("Both T9 plaza returns must have guide endpoints.");
            foreach (var entry in terminal)
            {
                Vector3 a = entry.Value;
                Vector3 b = new Vector3(entry.Key * 6.65f, a.y, a.z);
                Span(a, b);
            }

            var railRoot = new GameObject("T9 Codex stone balustrades");
            foreach (var entry in sections)
            {
                Mesh mesh = entry.Value.Build($"T9_Balustrade_{entry.Key:00}");
                string path = Folder + "/" + mesh.name + ".asset";
                mesh = SaveMesh(mesh, path);
                var obj = new GameObject(mesh.name);
                obj.transform.SetParent(railRoot.transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial = trim;
                obj.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(obj,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            }

            Physics.SyncTransforms();
            var report = new StringBuilder();
            report.AppendLine($"Replaced proxy parapets: {proxies.Length}; carved posts: {postPositions.Count}; mesh sections: {sections.Count}");
            foreach (var end in terminal.Values) report.AppendLine($"Plaza L return: {end:F3}");
            bool valid = Walk("Main", layout.road, report) & Walk("Branch", layout.branch, report);
            foreach (float x in new[] { -1.65f, 0, 1.65f })
                valid &= Walk($"Portal lane {x:F2}", new[] { new Vector3(x, 22, 280), new Vector3(x, 22, 312) }, report);
            float width = (from y in new[] { .25f, 1f, 2f, 3.2f }
                           from z in new[] { 294.1f, 295f, 295.9f }
                           select 2f * Mathf.Min(RayDistance(Vector3.left, z, y), RayDistance(Vector3.right, z, y))).Min();
            float height = (from x in new[] { -1.8f, 0f, 1.8f }
                            from z in new[] { 294.2f, 295f, 295.8f }
                            select RayDistance(Vector3.up, z, .1f, x) + .1f).Min();
            valid &= width >= 4.2f && height >= 3.5f && !float.IsInfinity(height) && !float.IsInfinity(width);
            report.AppendLine($"Portal measured width={width:F3}m height={height:F3}m");
            report.AppendLine(valid ? "ALL PASS" : "FAILED");
            File.WriteAllText(Path.Combine(output, "通行验收.txt"), report.ToString());
            Debug.Log(report);
            if (!valid) throw new InvalidOperationException("T9 stonework failed physical acceptance.");

            CaptureLayout("After");
            Shot("01_双阙正面", new Vector3(0, 23.7f, 277), new Vector3(0, 25.8f, 295));
            Shot("02_门前栏杆收口", new Vector3(2.0f, 24.4f, 284.6f), new Vector3(5.8f, 22.6f, 290.4f));
            Shot("03_御道铺装", new Vector3(-1.2f, 23.7f, 266), new Vector3(0, 22.05f, 272));
            Shot("04_回望", new Vector3(0f, 24f, 311), new Vector3(0f, 25.4f, 295));
            Shot("05_顺坡石栏", new Vector3(.5f, 18.9f, 207), new Vector3(-2.5f, 19.4f, 219));
            camera.transform.SetPositionAndRotation(new Vector3(0, 23.7f, 277), Quaternion.LookRotation(new Vector3(0, 2.1f, 18)));
            EditorSceneManager.SaveScene(scene, Scene);
            AssetDatabase.SaveAssets();

            void Shot(string name, Vector3 eye, Vector3 target) =>
                BuildNineHeavenTier1Review.Capture(camera, output, name, eye, target);

            void CaptureLayout(string stage)
            {
                foreach (var view in layout.views)
                {
                    camera.fieldOfView = view.fov;
                    Shot(stage + "_" + view.id, view.position, view.target);
                }
                camera.fieldOfView = 56f;
            }

            void RememberEnd(Vector3 b)
            {
                int side = b.x < 0f ? -1 : 1;
                if (!terminal.TryGetValue(side, out var old) || Mathf.Abs(b.x) > Mathf.Abs(old.x))
                    terminal[side] = b;
            }

            void Span(Vector3 a, Vector3 b)
            {
                Vector3 along = Vector3.ProjectOnPlane(b - a, Vector3.up);
                if (along.magnitude < .12f) return;
                int key = Mathf.FloorToInt((a.z + b.z) / 40);
                if (!sections.TryGetValue(key, out var section))
                    sections.Add(key, section = new RailSection());
                var axis = along.normalized;
                var cross = Vector3.Cross(axis, Vector3.up);
                section.Add(beam, v => Vector3.LerpUnclamped(a,b,v.x+.5f) + cross*v.z + Vector3.up*(v.y-.055f), along.magnitude);
                foreach (var end in new[] { a, b })
                {
                    if (postPositions.Any(p => (p - end).sqrMagnitude < .18f * .18f)) continue;
                    postPositions.Add(end);
                    section.Add(post, v => end + axis*v.x + cross*v.z + Vector3.up*(v.y-.09f));
                }
            }
        }

        static float RayDistance(Vector3 direction, float z, float y = 1.1f, float x = 0f) =>
            Physics.Raycast(new Vector3(x, 22 + y, z), direction, out var hit, 11f) ? hit.distance : float.PositiveInfinity;

        internal static Mesh ImportPiece(string name, Vector3 expected, string folder = Folder, string prefix = "T9_Codex_", float baseY = 0f)
        {
            string path = folder + "/" + prefix + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = true;
            importer.SaveAndReimport();
            var filter = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshFilter>();
            Mesh mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            // Read the FBX node transform as imported by Unity, including its axis conversion.
            Matrix4x4 node = filter.transform.localToWorldMatrix;
            mesh.vertices = mesh.vertices.Select(node.MultiplyPoint3x4).ToArray();
            mesh.normals = mesh.normals.Select(n => node.MultiplyVector(n).normalized).ToArray();
            mesh.RecalculateBounds();
            if ((mesh.bounds.size - expected).magnitude > .018f || Mathf.Abs(mesh.bounds.min.y - baseY) > .018f)
                throw new InvalidOperationException($"{name} failed upright metric FBX import: {mesh.bounds}");
            return mesh;
        }

        internal static Material Stone(string kind, float repeat, string folder = Folder, string prefix = "T9_Codex_")
        {
            string name = prefix + kind;
            string path = folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = Color.white;
            mat.mainTextureScale = Vector2.one / repeat;
            mat.enableInstancing = true;
            mat.SetTexture("_MainTex", Load("albedo", true));
            mat.SetTexture("_BumpMap", Load("normal", false, true));
            mat.SetTexture("_OcclusionMap", Load("ao", false));
            mat.SetTexture("_MetallicGlossMap", Load("metallic_smoothness", false));
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.SetFloat("_GlossMapScale", .28f);
            mat.SetFloat("_OcclusionStrength", .27f);
            mat.SetFloat("_BumpScale", 1f);
            EditorUtility.SetDirty(mat);
            return mat;

            Texture2D Load(string suffix, bool srgb, bool normal = false)
            {
                string image = $"{folder}/Textures/{name}_{suffix}.png";
                var importer = AssetImporter.GetAtPath(image) as TextureImporter;
                if (!importer) throw new FileNotFoundException(image);
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = srgb;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(image);
            }
        }

        internal static void SetWalk(string name, Material paving, Material trim, bool main, string folder = Folder, bool snowAcross = false)
        {
            var obj = GameObject.Find(name);
            var renderer = obj.GetComponent<MeshRenderer>();
            var filter = obj.GetComponent<MeshFilter>();
            var originalMesh = filter.sharedMesh;
            var originalMaterials = renderer.sharedMaterials;
            var source = originalMesh.vertices;
            var sourceUv = originalMesh.uv;
            var vertex = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            float min = originalMesh.bounds.min.z + 8;
            float max = originalMesh.bounds.max.z - 8;
            // Walks are emitted as independent quads. Only the two flat interface quads need cutting.
            for (int i = 0; i < source.Length; i += 4)
            {
                Vector3 a = source[i], b = source[i+1], c = source[i+2], d = source[i+3];
                Vector2 auv = sourceUv[i], buv = sourceUv[i+1], cuv = sourceUv[i+2], duv = sourceUv[i+3];
                bool riser = Mathf.Abs(a.y - b.y) > .001f && (a - b).sqrMagnitude < .08f;
                bool interfaceQuad = main && (a.z < min || b.z > max) && !riser;
                if (!interfaceQuad)
                {
                    AddQuad(0, 1, riser ? 2 : 0);
                    continue;
                }
                float t = Mathf.InverseLerp(a.z, b.z, a.z < min ? min : max);
                if (t > 0) AddQuad(0, t, a.z < min ? 1 : 0);
                if (t < 1) AddQuad(t, 1, a.z < min ? 0 : 1);

                void AddQuad(float start, float end, int slot)
                {
                    int n = vertex.Count;
                    vertex.Add(Vector3.Lerp(a,b,start));
                    vertex.Add(Vector3.Lerp(a,b,end));
                    vertex.Add(Vector3.Lerp(c,d,start));
                    vertex.Add(Vector3.Lerp(c,d,end));
                    bool fullWidth = snowAcross && slot == 0;
                    if (fullWidth)
                    {
                        uv.Add(new Vector2(0, Mathf.Lerp(auv.y,buv.y,start)));
                        uv.Add(new Vector2(0, Mathf.Lerp(auv.y,buv.y,end)));
                        uv.Add(new Vector2(1, Mathf.Lerp(cuv.y,duv.y,start)));
                        uv.Add(new Vector2(1, Mathf.Lerp(cuv.y,duv.y,end)));
                    }
                    else
                    {
                        uv.Add(Vector2.Lerp(auv,buv,start));
                        uv.Add(Vector2.Lerp(auv,buv,end));
                        uv.Add(Vector2.Lerp(cuv,duv,start));
                        uv.Add(Vector2.Lerp(cuv,duv,end));
                    }
                    faces[slot].AddRange(new[] { n,n+1,n+2,n+2,n+1,n+3 });
                }
            }
            var surface = new Mesh { name = name + " Codex Surface" };
            surface.SetVertices(vertex);
            surface.SetUVs(0, uv);
            surface.subMeshCount = faces.Length;
            for (int j = 0; j < faces.Length; j++) surface.SetTriangles(faces[j], j);
            surface.RecalculateNormals();
            surface.RecalculateTangents();
            filter.sharedMesh = SaveMesh(surface, folder + "/" + surface.name + ".asset");
            // The original continuous walk mesh remains the physics surface.
            renderer.sharedMaterials = new[] { paving, originalMaterials.Last(), trim };
        }

        internal static void DressSupportingCourses(GameObject[] roots, string folder, Material material)
        {
            Mesh course = ImportPiece("StoneCourse", Vector3.one);
            var courses = roots.Where(go => go && go.name == "Stone supporting course")
                .GroupBy(go => Mathf.FloorToInt(go.transform.position.z / 24f));
            foreach (var group in courses)
            {
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                foreach (var go in group)
                {
                    Vector3[] local = course.vertices;
                    Vector3[] normals = course.normals;
                    Vector3 size = go.transform.lossyScale;
                    int start = vertices.Count;
                    for (int i = 0; i < local.Length; ++i)
                    {
                        vertices.Add(go.transform.TransformPoint(local[i] - Vector3.up * .55f));
                        Vector3 v = Vector3.Scale(local[i] + new Vector3(.5f,0,.5f), size);
                        Vector3 n = normals[i];
                        uv.Add(Mathf.Abs(n.x) > .9f ? new Vector2(v.z,v.y) : Mathf.Abs(n.y) > .9f
                            ? new Vector2(v.x,v.z) : new Vector2(v.x,v.y));
                    }
                    triangles.AddRange(course.triangles.Select(i => i + start));
                    UnityEngine.Object.DestroyImmediate(go);
                }
                var mesh = new Mesh { name = $"Stone course {group.Key:00}" };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh = SaveMesh(mesh, folder + "/" + mesh.name + ".asset");
                var rendered = new GameObject(mesh.name);
                rendered.AddComponent<MeshFilter>().sharedMesh = mesh;
                rendered.AddComponent<MeshRenderer>().sharedMaterial = material;
                rendered.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            UnityEngine.Object.DestroyImmediate(course);
        }

        internal static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        internal sealed class RailSection
        {
            readonly List<Vector3> vertex = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> faces = new List<int>();

            public void Add(Mesh source, Func<Vector3, Vector3> place, float length = 1f, int submesh = -1)
            {
                int offset = vertex.Count;
                var positions = source.vertices.Select(place).ToArray();
                vertex.AddRange(positions);
                var pieceUv = source.uv;
                var normals = source.normals;
                for (int i = 0; i < pieceUv.Length; i++)
                {
                    Vector3 normal = normals[i];
                    if (Mathf.Abs(normal.x) < Mathf.Max(Mathf.Abs(normal.y), Mathf.Abs(normal.z)))
                        pieceUv[i].x *= length;
                }
                uv.AddRange(pieceUv);
                faces.AddRange((submesh < 0 ? source.triangles : source.GetTriangles(submesh)).Select(i => i + offset));
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertex);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(faces,0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        internal static bool Walk(string label, Vector3[] waypoints, StringBuilder report)
        {
            bool valid = true;
            foreach (bool reverse in new[] { false, true })
            {
                var route = reverse ? waypoints.Reverse().ToArray() : waypoints;
                var probe = new GameObject("T9 capsule probe");
                probe.transform.position = route[0] + Vector3.up * .95f;
                var cc = probe.AddComponent<CharacterController>();
                cc.height = 1.75f;
                cc.radius = .26f;
                cc.stepOffset = .26f;
                cc.slopeLimit = 48f;
                Physics.SyncTransforms();
                for (int j = 0; j < 20; j++) cc.Move(Vector3.down * .05f);
                bool success = cc.isGrounded;
                int reached = 0;
                for (int j = 1; success && j < route.Length; j++)
                {
                    int budget = Mathf.CeilToInt(Vector3.Distance(route[j-1], route[j]) / .14f) + 60;
                    for (int k = 0; k < budget; k++)
                    {
                        Vector3 delta = Vector3.ProjectOnPlane(route[j] - probe.transform.position, Vector3.up);
                        if (delta.sqrMagnitude < .28f * .28f) break;
                        cc.Move(Vector3.ClampMagnitude(delta, .16f) + Vector3.down * .06f);
                    }
                    Vector3 error = probe.transform.position - route[j] - Vector3.up * .875f;
                    success = Vector3.ProjectOnPlane(error, Vector3.up).magnitude < .28f && Mathf.Abs(error.y) < .26f;
                    if (success) reached = j;
                }
                report.AppendLine($"{(success ? "PASS" : "FAIL")} {label} {(reverse ? "return" : "forward")} {reached}/{route.Length - 1} at {probe.transform.position:F2}");
                valid &= success;
                UnityEngine.Object.DestroyImmediate(probe);
            }
            return valid;
        }
    }
}


