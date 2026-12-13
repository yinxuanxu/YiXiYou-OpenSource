using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    public static class V38_0_SceneDefectSurvey
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string OutDir = @"./_local_artifacts";

        public static void RunSurvey()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V38.0 FULL SCENE DEFECT & ARCHITECTURE SURVEY ===");

            SurveyAct1(sb);
            SurveyAct2(sb);
            SurveyAct3(sb);

            File.WriteAllText(Path.Combine(OutDir, "survey.txt"), sb.ToString());
            Debug.Log("V38_SURVEY_DONE");
        }

        static void DumpNonUrpShaders(StringBuilder sb)
        {
            var bad = new Dictionary<string, List<string>>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                if (!r || !r.gameObject.activeInHierarchy) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !m.shader) continue;
                    string sn = m.shader.name;
                    bool isUrp = sn.Contains("Universal") || sn.Contains("URP") || sn.Contains("Particles") || sn.Contains("Sprite") || sn.Contains("UI") || sn.Contains("Shader Graphs") || sn.Contains("TextMeshPro") || sn.Contains("Hidden/") || sn.Contains("Decal");
                    if (!isUrp)
                    {
                        string key = $"{sn} :: {AssetDatabase.GetAssetPath(m)}";
                        if (!bad.TryGetValue(key, out var list)) { list = new List<string>(); bad[key] = list; }
                        if (list.Count < 4) list.Add(GetPath(r.transform));
                    }
                }
            }
            sb.AppendLine($"  Non-URP / Legacy Shader Materials Active ({bad.Count}):");
            foreach (var kv in bad)
                sb.AppendLine($"    {kv.Key} -> [{string.Join(", ", kv.Value)}]");
        }

        static void DumpVolumes(StringBuilder sb)
        {
            foreach (var v in UnityEngine.Object.FindObjectsOfType<Volume>(true))
            {
                string profPath = v.sharedProfile ? AssetDatabase.GetAssetPath(v.sharedProfile) : "NULL";
                sb.AppendLine($"  Volume: {GetPath(v.transform)} | global={v.isGlobal} prio={v.priority} weight={v.weight} active={v.gameObject.activeInHierarchy} | prof={profPath}");
            }
        }

        static void DumpNear(StringBuilder sb, string label, Vector3 center, float radius, int maxItems = 35)
        {
            sb.AppendLine($"  -- Objects near {label} {center:F1} (r={radius}m) --");
            var hits = new List<(float dist, Renderer r)>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (!r || !r.enabled) continue;
                float d = Vector3.Distance(r.bounds.ClosestPoint(center), center);
                if (d <= radius) hits.Add((d, r));
            }
            foreach (var h in hits.OrderBy(x => x.dist).Take(maxItems))
            {
                var matNames = h.r.sharedMaterials.Where(m => m).Select(m => $"{m.name}({m.shader.name})");
                sb.AppendLine($"    d={h.dist:F1}m | {GetPath(h.r.transform)} | pos={h.r.transform.position:F1} | bCenter={h.r.bounds.center:F1} bSize={h.r.bounds.size:F1} | mats={string.Join(",", matNames)}");
            }
        }

        static void SurveyAct1(StringBuilder sb)
        {
            sb.AppendLine("\n========== ACT 1: Underworld_URP_Candidate ==========");
            EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            DumpVolumes(sb);
            DumpNonUrpShaders(sb);

            // Water / River / Naihe objects
            sb.AppendLine("  -- Water / River / Ice / Bridge / Gate / Boss / Player --");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("river") || n.Contains("naihe") || n.Contains("ghostgate") || n.Contains("cauldron") || n.Contains("rune") || n.Contains("circle") || n.Contains("ring") || n.Contains("altar") || n.Contains("karma"))
                {
                    if (!r.gameObject.activeInHierarchy) continue;
                    var mats = string.Join(",", r.sharedMaterials.Where(m => m).Select(m => $"{m.name}[{AssetDatabase.GetAssetPath(m)}|{m.shader.name}]"));
                    sb.AppendLine($"    {GetPath(r.transform)} | center={r.bounds.center:F2} size={r.bounds.size:F2} | {mats}");
                }
            }

            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo) sb.AppendLine($"  Player in scene: {GetPath(pGo.transform)} pos={pGo.transform.position:F2}");

            DumpNear(sb, "S1_NaiheRiver", new Vector3(-10f, -74.5f, -188f), 14f, 20);
            DumpNear(sb, "S3_KarmaOverhang", new Vector3(-1.5f, -31.5f, -119f), 12f, 25);
            DumpNear(sb, "S4_BossArena", new Vector3(-16.6f, -11.5f, -96.5f), 14f, 25);

            // Inspect Boss Prefab materials
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab");
            if (bossPrefab)
            {
                sb.AppendLine("  -- Act 1 Boss Prefab Materials --");
                foreach (var r in bossPrefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m) sb.AppendLine($"    {r.name} -> {m.name} ({AssetDatabase.GetAssetPath(m)}) shader={m.shader.name}");
            }
        }

        static void SurveyAct2(StringBuilder sb)
        {
            sb.AppendLine("\n========== ACT 2: NineHeaven_V6_T1_J1_T2 ==========");
            EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            DumpVolumes(sb);
            DumpNonUrpShaders(sb);

            var anchors = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            sb.AppendLine("  -- Act 2 WorldAnchors --");
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true).OrderBy(x => x.anchorId))
            {
                anchors[a.anchorId] = a;
                sb.AppendLine($"    {a.anchorId} @ {a.transform.position:F2}");
            }

            // Dump all stone lanterns in Act 2 to pinpoint the exact T1 lantern from user's screenshot!
            sb.AppendLine("  -- T1 Lanterns & Pillars --");
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("lantern") || n.Contains("shrine") || n.Contains("lamp") || n.Contains("pillar"))
                {
                    if (r.bounds.center.z < 120f)
                        sb.AppendLine($"    {GetPath(r.transform)} | pos={r.transform.position:F2} bCenter={r.bounds.center:F2} bMinY={r.bounds.min.y:F2} bSize={r.bounds.size:F2}");
                }
            }

            if (anchors.TryGetValue("T1_A01_Start", out var aStart))
                DumpNear(sb, "T1_A01_Start", aStart.transform.position, 22f, 35);
            if (anchors.TryGetValue("T1_A04_FirstSkyGate", out var aGate))
                DumpNear(sb, "T1_FirstSkyGate_LeftCliff", aGate.transform.position + new Vector3(-9f, 4f, -9f), 14f, 20);
            if (anchors.TryGetValue("T1_A03_WangyunPavilion", out var aWang))
                DumpNear(sb, "T1_Wangyun_CamZone", aWang.transform.position + new Vector3(8f, 4f, -6f), 16f, 25);
            if (anchors.TryGetValue("T2_A02_BridgeHead", out var aBr))
                DumpNear(sb, "T2_BridgeHead", aBr.transform.position, 18f, 25);
            if (anchors.TryGetValue("T2_A06_CliffGate", out var aCG))
                DumpNear(sb, "T2_CliffGate", aCG.transform.position, 16f, 25);
        }

        static void SurveyAct3(StringBuilder sb)
        {
            sb.AppendLine("\n========== ACT 3: NineHeaven_V6_T3_to_T9_URP ==========");
            EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            DumpVolumes(sb);

            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (ctrl != null && ctrl.profiles != null)
            {
                sb.AppendLine($"  -- RealmController Profiles ({ctrl.profiles.Length}) --");
                for (int i = 0; i < ctrl.profiles.Length; i++)
                {
                    var p = ctrl.profiles[i];
                    if (p?.tierRoot != null) p.tierRoot.SetActive(true);
                    sb.AppendLine($"    [{i}] {p.tierId} | root={(p.tierRoot ? p.tierRoot.name : "null")} @ {(p.tierRoot ? p.tierRoot.transform.position.ToString("F1") : "-")} | sunInt={p.keySunIntensity:F2} euler={p.keySunEuler:F0} exp={p.postExposure:F2} bloom={p.bloomIntensity:F2}/{p.bloomThreshold:F2} aerialMax={p.aerialMax:F2} sunScat={p.sunScatterStrength:F2} hFogMax={p.heightFogMax:F2} sky={(p.skyboxMat ? p.skyboxMat.name : "null")}");
                }
            }

            DumpNonUrpShaders(sb);

            var anchors = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            sb.AppendLine("  -- Act 3 WorldAnchors --");
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true).OrderBy(x => x.anchorId))
            {
                anchors[a.anchorId] = a;
                sb.AppendLine($"    {a.anchorId} @ {a.transform.position:F2}");
            }

            if (anchors.TryGetValue("Z3_A02_ElderShrine", out var aT3))
                DumpNear(sb, "T3_LeftCliff_NearCam", aT3.transform.position + new Vector3(-9f, 4f, -8f), 15f, 20);
            if (anchors.TryGetValue("T4_A02_BeaconPlaza", out var aT4))
                DumpNear(sb, "T4_BeaconPlaza", aT4.transform.position, 32f, 30);
            if (anchors.TryGetValue("T5_A02_ShelterPavilion", out var aT5))
                DumpNear(sb, "T5_ShelterPavilion", aT5.transform.position, 20f, 25);
            if (anchors.TryGetValue("T6_A02_ThunderAltar", out var aT6))
                DumpNear(sb, "T6_ThunderAltar", aT6.transform.position, 32f, 30);
            else if (anchors.TryGetValue("T6_A01_StormEntry", out var aT6e))
                DumpNear(sb, "T6_StormEntry", aT6e.transform.position, 32f, 30);
            if (anchors.TryGetValue("Z7_A02_MoonScreen", out var aT7))
                DumpNear(sb, "T7_MoonScreen", aT7.transform.position, 20f, 28);
            if (anchors.TryGetValue("T8_A02_OctagonHub", out var aT8))
                DumpNear(sb, "T8_OctagonHub", aT8.transform.position, 24f, 25);
            if (anchors.TryGetValue("T9_A04_BossArena", out var aT9))
                DumpNear(sb, "T9_BossArena", aT9.transform.position, 35f, 25);
        }

        static string GetPath(Transform t)
        {
            var stack = new Stack<string>();
            while (t != null) { stack.Push(t.name); t = t.parent; }
            return string.Join("/", stack);
        }
    }
}
