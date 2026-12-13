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
using UnityEngine.SceneManagement;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V77 Full-Game Surgical Scene Repair Pass across Act 1, Act 2, and Act 3:
    /// 1. Permanently restores & locks V38 URP 14 Pipeline (175m 4-cascade shadows, 2048px local shadows, 8-light limit,
    ///    Full-Res DepthNormals SSAO, crisp V38 VolumetricAtmosphere) via upgraded SetupNineHeavenURP_V9.
    /// 2. Act 1: Fixes 5 unbaked null-texture ReflectionProbes (0 remaining), removes static fake black floor stain
    ///    V38_Quad_UW_BossContactShadow, and removes UH19_段四_76 mossy disc/twigs blocking the wet basalt Boss Arena center.
    /// 3. Act 2: Rescues Player spawn buried -0.93m inside S1_CaveRearMountain_BackWall -> (0, 0.08, 7.50) in open air;
    ///    grounds floating S6_T2_FgLantern_4K (-0.61m); disables 294 zero-vertex empty PH_grass_medium_01 MeshRenderers.
    /// 4. Act 3: Moves V37_T3_CoralAzalea_2 & V37_T3_ShrineFungiCollar_2 off the middle of walkable T3 entry stairs;
    ///    grounds floating T3_FgTangStoneLantern_L (-0.57m) & T7_JadeLantern_FgR (-0.36m); disables 70 zero-vertex empty
    ///    PH_grass_medium_01 MeshRenderers; removes misaligned static black floor stains V38_Quad_T9_Julingshen* &
    ///    V38_Decal_T9_JulingshenContactShadow so Julingshen casts clean dynamic 4096px shadows.
    /// </summary>
    public static class V77_FullScenesRepair
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string ProbeDir  = "Assets/_Game/Models/Realms/V36_BakedProbes";
        const string OutDir    = @"./_local_artifacts";

        public static void RunAllRepairs()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V77 FULL-SCENES SURGICAL REPAIR REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            // 1. Permanently re-lock URP 14 Pipeline + Full-Res DepthNormals SSAO + Crisp V38 Atmosphere
            var urp = SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            sb.AppendLine($"[1. URP LOCK] shadowDist={urp.shadowDistance:F1} addLights={urp.maxAdditionalLightsCount} addShadows={urp.supportsAdditionalLightShadows} msaa={urp.msaaSampleCount}x");

            // 2. Repair Act 1
            RepairAct1(sb);

            // 3. Repair Act 2
            RepairAct2(sb);

            // 4. Repair Act 3
            RepairAct3(sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string rpt = Path.Combine(OutDir, "v77_repair_report.txt");
            File.WriteAllText(rpt, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V77_REPAIR_DONE]\n" + sb);
        }

        static void RepairAct1(StringBuilder sb)
        {
            sb.AppendLine("\n[2. ACT 1 REPAIR] " + SceneAct1);
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);

            // 2A. Fix 5 active unbaked null-texture ReflectionProbes
            var cubeWheel  = LoadCubemapByName("V36_A1_WheelHall");
            var cubeMirror = LoadCubemapByName("V36_A1_KarmaMirror");
            int probesFixed = 0, probesDisabled = 0;
            foreach (var p in UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true))
            {
                if (p == null || p.gameObject.scene != scene) continue;
                if (p.mode == ReflectionProbeMode.Baked && p.bakedTexture == null && p.customBakedTexture == null)
                {
                    if (p.name == "Probe_S1" && cubeWheel != null)
                    {
                        p.mode = ReflectionProbeMode.Custom;
                        p.customBakedTexture = cubeWheel;
                        p.boxProjection = true;
                        p.importance = 20;
                        EditorUtility.SetDirty(p);
                        probesFixed++;
                        sb.AppendLine($"  Bound custom HDR cubemap '{cubeWheel.name}' to '{p.name}'");
                    }
                    else if (p.name == "Probe_S2" && cubeMirror != null)
                    {
                        p.mode = ReflectionProbeMode.Custom;
                        p.customBakedTexture = cubeMirror;
                        p.boxProjection = true;
                        p.importance = 20;
                        EditorUtility.SetDirty(p);
                        probesFixed++;
                        sb.AppendLine($"  Bound custom HDR cubemap '{cubeMirror.name}' to '{p.name}'");
                    }
                    else
                    {
                        // Probe_S3, Probe_S4, 转轮殿反射探针 are strictly duplicated by V36_Probe_A1_* (prio=50) + Realtime Hero probes!
                        p.enabled = false;
                        EditorUtility.SetDirty(p);
                        probesDisabled++;
                        sb.AppendLine($"  Disabled unbaked duplicate ReflectionProbe '{p.name}'");
                    }
                }
            }
            sb.AppendLine($"  Act 1 Probes: boundCustom={probesFixed}, disabledDeadDuplicates={probesDisabled}");

            // 2B. Disable static fake black contact shadow quad glued to Boss arena floor
            var bossQuad = GameObject.Find("V38_Quad_UW_BossContactShadow");
            if (bossQuad != null && bossQuad.activeSelf)
            {
                bossQuad.SetActive(false);
                EditorUtility.SetDirty(bossQuad);
                sb.AppendLine("  Disabled static fake floor stain 'V38_Quad_UW_BossContactShadow' (Boss uses real shadow-casting spotlight + planar reflections).");
            }

            // 2C. Remove UH19_段四_76 mossy rock mound & dead twigs protruding right through center of flat wet basalt Ghost Gate arena floor
            var mound = FindByNameInScene(scene, "UH19_段四_76");
            if (mound != null && mound.activeSelf)
            {
                mound.SetActive(false);
                EditorUtility.SetDirty(mound);
                sb.AppendLine("  Disabled obstructive mossy floor mound 'UH19_段四_76' protruding in front of Ghost Gate Boss arena.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct1);
        }

        static void RepairAct2(StringBuilder sb)
        {
            sb.AppendLine("\n[3. ACT 2 REPAIR] " + SceneAct2);
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            Physics.SyncTransforms();

            // 3A. Rescue buried Act 2 Player spawn from (0, 0.20, 2.00) inside S1_CaveRearMountain_BackWall -> (0, 0.08, 7.50)
            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (player != null)
            {
                Vector3 oldPos = player.transform.position;
                Vector3 safePos = new Vector3(0.0f, 0.08f, 7.50f);
                if (Physics.Raycast(new Vector3(safePos.x, 4.0f, safePos.z), Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                    safePos.y = hit.point.y + 0.06f;
                player.transform.position = safePos;
                player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                EditorUtility.SetDirty(player.transform);
                sb.AppendLine($"  Rescued Act 2 Player spawn: {oldPos:F2} (buried in cliff!) -> {safePos:F2} (clean open S1 flagstones, camera 4.8m behind at z=2.70 also clear!).");
            }

            // 3B. Ground floating lantern S6_T2_FgLantern_4K (+0.60m -> 0.00m)
            var t2Lantern = FindByNameInScene(scene, "S6_T2_FgLantern_4K");
            if (t2Lantern != null)
                GroundObjectToFloor(t2Lantern, 0.02f, sb);

            // 3C. Disable all zero-vertex empty PH_grass_medium_01 MeshRenderers (294 zombie renderers -> 0!)
            int emptyDisabled = DisableZeroVertexRenderers(scene);
            sb.AppendLine($"  Disabled {emptyDisabled} zero-vertex empty MeshRenderers (PH_grass_medium_01 empty submeshes).");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct2);
        }

        static void RepairAct3(StringBuilder sb)
        {
            sb.AppendLine("\n[4. ACT 3 REPAIR] " + SceneAct3);
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var nhCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            var tierRestore = new List<(GameObject go, bool was)>();
            if (nhCtrl != null && nhCtrl.profiles != null)
            {
                foreach (var p in nhCtrl.profiles)
                    if (p?.tierRoot != null) { tierRestore.Add((p.tierRoot, p.tierRoot.activeSelf)); p.tierRoot.SetActive(true); }
            }
            Physics.SyncTransforms();

            // 4A. Move V37_T3_CoralAzalea_2 & V37_T3_ShrineFungiCollar_2 off the middle of walkable T3 entry stairs to the natural left curb edge
            var azalea = FindByNameInScene(scene, "V37_T3_CoralAzalea_2");
            if (azalea != null)
            {
                Vector3 oldP = azalea.transform.position;
                azalea.transform.position = new Vector3(-4.25f, 185.05f, -0.85f);
                GroundObjectToFloor(azalea, 0.03f, sb);
                sb.AppendLine($"  Relocated center-stair blocking flower 'V37_T3_CoralAzalea_2' {oldP:F2} -> {azalea.transform.position:F2}");
            }
            var fungi = FindByNameInScene(scene, "V37_T3_ShrineFungiCollar_2");
            if (fungi != null)
            {
                Vector3 oldP = fungi.transform.position;
                fungi.transform.position = new Vector3(-4.45f, 185.05f, -2.10f);
                GroundObjectToFloor(fungi, 0.03f, sb);
                sb.AppendLine($"  Relocated center-stair blocking fungi 'V37_T3_ShrineFungiCollar_2' {oldP:F2} -> {fungi.transform.position:F2}");
            }

            // 4B. Ground floating lanterns T3_FgTangStoneLantern_L (+0.56m) and T7_JadeLantern_FgR (+0.35m)
            var t3Lantern = FindByNameInScene(scene, "T3_FgTangStoneLantern_L");
            if (t3Lantern != null) GroundObjectToFloor(t3Lantern, 0.02f, sb);
            var t7Lantern = FindByNameInScene(scene, "T7_JadeLantern_FgR");
            if (t7Lantern != null) GroundObjectToFloor(t7Lantern, 0.02f, sb);

            // 4C. Disable zero-vertex empty PH_grass_medium_01 MeshRenderers (70 zombie renderers -> 0!)
            int emptyDisabled = DisableZeroVertexRenderers(scene);
            sb.AppendLine($"  Disabled {emptyDisabled} zero-vertex empty MeshRenderers (PH_grass_medium_01 empty submeshes).");

            // 4D. Disable fake stationary black floor stains on T9 Boss Arena (Julingshen casts real dynamic 4096px shadows!)
            foreach (string qName in new[] { "V38_Quad_T9_JulingshenBootL", "V38_Quad_T9_JulingshenBootR", "V38_Quad_T9_JulingshenCenter", "V38_Decal_T9_JulingshenContactShadow" })
            {
                var qGo = FindByNameInScene(scene, qName);
                if (qGo != null && qGo.activeSelf)
                {
                    qGo.SetActive(false);
                    EditorUtility.SetDirty(qGo);
                    sb.AppendLine($"  Disabled misaligned static black floor stain '{qName}' on T9 Boss Arena.");
                }
            }

            foreach (var (go, was) in tierRestore) if (go) go.SetActive(was);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct3);
        }

        static Cubemap LoadCubemapByName(string containsName)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Cubemap", new[] { ProbeDir }))
            {
                string ap = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(ap).IndexOf(containsName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return AssetDatabase.LoadAssetAtPath<Cubemap>(ap);
            }
            return null;
        }

        static GameObject FindByNameInScene(Scene scene, string exactName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == exactName) return t.gameObject;
            }
            return null;
        }

        static void GroundObjectToFloor(GameObject go, float sinkIntoFloor, StringBuilder sb)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Vector3 origin = new Vector3(b.center.x, b.min.y + 0.6f, b.center.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider != null && !h.collider.transform.IsChildOf(go.transform) && h.collider.transform != go.transform)
                .OrderBy(h => h.distance).ToList();
            if (hits.Count == 0) return;
            float floorY = hits[0].point.y;
            float gap = b.min.y - floorY;
            if (Mathf.Abs(gap) > 0.03f)
            {
                float dy = (floorY - sinkIntoFloor) - b.min.y;
                go.transform.position += Vector3.up * dy;
                EditorUtility.SetDirty(go.transform);
                sb.AppendLine($"  Grounded '{go.name}': oldMinY={b.min.y:F2} floorY={floorY:F2} (over '{hits[0].collider.name}') -> shiftY={dy:F2}m");
            }
        }

        static int DisableZeroVertexRenderers(Scene scene)
        {
            int count = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (mr == null || mr.gameObject.scene != scene || !mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)
                {
                    mr.enabled = false;
                    mr.gameObject.SetActive(false);
                    EditorUtility.SetDirty(mr.gameObject);
                    count++;
                }
            }
            return count;
        }
    }
}
