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
    public static class BuildNineHeavenCodexFieldStonework
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";

        [MenuItem("Zaomeng/Nine Heavens/Build T2 T4 T6 T7 Codex Stonework Candidates")]
        public static void Run()
        {
            var failed = new List<int>();
            foreach (var tier in new[] { (2, "第二重"), (4, "第四重"), (6, "第六重"), (7, "第七重") })
            {
                try { Build(tier.Item1,tier.Item2); }
                catch (Exception exception) { failed.Add(tier.Item1); Debug.LogException(exception); }
            }

            if (failed.Count > 0) throw new InvalidOperationException("Stonework failed tiers " + string.Join(", ",failed));
        }

        static void Build(int tier,string title)
        {
            string path = $"{Kit}/Tier{tier}";
            string folder = path + "/CodexStoneworkCandidate";
            string target = folder + $"/Tier{tier}_CodexStoneworkCandidate.unity";
            var scene = EditorSceneManager.OpenScene(path + $"/Tier{tier}_ArtTrial.unity");
            if (!EditorSceneManager.SaveScene(scene,target)) throw new InvalidOperationException(target);
            var layout = JsonUtility.FromJson<Stonework.Layout>(File.ReadAllText(path + "/RouteLayout.json"));
            string output = Path.GetFullPath(Path.Combine(Application.dataPath,
                $"../../output/九重天写实概念/搭景参考包/{title}/Codex石作候选"));
            Directory.CreateDirectory(output);
            var cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam) cam = new GameObject("Stonework review camera").AddComponent<Camera>();
            cam.farClipPlane = 1200;
            Capture("Before");

            string prefix = $"T{tier}_Codex_";
            float repeat = tier == 7 ? 1.8f : 2.30f;
            Material paving = Stonework.Stone("Paving", repeat, folder,prefix);
            Material trim = Stonework.Stone("Trim", 1.1f, folder,prefix);
            Stonework.SetWalk("Trial Main",paving,trim,true,folder);
            Stonework.SetWalk("Trial Branch Walk",paving,trim,false,folder);

            var roots = scene.GetRootGameObjects();
            Stonework.DressSupportingCourses(roots,folder,tier == 7 ? trim : paving);
            const string oldLotus = Kit + "/Tier1/T1_10_LotusRail/T1_10_LotusRail.prefab";
            foreach (var old in roots.Where(go => go && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == oldLotus))
                UnityEngine.Object.DestroyImmediate(old);

            Mesh span = Stonework.ImportPiece("BalustradeSpan",new Vector3(1f,.93f,.37f),folder,prefix,-.05f);
            Mesh post = Stonework.ImportPiece("LotusPost",new Vector3(.41f,1.105f,.41f),folder,prefix);
            var pieces = new Dictionary<int, Stonework.RailSection>();
            var centers = new List<Vector3>();
            int spans = 0;
            foreach (var proxy in roots.Where(go => go && go.name == "Provisional parapet"))
            {
                Vector3 center = proxy.transform.position - Vector3.up*.39f;
                Vector3 half = proxy.transform.forward * proxy.transform.lossyScale.z*.5f;
                if (tier == 2 && Mathf.Abs(center.x + 46f) < 4f && center.z > 109f && center.z < 139f)
                {
                    // Leave the separate bridge and its proven guard envelope in place.
                    // Only the future abutment pass should rebuild this junction.
                    proxy.name = "T2 bridge guard envelope";
                    UnityEngine.Object.DestroyImmediate(proxy.GetComponent<BoxCollider>());
                    proxy.AddComponent<MeshCollider>().sharedMesh = proxy.GetComponent<MeshFilter>().sharedMesh;
                    proxy.GetComponent<MeshRenderer>().enabled = false;
                    continue;
                }
                UnityEngine.Object.DestroyImmediate(proxy);
                Vector3 a = center - half, b = center + half;
                Vector3 along = Vector3.ProjectOnPlane(b-a,Vector3.up);
                if (along.magnitude < .13f) continue;
                Vector3 lateral = Vector3.Cross(along.normalized,Vector3.up);

                int key = Mathf.FloorToInt(center.z/20);
                if (!pieces.TryGetValue(key,out var part)) pieces.Add(key, part = new Stonework.RailSection());
                part.Add(span, v => Vector3.LerpUnclamped(a,b,v.x+.5f)+lateral*v.z+Vector3.up*(v.y-.065f),
                    along.magnitude);
                spans++;
                foreach (Vector3 end in new[] { a,b })
                {
                    if (centers.Any(prev => (prev-end).sqrMagnitude < .17f*.17f)) continue;
                    centers.Add(end);
                    part.Add(post,v => end+along.normalized*v.x+lateral*v.z+Vector3.up*(v.y-.09f));
                }
            }
            if (spans == 0) throw new InvalidOperationException($"T{tier} has no fitted spans.");
            var root = new GameObject($"T{tier} carved field balustrades");
            foreach (var entry in pieces)
            {
                string name = $"T{tier}_FieldRails_{entry.Key:00}";
                Mesh mesh = Stonework.SaveMesh(entry.Value.Build(name),folder+"/"+name+".asset");
                var go = new GameObject(name);
                go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = trim;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            Physics.SyncTransforms();
            var report = new StringBuilder();
            report.AppendLine($"Fitted {spans} rail spans and {centers.Count} posts in {pieces.Count} mesh-collider sections.");
            bool pass = Stonework.Walk("Main",layout.road,report) & Stonework.Walk("Branch",layout.branch,report);
            report.AppendLine(pass ? "ALL PASS" : "FAILED");
            File.WriteAllText(Path.Combine(output,"通行验收.txt"),report.ToString());
            Debug.Log(report);
            if (!pass) throw new InvalidOperationException($"T{tier} field stonework traversal failed.");
            Capture("After");
            cam.transform.SetPositionAndRotation(layout.views[0].position,
                Quaternion.LookRotation(layout.views[0].target-layout.views[0].position));
            EditorSceneManager.SaveScene(scene,target);
            AssetDatabase.SaveAssets();

            void Capture(string phase)
            {
                foreach (var view in layout.views)
                {
                    cam.fieldOfView = view.fov;
                    BuildNineHeavenTier1Review.Capture(cam,output,phase+"_"+view.id,view.position,view.target);
                }
                Vector3 a = layout.road[1], b = layout.road[2];
                Vector3 side = Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(b-a,Vector3.up).normalized);
                cam.fieldOfView = 56;
                BuildNineHeavenTier1Review.Capture(cam,output,phase+"_Detail",
                    Vector3.Lerp(a,b,.42f)-side*.8f+Vector3.up*1.9f,
                    Vector3.Lerp(a,b,.52f)+side*1.65f+Vector3.up*.45f);
            }
        }
    }
}
