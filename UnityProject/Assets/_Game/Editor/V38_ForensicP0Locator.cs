using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    public static class V38_ForensicP0Locator
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string OutFile = @"./_local_artifacts";

        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== V38.2 FORENSIC P0 DEFECT LOCATOR ===");

            // --- ACT 1 ---
            EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            sb.AppendLine("\n[ACT 1] S1 Water Surface Objects (y in -79..-75, z in -205..-182):");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                var c = r.bounds.center;
                if (c.y > -80f && c.y < -74.5f && c.z > -204f && c.z < -182f && c.x > -18f && c.x < -2f)
                    if (!r.name.Contains("桥") && !r.name.Contains("栏") && !r.name.Contains("柱"))
                        sb.AppendLine($"  {PathOf(r.transform)} | center={c:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
            }
            sb.AppendLine("[ACT 1] S3 Overhang & Floating Shards (near x:-3..7, y:-35..-26, z:-123..-114):");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                var c = r.bounds.center;
                if (r.bounds.Intersects(new Bounds(new Vector3(2f, -30.5f, -118.5f), new Vector3(11f, 9f, 10f))) && r.bounds.size.magnitude < 35f)
                    sb.AppendLine($"  {PathOf(r.transform)} | center={c:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
            }
            sb.AppendLine("[ACT 1] S4 Ghost Gate & Cauldron Renderers (near -12,-10,-96 r=8m):");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (Vector3.Distance(r.bounds.center, new Vector3(-12.2f, -10.5f, -96.5f)) < 8.5f && r.bounds.size.magnitude < 25f)
                    sb.AppendLine($"  {PathOf(r.transform)} | center={r.bounds.center:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
            }

            // --- ACT 2 ---
            EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            var byId2 = CollectAnchors();
            sb.AppendLine("\n[ACT 2] T1 Stone Lantern Floor Meshes (within 4m of 35.76, 28.08, 78.33):");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (Vector3.Distance(r.bounds.ClosestPoint(new Vector3(35.76f, 28.08f, 78.33f)), new Vector3(35.76f, 28.08f, 78.33f)) < 3.5f)
                    sb.AppendLine($"  {PathOf(r.transform)} | minY={r.bounds.min.y:F3} maxY={r.bounds.max.y:F3} center={r.bounds.center:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
            }
            if (byId2.TryGetValue("T1_A03_WangyunPavilion", out var aW))
            {
                // Shot 06 camera is at aW + (11, 5, -10) looking at aW + (0, 3.5, 2)
                Vector3 camPos = aW.transform.position + new Vector3(11f, 5f, -10f);
                sb.AppendLine($"[ACT 2] T1 Wangyun Shot 06 Right-Foreground Pole Candidates (near cam {camPos:F1}):");
                foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
                {
                    float d = Vector3.Distance(r.bounds.ClosestPoint(camPos), camPos);
                    if (d < 10f && r.bounds.size.y > 2.5f)
                        sb.AppendLine($"  d={d:F1}m | {PathOf(r.transform)} | pos={r.transform.position:F2} center={r.bounds.center:F2} size={r.bounds.size:F2}");
                }
            }
            if (byId2.TryGetValue("T2_A06_CliffGate", out var aCG))
            {
                sb.AppendLine($"[ACT 2] T2 CliffGate Sub-Renderers near {aCG.transform.position:F1}:");
                foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
                {
                    if (Vector3.Distance(r.bounds.center, aCG.transform.position + Vector3.up * 5f) < 12f && r.bounds.size.magnitude < 35f)
                        sb.AppendLine($"  {PathOf(r.transform)} | pos={r.transform.position:F2} center={r.bounds.center:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
                }
            }

            // --- ACT 3 ---
            EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            foreach (var p in ctrl.profiles) if (p?.tierRoot) p.tierRoot.SetActive(true);
            var byId3 = CollectAnchors();

            if (byId3.TryGetValue("T4_A03_BeaconPlinth", out var aT4))
            {
                sb.AppendLine($"\n[ACT 3] T4 Volcanic Objects near {aT4.transform.position:F1} (Shot 11):");
                foreach (var r in ctrl.profiles[1].tierRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (Vector3.Distance(r.bounds.center, aT4.transform.position + new Vector3(0, 3, 4)) < 20f && r.bounds.size.magnitude < 30f)
                        sb.AppendLine($"  {PathOf(r.transform)} | center={r.bounds.center:F2} size={r.bounds.size:F2} | mats={Mats(r)}");
                }
            }
            if (byId3.TryGetValue("T5_A02_ShelterPavilion", out var aT5))
            {
                sb.AppendLine($"[ACT 3] T5 Left Stair Tower Base (Shot 12, near {aT5.transform.position + new Vector3(-7, 0, 4):F1}):");
                foreach (var r in ctrl.profiles[2].tierRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (Vector3.Distance(r.bounds.center, aT5.transform.position + new Vector3(-6f, -1f, 3f)) < 16f && r.bounds.size.magnitude < 30f)
                        sb.AppendLine($"  {PathOf(r.transform)} | minY={r.bounds.min.y:F2} center={r.bounds.center:F2} size={r.bounds.size:F2}");
                }
            }
            if (byId3.TryGetValue("T8_A02_OctagonHubP03", out var aT8))
            {
                sb.AppendLine($"[ACT 3] T8 BridgeUnderWall & Gallery Underside (Shot 16, around {aT8.transform.position:F1}):");
                foreach (var r in ctrl.profiles[5].tierRoot.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("underwall") || n.Contains("buttress") || n.Contains("wall") || n.Contains("pier") || n.Contains("cliff") || n.Contains("boulder"))
                        if (Vector3.Distance(r.bounds.center, aT8.transform.position) < 35f)
                            sb.AppendLine($"  {PathOf(r.transform)} | min={r.bounds.min:F2} max={r.bounds.max:F2} | mats={Mats(r)}");
                }
            }

            File.WriteAllText(OutFile, sb.ToString());
            Debug.Log("V38_FORENSIC_DONE");
        }

        static string PathOf(Transform t)
        {
            var s = new Stack<string>();
            while (t != null) { s.Push(t.name); t = t.parent; }
            return string.Join("/", s);
        }
        static string Mats(Renderer r) => string.Join(",", r.sharedMaterials.Where(m => m).Select(m => $"{m.name}[{AssetDatabase.GetAssetPath(m)}]"));
        static Dictionary<string, WorldAnchor> CollectAnchors()
        {
            var d = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a && !string.IsNullOrEmpty(a.anchorId)) d[a.anchorId] = a;
            return d;
        }
    }
}
