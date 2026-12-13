using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stonework = Zaomeng.EditorTools.BuildNineHeavenTier9CodexStonework;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenCodexMoonAndSnowStonework
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        [MenuItem("Zaomeng/Nine Heavens/Build T5 and T3 Codex Stonework Candidates")]
        public static void Run()
        {
            Build(5, "Snow", "第五重");
            Build(3, "Moon", "第三重");
        }

        static void Build(int tier, string rework, string title)
        {
            bool snowy = tier == 5;
            string tierFolder = $"{Kit}/Tier{tier}";
            string sourceFolder = tierFolder + $"/{rework}Rework_Candidate";
            string folder = tierFolder + "/CodexStoneworkCandidate";
            string target = folder + $"/Tier{tier}_CodexStoneworkCandidate.unity";
            var scene = EditorSceneManager.OpenScene(sourceFolder + $"/Tier{tier}_{rework}Rework_Candidate.unity");
            if (!EditorSceneManager.SaveScene(scene, target)) throw new InvalidOperationException(target);
            string output = Path.GetFullPath(Path.Combine(Application.dataPath,
                $"../../output/九重天写实概念/搭景参考包/{title}/Codex石作候选"));
            Directory.CreateDirectory(output);
            var layout = JsonUtility.FromJson<Stonework.Layout>(File.ReadAllText(tierFolder + "/RouteLayout.json"));
            var cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam) cam = new GameObject("Stonework review camera").AddComponent<Camera>();
            cam.farClipPlane = 1200;
            Vector3 focus = snowy ? layout.branch[1] : layout.road[2] + Vector3.forward * 20f;
            Capture("Before");

            string prefix = $"T{tier}_Codex_";
            Material paving = Stonework.Stone("Paving", 2.35f, folder, prefix);
            Material trim = Stonework.Stone("Trim", 1.0f, folder, prefix);
            Material support = AssetDatabase.LoadAssetAtPath<Material>(sourceFolder +
                (snowy ? "/M_T5_AG_SnowStone.mat" : "/M_T3_AG_JadeStone.mat"));
            if (snowy) paving.mainTextureScale = new Vector2(1, 1/2.35f);
            Stonework.SetWalk("Trial Main", paving, trim, true, folder, snowy);
            Stonework.SetWalk("Trial Branch Walk", paving, trim, false, folder, snowy);
            var roots = scene.GetRootGameObjects();
            Stonework.DressSupportingCourses(roots, folder, support);
            var report = new StringBuilder();
            if (snowy)
            {
                Vector3 expected = focus + Vector3.right * 5.6f - Vector3.up * 19;
                var rock = roots.Where(go => go && go.name == "Context rock proxy")
                    .Select(go => (go, bounds: BoundsOf(go)))
                    .OrderBy(item => Vector3.Distance(new Vector3(item.bounds.center.x, item.bounds.min.y, item.bounds.center.z), expected))
                    .First();
                Vector3 actual = new Vector3(rock.bounds.center.x, rock.bounds.min.y, rock.bounds.center.z);
                if (Vector3.Distance(actual, expected) > 1f)
                    throw new InvalidOperationException($"T5 shelter rock mismatch: wanted {expected:F2}, found {actual:F2}");
                rock.go.transform.position -= Vector3.up * 1.75f;
                report.AppendLine($"Shelter rock lowered 1.75m at {actual:F2}");
                var apronZone = new Bounds(focus + new Vector3(2.5f,1.2f,0),new Vector3(8,2.6f,4.8f));
                foreach (var proxy in roots.Where(go => go && go.name == "Context rock proxy"))
                {
                    foreach (var filter in proxy.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!filter.TryGetComponent<Renderer>(out var renderer) ||
                            !renderer.bounds.Intersects(apronZone) || renderer.bounds.max.y < focus.y + .35f)
                            continue;
                        // The neighboring foreground shelf crosses the approach. Recess only its part
                        // inside the porch envelope, blending outward so the cliff silhouette survives.
                        Mesh recess = UnityEngine.Object.Instantiate(filter.sharedMesh);
                        recess.name = "T5 Porch Cliff Recess";
                        Vector3[] vertices = recess.vertices;
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            Vector3 world = filter.transform.TransformPoint(vertices[i]);
                            float x = Mathf.Abs(world.x - focus.x - 3.6f) - 6f;
                            float z = Mathf.Abs(world.z - focus.z) - 3.5f;
                            float weight = 1f - Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Mathf.Max(x,z)/3f));
                            world.y = Mathf.Lerp(world.y,Mathf.Min(world.y,focus.y-.31f),weight);
                            vertices[i] = filter.transform.InverseTransformPoint(world);
                        }
                        recess.vertices = vertices;
                        recess.RecalculateBounds();
                        recess.RecalculateNormals();
                        recess.RecalculateTangents();
                        filter.sharedMesh = Stonework.SaveMesh(recess, folder + "/T5 Porch Cliff Recess.asset");
                        report.AppendLine($"Recessed overlapping approach of {proxy.name} at {renderer.bounds.center:F2}");
                    }
                }

                Mesh apron = Stonework.ImportPiece("StoneCourse", Vector3.one);
                apron.name = "T5 Snow Pavilion Porch Stone";
                Vector3[] porchVertices = apron.vertices;
                var porchUv = new Vector2[porchVertices.Length];
                for (int i = 0; i < porchVertices.Length; i++)
                {
                    Vector3 v = porchVertices[i];
                    porchVertices[i] = new Vector3(v.x*2.7f,(v.y-1f)*.49f,v.z*2.65f);
                    porchUv[i] = new Vector2(v.x*2.0f,v.z*2.0f);
                }
                apron.vertices = porchVertices;
                apron.uv = porchUv;
                apron.RecalculateBounds();
                apron.RecalculateTangents();
                apron = Stonework.SaveMesh(apron,folder+"/T5 Snow Pavilion Porch Stone.asset");
                var porch = new GameObject("T5 snow pavilion flush porch landing");
                porch.transform.position = focus + new Vector3(2.54f,.006f,0);
                porch.AddComponent<MeshFilter>().sharedMesh = apron;
                porch.AddComponent<MeshRenderer>().sharedMaterial = trim;
                porch.AddComponent<MeshCollider>().sharedMesh = apron;
            }

            Mesh beam = Stonework.ImportPiece("BalustradeSpan", new Vector3(1f,.87f,.36f));
            Mesh post = Stonework.ImportPiece("LotusPost", new Vector3(.41f,1.196f,.41f));
            var sections = new Dictionary<int, Stonework.RailSection>();
            var posts = new List<Vector3>();
            int openingSpans = 0, fitted = 0;
            foreach (var proxy in roots.Where(go => go && go.name == "Provisional parapet"))
            {
                Vector3 center = proxy.transform.position - Vector3.up * .39f;
                Vector3 half = proxy.transform.forward * proxy.transform.lossyScale.z * .5f;
                Vector3 a = center-half, b = center+half;
                UnityEngine.Object.DestroyImmediate(proxy);
                if (a.z > b.z) (a,b) = (b,a);

                float depth = snowy ? 1.65f : 2.4f;
                bool sideAtOpening = snowy
                    ? Mathf.Abs(center.y-focus.y) < .30f && center.x > focus.x + .45f && center.x < focus.x + 4.45f
                    : Mathf.Abs(center.y-focus.y) < .30f && Mathf.Abs(center.x-focus.x) < 3.05f;
                if (sideAtOpening && a.z < focus.z+depth && b.z > focus.z-depth)
                {
                    openingSpans++;
                    if (a.z < focus.z-depth)
                        Put(a, Vector3.Lerp(a,b,Mathf.InverseLerp(a.z,b.z,focus.z-depth)));
                    if (b.z > focus.z+depth)
                        Put(Vector3.Lerp(a,b,Mathf.InverseLerp(a.z,b.z,focus.z+depth)), b);
                }
                else Put(a,b);
            }
            if (openingSpans == 0) throw new InvalidOperationException($"T{tier} no candidate overlap at the opening.");
            report.AppendLine($"Removed or shortened {openingSpans} opening spans; fitted {fitted} stone spans; {posts.Count} posts.");
            var railRoot = new GameObject($"T{tier} stone balustrade");
            foreach (var entry in sections)
            {
                string name = $"T{tier}_StoneRail_{entry.Key:00}";
                Mesh mesh = Stonework.SaveMesh(entry.Value.Build(name), folder + "/" + name + ".asset");
                var node = new GameObject(name);
                node.transform.SetParent(railRoot.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                node.AddComponent<MeshRenderer>().sharedMaterial = support;
                node.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            Physics.SyncTransforms();
            bool pass = Stonework.Walk("Main", layout.road, report) & Stonework.Walk("Branch", layout.branch, report);
            if (snowy)
                pass &= Stonework.Walk("Snow pavilion porch", new[] { focus + Vector3.left, focus + Vector3.right * 5.1f }, report);
            else
            {
                foreach (float x in new[] { -2.25f, 0, 2.25f })
                {
                    var offset = Vector3.right*x;
                    pass &= Stonework.Walk($"Moon opening {x:F2}", new[] {
                        focus+offset-Vector3.forward*10, focus+offset+Vector3.forward*10 }, report);
                }
                Vector3 origin = focus + Vector3.up*.025f;
                float width = Probe(Vector3.left, origin) + Probe(Vector3.right, origin);
                float height = Probe(Vector3.up, origin) + .025f;
                report.AppendLine($"Moon opening near floor width={width:F3}m, crown height={height:F3}m");
                pass &= width >= 5.85f && width < 9f && height >= 3.5f && height < 8f;
            }
            report.AppendLine(pass ? "ALL PASS" : "FAILED");
            File.WriteAllText(Path.Combine(output,"通行验收.txt"),report.ToString());
            Debug.Log(report);
            if (!pass) throw new InvalidOperationException($"T{tier} stonework failed traversal.");
            Capture("After");
            cam.transform.SetPositionAndRotation(layout.views[0].position,
                Quaternion.LookRotation(layout.views[0].target - layout.views[0].position));
            EditorSceneManager.SaveScene(scene,target);
            AssetDatabase.SaveAssets();

            void Put(Vector3 a,Vector3 b)
            {
                Vector3 along = Vector3.ProjectOnPlane(b-a, Vector3.up);
                if (along.magnitude < .13f) return;
                fitted++;
                int key = Mathf.FloorToInt((a.z+b.z)/40);
                if (!sections.TryGetValue(key, out var part)) sections.Add(key,part=new Stonework.RailSection());
                Vector3 side = Vector3.Cross(along.normalized,Vector3.up);
                float height = snowy ? .97f : .86f;
                part.Add(beam, v => Vector3.LerpUnclamped(a,b,v.x+.5f)+side*v.z+Vector3.up*(v.y*height-.07f),
                    along.magnitude);
                foreach (Vector3 end in new[] { a,b })
                {
                    if (posts.Any(pos => (pos-end).sqrMagnitude < .17f*.17f)) continue;
                    posts.Add(end);
                    part.Add(post, v => end+along.normalized*v.x+side*v.z+Vector3.up*(v.y*height-.10f));
                }
            }

            void Capture(string phase)
            {
                foreach (var shot in layout.views)
                {
                    cam.fieldOfView = shot.fov;
                    BuildNineHeavenTier1Review.Capture(cam,output,phase+"_"+shot.id,shot.position,shot.target);
                }
                cam.fieldOfView = 52;
                var eye = snowy ? new Vector3(71.8f,10.9f,135) : focus + new Vector3(-1.5f,1.72f,-6.0f);
                var aim = snowy ? new Vector3(78.8f,10.5f,135) : focus + Vector3.up*1.6f;
                BuildNineHeavenTier1Review.Capture(cam, output, phase+"_Detail", eye, aim);
            }
        }

        static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            Bounds result = renderers[0].bounds;
            foreach (var renderer in renderers) result.Encapsulate(renderer.bounds);
            return result;
        }

        static float Probe(Vector3 direction, Vector3 origin) =>
            Physics.Raycast(origin,direction,out var hit,12f) ? hit.distance : float.PositiveInfinity;
    }
}
