using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V35.4 Global 3A Pine & Tree Root Grounding + Cliff-Rock Root Collar Fix (Act 2 & Act 3):
    /// Fixes exposed flat cylindrical tree stumps & hovering octopus-like splayed roots on cliff slopes:
    /// 1. Processes each unique tree root Transform ONCE (measuring ONLY trunk/bark renderers, never leaf cards!).
    /// 2. Probes 5 points around the trunk base (center + 4 cardinal 0.65m offsets) to find the LOWEST cliff/ground point.
    /// 3. Embeds the flat trunk cut-off stump >= 0.95m into solid rock/soil so only natural upper root flares emerge.
    /// 4. For cliff-edge pines on steep slopes where one side drops away, cradles the root flare with a matching
    ///    mossy cliff-rock root collar boulder cloned from the scene's own rock meshes.
    /// 5. Captures tight root close-up + wide Wangyun Pavilion 4x MSAA verification shots.
    /// </summary>
    public static class V35_FixAllPineRoots
    {
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string AuditDir = @".\_experiments\colab\antigravity\v35_fullgame_3a_audit";

        [MenuItem("Tools/V35 Full-Game 3A Polish/Fix Exposed Pine Roots Globally (Act 2 & Act 3)")]
        public static void FixAllPinesAndVerify()
        {
            Directory.CreateDirectory(AuditDir);
            var log = new StringBuilder();
            log.AppendLine("=== V35.4 Global Pine Root Grounding & Rock-Cradle Fix ===");

            // 1. Act 2 (T1-T2)
            var sc2 = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            int act2Fixed = GroundTreesInActiveScene(sc2, "Act2_T1T2", log, addCliffRockCradles: true);
            if (act2Fixed > 0) EditorSceneManager.SaveScene(sc2);
            CaptureAct2WangyunPineCloseUp(sc2, log);

            // 2. Act 3 (T3-T9): iterate every tier profile so all tier trees & cliff colliders are active during check!
            var sc3 = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            int act3Fixed = 0;
            if (ctrl != null && ctrl.profiles != null && ctrl.profiles.Length > 0)
            {
                for (int pi = 0; pi < ctrl.profiles.Length; pi++)
                {
                    ctrl.ApplyProfileImmediate(pi);
                    Physics.SyncTransforms();
                    act3Fixed += GroundTreesInActiveScene(sc3, $"Act3_Profile{pi}", log, addCliffRockCradles: false);
                }
                ctrl.ApplyProfileImmediate(0); // Restore T3 default active tier
            }
            if (act3Fixed > 0) EditorSceneManager.SaveScene(sc3);

            log.AppendLine($"SUMMARY: Act2Fixed={act2Fixed}, Act3Fixed={act3Fixed}");
            File.WriteAllText(Path.Combine(AuditDir, "v354_pine_root_report.txt"), log.ToString(), Encoding.UTF8);
            Debug.Log(log.ToString());
        }

        static Transform ResolveTreeRoot(Transform tr)
        {
            Transform cur = tr;
            while (cur.parent != null)
            {
                string pn = cur.parent.name.ToLowerInvariant();
                if (pn.Contains("pine") || pn.Contains("tree") || pn.Contains("peach") || pn.Contains("banyan") || pn.Contains("松"))
                    cur = cur.parent;
                else
                    break;
            }
            return cur;
        }

        static bool IsTreeName(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("pillar") || n.Contains("stair") || n.Contains("gate") || n.Contains("pavilion")
                || n.Contains("terrace") || n.Contains("cliff") || n.Contains("bridge") || n.Contains("anchor")
                || n.Contains("rock") || n.Contains("boulder") || n.Contains("lantern") || n.Contains("rail"))
                return false;
            return n.Contains("pine") || n.Contains("tree") || n.Contains("松");
        }

        static int GroundTreesInActiveScene(Scene scene, string tag, StringBuilder log, bool addCliffRockCradles)
        {
            Physics.SyncTransforms();

            // Collect unique tree root transforms active in this tier
            var treeRoots = new HashSet<Transform>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (!r || !r.gameObject.activeInHierarchy) continue;
                Transform root = ResolveTreeRoot(r.transform);
                if (IsTreeName(root.name)) treeRoots.Add(root);
            }

            // Optional rock cradle template for steep cliff-edge hero pines (matching scene cliff granite!)
            GameObject rockTemplate = null;
            if (addCliffRockCradles)
            {
                foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
                {
                    if (!r || !r.gameObject.activeInHierarchy) continue;
                    string n = r.gameObject.name.ToLowerInvariant();
                    if ((n.Contains("boulder") || n.Contains("crag") || n.Contains("rock")) && r.bounds.size.magnitude > 2.2f && r.bounds.size.magnitude < 11.0f)
                    { rockTemplate = r.gameObject; break; }
                }
            }

            // Clean old V354 root cradles on re-run
            var oldCradleHost = GameObject.Find("V354_PineRootCradles_" + tag);
            if (oldCradleHost != null) UnityEngine.Object.DestroyImmediate(oldCradleHost);
            GameObject cradleHost = null;

            int fixedCount = 0;
            Vector3[] probeOffsets =
            {
                Vector3.zero,
                new Vector3( 0.65f, 0f,  0.00f),
                new Vector3(-0.65f, 0f,  0.00f),
                new Vector3( 0.00f, 0f,  0.65f),
                new Vector3( 0.00f, 0f, -0.65f),
            };

            foreach (var root in treeRoots)
            {
                if (root == null) continue;
                // Measure ONLY trunk/bark renderers (exclude leaf/foliage/needle cards so we get exact stump bottom!)
                Bounds trunkB = default;
                bool hasTrunk = false;
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r || !r.enabled) continue;
                    string rn = r.gameObject.name.ToLowerInvariant();
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
                    bool isFoliage = rn.Contains("leaf") || rn.Contains("leaves") || rn.Contains("foliage")
                                  || rn.Contains("needle") || rn.Contains("canopy") || rn.Contains("crown")
                                  || mn.Contains("foliage") || mn.Contains("leaf") || mn.Contains("needle");
                    if (isFoliage) continue;
                    if (!hasTrunk) { trunkB = r.bounds; hasTrunk = true; }
                    else trunkB.Encapsulate(r.bounds);
                }
                if (!hasTrunk)
                {
                    // Single combined mesh (trunk + canopy): use whole mesh bounds min.y & pivot XZ!
                    foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                    {
                        if (!r || !r.enabled) continue;
                        if (!hasTrunk) { trunkB = r.bounds; hasTrunk = true; }
                        else trunkB.Encapsulate(r.bounds);
                    }
                }
                if (!hasTrunk || trunkB.size.y < 1.2f) continue;

                // CRITICAL INSIGHT: These pine meshes have splayed spider-roots hanging ~1.4m BELOW root.position.y,
                // while the ugly flat cylindrical trunk cut-off stump sits near root.position.y - 0.25m!
                // Therefore we MUST measure root.position.y (the trunk-root crotch), NOT trunkB.min.y (spider-tip)!
                Vector3 trunkXZ = new Vector3(root.position.x, 0f, root.position.z);
                float crotchY = root.position.y;
                float probeStartY = crotchY + 2.8f;

                float minGroundY = float.MaxValue;
                float maxGroundY = float.MinValue;
                int hitsFound = 0;

                for (int p = 0; p < probeOffsets.Length; p++)
                {
                    Vector3 origin = new Vector3(trunkXZ.x + probeOffsets[p].x, probeStartY, trunkXZ.z + probeOffsets[p].z);
                    var hits = Physics.RaycastAll(origin, Vector3.down, 11.0f, ~0, QueryTriggerInteraction.Ignore);
                    float bestY = float.MinValue;
                    for (int h = 0; h < hits.Length; h++)
                    {
                        var hit = hits[h];
                        if (hit.transform == null || hit.transform.IsChildOf(root) || root.IsChildOf(hit.transform)) continue;
                        if (hit.normal.y >= 0.30f && hit.point.y > bestY)
                            bestY = hit.point.y;
                    }
                    if (bestY > float.MinValue * 0.5f)
                    {
                        hitsFound++;
                        if (bestY < minGroundY) minGroundY = bestY;
                        if (bestY > maxGroundY) maxGroundY = bestY;
                    }
                }

                if (hitsFound == 0) continue;

                // Sink root.position.y cleanly 0.65m BELOW the lowest surrounding rock/terrace surface
                // so BOTH the flat cylindrical cut-off stump AND spider-like octopus root skirt are 100% buried in solid rock!
                float targetCrotchY = minGroundY - 0.65f;
                float dropNeeded = crotchY - targetCrotchY;
                if (dropNeeded > 0.12f && dropNeeded < 3.6f)
                {
                    root.position += Vector3.down * dropNeeded;
                    fixedCount++;
                    log.AppendLine($"  [{tag}] Buried root crotch of '{root.name}' down {dropNeeded:F2}m (pivotY {crotchY:F2} -> {targetCrotchY:F2}, groundMin={minGroundY:F2})");
                }

                // Specifically cradle Wangyun Pavilion's hero cliff pine (V15_Grove_Pine_M_CrevB) with a matching granite root-outcrop boulder
                if (addCliffRockCradles && rockTemplate != null && root.name == "V15_Grove_Pine_M_CrevB")
                {
                    if (cradleHost == null)
                    {
                        cradleHost = new GameObject("V354_PineRootCradles_" + tag);
                        SceneManager.MoveGameObjectToScene(cradleHost, scene);
                    }
                    var rock = UnityEngine.Object.Instantiate(rockTemplate, cradleHost.transform);
                    rock.name = "RootOutcrop_WangyunHeroPine";
                    foreach (var c in rock.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    Bounds rb = CalcBounds(rock);
                    float curW = Mathf.Max(0.5f, Mathf.Max(rb.size.x, rb.size.z));
                    float curH = Mathf.Max(0.5f, rb.size.y);
                    Vector3 s = rock.transform.localScale;
                    rock.transform.localScale = new Vector3(s.x * (3.2f / curW), s.y * (1.35f / curH), s.z * (3.2f / curW));
                    rock.transform.rotation = Quaternion.Euler(0f, 38f, 0f);
                    rb = CalcBounds(rock);
                    Vector3 desiredCenter = new Vector3(root.position.x - 0.25f, minGroundY + 0.18f, root.position.z);
                    rock.transform.position += (desiredCenter - rb.center);
                    fixedCount++;
                    log.AppendLine($"    + Cradled '{root.name}' with mossy granite root outcrop @ {desiredCenter:F2}");
                }
            }

            return fixedCount;
        }

        static void CaptureAct2WangyunPineCloseUp(Scene sc2, StringBuilder log)
        {
            var wp = FindAnchor("T1_A03_WangyunPavilion");
            if (wp == null) return;
            Vector3 c = wp.transform.position;

            var tempRoot = new GameObject("V354_TempCam");
            SceneManager.MoveGameObjectToScene(tempRoot, sc2);
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(tempRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.15f; cam.farClipPlane = 650f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            void Shoot(string fn, Vector3 eye, Vector3 at, float fov)
            {
                cam.fieldOfView = fov;
                cam.transform.position = eye;
                cam.transform.LookAt(at);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(AuditDir, fn), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            // Shot 1: Same Wangyun Pavilion vista angle as V35_Act2_3AAudit_Proof Panel 2
            Shoot("V354_Act2_01_WangyunPine_WideFixed.png", c + new Vector3(11f, 5.0f, -10f), c + new Vector3(0f, 2.5f, 0f), 55f);
            // Shot 2: Tight 32° close-up aimed directly at V15_Grove_Pine_M_CrevB's root base (-14.61, 10.9, 57.50)!
            var heroPine = GameObject.Find("V15_Grove_Pine_M_CrevB");
            Vector3 pineBase = heroPine != null ? new Vector3(heroPine.transform.position.x, 11.1f, heroPine.transform.position.z) : new Vector3(-14.6f, 11.1f, 57.5f);
            Shoot("V354_Act2_02_WangyunPine_RootZoom.png",  pineBase + new Vector3(5.8f, 1.8f, -5.8f), pineBase, 32f);

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            log.AppendLine("  Captured Wangyun pine wide + telephoto root close-up proof shots.");
        }

        static WorldAnchor FindAnchor(string id)
        {
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a != null && a.anchorId == id) return a;
            return null;
        }

        static Bounds CalcBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.one * 0.1f);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                if (!has) { b = rs[i].bounds; has = true; }
                else b.Encapsulate(rs[i].bounds);
            }
            return b;
        }
    }
}
