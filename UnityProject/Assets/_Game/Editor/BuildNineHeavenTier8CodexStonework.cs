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
    public static class BuildNineHeavenTier8CodexStonework
    {
        const string Tier = "Assets/_Game/Models/Realms/NineHeavenKit/Tier8";
        const string Buildings = Tier + "/CorridorRework_Candidate";
        const string Folder = Tier + "/CodexStoneworkCandidate";
        const string Scene = Folder + "/Tier8_CodexStoneworkCandidate.unity";

        [MenuItem("Zaomeng/Nine Heavens/Build T8 Codex Stonework Candidate")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(Buildings + "/Tier8_CorridorRework_Candidate.unity");
            if (!EditorSceneManager.SaveScene(scene, Scene))
                throw new InvalidOperationException("Could not copy the T8 corridor candidate.");
            var layout = JsonUtility.FromJson<Stonework.Layout>(File.ReadAllText(Tier + "/RouteLayout.json"));
            string output = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/九重天写实概念/搭景参考包/第八重/Codex石作候选"));
            Directory.CreateDirectory(output);

            var cam = UnityEngine.Object.FindObjectOfType<Camera>();
            cam.farClipPlane = 1200f;
            CaptureLayout("Before");
            Material paving = Stonework.Stone("Paving", 2.35f, Folder, "T8_Codex_");
            Material step = Stonework.Stone("Trim", 1.1f, Folder, "T8_Codex_");
            Stonework.SetWalk("Trial Main", paving, step, true, Folder);
            Stonework.SetWalk("Trial Branch Walk", paving, step, false, Folder);
            Mesh span = Stonework.ImportPiece("BalustradeSpan", new Vector3(1f, .69f, .31f),
                Folder, "T8_Codex_", .08f);
            Mesh post = Stonework.ImportPiece("LotusPost", new Vector3(.34f, .93f, .34f), Folder, "T8_Codex_");
            Material wood = AssetDatabase.LoadAssetAtPath<Material>(Buildings + "/M_T8_AG_RedWood.mat");
            Material baseStone = AssetDatabase.LoadAssetAtPath<Material>(Buildings + "/M_T8_AG_StonePlinth.mat");
            Stonework.DressSupportingCourses(scene.GetRootGameObjects(), Folder, baseStone);
            var returns = new List<Vector3>();
            var bySection = new Dictionary<int, Stonework.RailSection[]>();
            var ensemble = GameObject.Find("T8_AG_VermilionCorridor_Ensemble").transform;
            var bays = ensemble.Cast<Transform>().Where(t => t.name.Contains("_Bay_")).ToArray();
            var hubs = ensemble.Cast<Transform>().Where(t => t.name.EndsWith("_Hub", StringComparison.Ordinal)).ToArray();
            var rails = scene.GetRootGameObjects().Where(go => go.name == "Provisional parapet").ToArray();
            int removed = 0, replaced = 0;
            foreach (var rail in rails)
            {
                Vector3 center = rail.transform.position - Vector3.up * .39f;
                Vector3 half = rail.transform.forward * rail.transform.lossyScale.z * .5f;
                Vector3 a = center - half;
                Vector3 b = center + half;
                UnityEngine.Object.DestroyImmediate(rail);
                if (Covered(center))
                {
                    removed++;
                    continue;
                }
                // Keep the uncovered portion where a stair meets an actual arcade end.
                if (Covered(a)) a = OpenEnd(a, center);
                if (Covered(b)) b = OpenEnd(b, center);
                PutSpan(a,b);
                replaced++;
            }

            var root = new GameObject("T8 redwood exterior balustrades");
            foreach (var section in bySection)
            {
                AddSection(section.Value[0], $"T8_RedwoodRail_{section.Key:00}", wood);
                AddSection(section.Value[1], $"T8_StonePostFoot_{section.Key:00}", baseStone);
            }
            Physics.SyncTransforms();
            var report = new StringBuilder();
            report.AppendLine($"Interior proxies removed: {removed}; exterior spans: {replaced}; posts: {returns.Count}");
            bool pass = Stonework.Walk("Main", layout.road, report) & Stonework.Walk("Branch", layout.branch, report);
            foreach (float x in new[] { -1.8f, 1.8f })
            {
                Vector3 a = layout.road[2] + new Vector3(x, 0, 7f);
                Vector3 b = layout.road[3] + new Vector3(x, 0, -8f);
                pass &= Stonework.Walk($"Covered corridor side {x:F1}", new[] { a, b }, report);
            }
            report.AppendLine(pass ? "ALL PASS" : "FAILED");
            File.WriteAllText(Path.Combine(output, "通行验收.txt"), report.ToString());
            Debug.Log(report);
            if (!pass) throw new InvalidOperationException("T8 stonework traversal failed.");
            CaptureLayout("After");
            var views = new[] { (1, "升阶一"), (4, "升阶二"), (6, "升阶三") };
            foreach (var view in views)
            {
                Vector3 a = layout.road[view.Item1], b = layout.road[view.Item1+1];
                Vector3 dir = Vector3.ProjectOnPlane(b-a, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                BuildNineHeavenTier1Review.Capture(cam, output, view.Item2, Vector3.Lerp(a,b,.19f) + Vector3.up*1.95f - right*1.5f,
                    Vector3.Lerp(a,b,.35f) + Vector3.up*1.15f);
            }
            cam.transform.SetPositionAndRotation(layout.views[0].position,
                Quaternion.LookRotation(layout.views[0].target - layout.views[0].position));
            EditorSceneManager.SaveScene(scene, Scene);
            AssetDatabase.SaveAssets();

            bool Covered(Vector3 point)
            {
                // Corridor imports have measured size 8 m along local Z and about 6.5 m across.
                foreach (var bay in bays)
                {
                    Vector3 p = bay.InverseTransformPoint(point);
                    if (Mathf.Abs(p.x) < 3.3f && Mathf.Abs(p.z) < 4.02f && Mathf.Abs(p.y) < .32f) return true;
                }
                return hubs.Any(h => Vector3.ProjectOnPlane(point-h.position,Vector3.up).sqrMagnitude < 4.1f*4.1f &&
                    Mathf.Abs(point.y-h.position.y) < .25f);
            }

            Vector3 OpenEnd(Vector3 under, Vector3 outside)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 mid = (under+outside)*.5f;
                    if (Covered(mid)) under = mid;
                    else outside = mid;
                }
                return outside;
            }

            void PutSpan(Vector3 a, Vector3 b)
            {
                Vector3 flat = Vector3.ProjectOnPlane(b-a,Vector3.up);
                if (flat.magnitude < .12f) return;
                int key = Mathf.FloorToInt((a.z+b.z)/40);
                if (!bySection.TryGetValue(key, out var modules))
                    bySection.Add(key, modules = new[] { new Stonework.RailSection(), new Stonework.RailSection() });
                Vector3 axis = flat.normalized, cross = Vector3.Cross(axis,Vector3.up);
                modules[0].Add(span, v => Vector3.LerpUnclamped(a,b,v.x+.5f) + cross*v.z + Vector3.up*(v.y-.06f), flat.magnitude);
                foreach (var end in new[] { a,b })
                {
                    if (returns.Any(p => (p-end).sqrMagnitude < .16f*.16f)) continue;
                    returns.Add(end);
                    Vector3 Place(Vector3 v) => end + axis*v.x + cross*v.z + Vector3.up*(v.y-.085f);
                    modules[0].Add(post, Place, 1, 1);
                    modules[1].Add(post, Place, 1, 0);
                }
            }

            void AddSection(Stonework.RailSection section, string name, Material material)
            {
                var mesh = section.Build(name);
                if (mesh.GetIndexCount(0) == 0)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                    return;
                }
                mesh = Stonework.SaveMesh(mesh, $"{Folder}/{name}.asset");
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            void CaptureLayout(string stage)
            {
                foreach (var view in layout.views)
                {
                    cam.fieldOfView = view.fov;
                    BuildNineHeavenTier1Review.Capture(cam, output, stage + "_" + view.id, view.position, view.target);
                }
            }
        }
    }
}
