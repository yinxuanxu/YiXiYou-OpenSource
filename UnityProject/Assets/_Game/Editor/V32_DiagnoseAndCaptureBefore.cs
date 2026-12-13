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

namespace Zaomeng.EditorTools
{
    public static class V32_DiagnoseAndCaptureBefore
    {
        const string OutDir = @".\_experiments\colab\antigravity\v25_overnight_3a\v32_diag";
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        public static void RunDiagnostic()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V32 FULL DIAGNOSTIC REPORT ===");

            try
            {
                DiagnoseAct2BlackShards(sb);
                DiagnoseAct1MirrorAndOpening(sb);
                CaptureAct3BeforeShots(sb);
            }
            catch (Exception ex)
            {
                sb.AppendLine("EXCEPTION: " + ex);
                Debug.LogError("[V32_Diag] " + ex);
            }

            string logPath = Path.Combine(OutDir, "v32_diag_report.txt");
            File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V32_Diag] Saved report -> " + logPath);
        }

        public static void RunAct2RayDiagOnly()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            DiagnoseAct2BlackShards(sb);
            string logPath = Path.Combine(OutDir, "v32_act2_blackshards_diag.txt");
            File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V32_Diag] Saved Act2 ray diag -> " + logPath);
        }

        static void DiagnoseAct2BlackShards(StringBuilder sb)
        {
            sb.AppendLine("\n--- [ACT 2: NineHeaven_V6_T1_J1_T2.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            // Replicate exact WukongV4CandidateImporterEditor staging at Anchor_T2_A02_BridgeHead
            Vector3 stagePos = new Vector3(24.65f, 34.56f, 145.38f);
            Quaternion stageRot = Quaternion.identity;
            var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
            if (bridgeAnchor != null)
            {
                Vector3 anchorPos = bridgeAnchor.transform.position;
                Vector3 bestStage = anchorPos;
                float bestScore = float.MaxValue;
                for (float dx = -4.5f; dx <= 4.5f; dx += 0.9f)
                {
                    for (float dz = -4.5f; dz <= 4.5f; dz += 0.9f)
                    {
                        Vector3 p0 = anchorPos + new Vector3(dx, 3.0f, dz);
                        if (!Physics.Raycast(p0, Vector3.down, out RaycastHit hc, 10f)) continue;
                        Vector3[] dirs = { new Vector3(1.6f, 0, 0), new Vector3(-1.6f, 0, 0), new Vector3(0, 0, 1.6f), new Vector3(0, 0, -1.6f) };
                        float maxDiff = 0f;
                        bool allHit = true;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (!Physics.Raycast(hc.point + dirs[k] + Vector3.up * 2.5f, Vector3.down, out RaycastHit hn, 8f)) { allHit = false; break; }
                            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(hn.point.y - hc.point.y));
                        }
                        if (!allHit || maxDiff > 0.30f) continue;
                        var obs = Physics.OverlapSphere(hc.point + Vector3.up * 1.45f, 0.95f);
                        int solidObs = 0;
                        foreach (var col in obs) if (col != null && !col.isTrigger) solidObs++;
                        if (solidObs > 0) continue;
                        float wideDiff = maxDiff;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (Physics.Raycast(hc.point + dirs[k] * 1.5f + Vector3.up * 2.5f, Vector3.down, out RaycastHit hw, 8f))
                                wideDiff = Mathf.Max(wideDiff, Mathf.Abs(hw.point.y - hc.point.y));
                            else wideDiff += 2.0f;
                        }
                        float score = wideDiff * 15f + maxDiff * 25f + Mathf.Sqrt(dx * dx + dz * dz) * 0.15f;
                        if (score < bestScore) { bestScore = score; bestStage = hc.point; }
                    }
                }
                stagePos = bestStage;
                // Exact match to WukongV4CandidateImporterEditor: FindObjectOfType<Light>() returns a Point light, so stageRot stays Quaternion.identity (+Z)!
                stageRot = Quaternion.identity;
                Vector3 centerProbe = stagePos - (stageRot * Vector3.right) * 2.2f + Vector3.up * 2.5f;
                if (Physics.Raycast(centerProbe, Vector3.down, out RaycastHit hcRoad, 10f))
                    stagePos = hcRoad.point;
            }
            sb.AppendLine($"Exact FinalV6 staged pos={stagePos} rotEuler={stageRot.eulerAngles} fwd={stageRot * Vector3.forward}");

            // Set up exact FinalV6_02 FaceTrio camera (looking along -Z from in front of Wukong's face!)
            var camGO = new GameObject("V32_DiagCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 600f;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Vector3 fwd = (stageRot * Vector3.forward).normalized;
            Vector3 right = (stageRot * Vector3.right).normalized;
            Vector3 faceCenter = stagePos + Vector3.up * 1.56f;
            // Capture 1: Exact FaceTrio backdrop angle (looking -Z at cliff behind Wukong's head!)
            cam.transform.position = faceCenter + fwd * 0.56f + right * 0.065f - Vector3.up * 0.035f;
            cam.transform.LookAt(faceCenter, Vector3.up);
            RenderToFile(cam, Path.Combine(OutDir, "V32_BEFORE_T1T2_FaceTrioBackdrop.png"), 1280, 720);

            // Capture 2: Wider 01_Idle framing (shows whole cliff + floating black shards clearly!)
            cam.fieldOfView = 45f;
            cam.transform.position = stagePos + fwd * 3.1f + Vector3.up * 1.35f + right * 0.35f;
            cam.transform.LookAt(stagePos + Vector3.up * 1.15f, Vector3.up);
            RenderToFile(cam, Path.Combine(OutDir, "V32_BEFORE_T1T2_IdleBackdrop.png"), 1280, 720);

            // Restore FaceTrio angle for surgical raycasting of the EXACT black polygons on the right cliff!
            cam.fieldOfView = 38f;
            cam.transform.position = faceCenter + fwd * 0.56f + right * 0.065f - Vector3.up * 0.035f;
            cam.transform.LookAt(faceCenter, Vector3.up);

            // Add temporary MeshColliders to ALL non-colliding foliage/cliffs in frustum to raycast EVERY SINGLE PIXEL IN THE FRAME!
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var tempCols = new List<Collider>();
            var frustumHits = new List<(float dist, string path, string mesh, string mat, string shader, float cutoff, string tex, string vpPos, Bounds b)>();
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled || !GeometryUtility.TestPlanesAABB(planes, mr.bounds)) continue;
                float d = Vector3.Distance(cam.transform.position, mr.bounds.center);
                if (d > 140f) continue;
                Vector3 vp = cam.WorldToViewportPoint(mr.bounds.center);
                if (vp.z <= 0) continue;
                var mf = mr.GetComponent<MeshFilter>();
                string mName = (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null";
                var m0 = (mr.sharedMaterials != null && mr.sharedMaterials.Length > 0) ? mr.sharedMaterials[0] : null;
                string matName = m0 ? m0.name : "null";
                string shName = (m0 && m0.shader) ? m0.shader.name : "null";
                float cut = (m0 && m0.HasProperty("_Cutoff")) ? m0.GetFloat("_Cutoff") : -1f;
                Texture tx = m0 ? (m0.HasProperty("_MainTex") ? m0.GetTexture("_MainTex") : (m0.HasProperty("_BaseMap") ? m0.GetTexture("_BaseMap") : null)) : null;
                string txName = tx ? tx.name : "none";
                string fullPath = GetPath(mr.transform);
                frustumHits.Add((d, fullPath, mName, matName, shName, cut, txName, $"({vp.x:F2},{vp.y:F2},z={vp.z:F1})", mr.bounds));

                if (mf && mf.sharedMesh && mr.GetComponent<Collider>() == null && d < 95f)
                {
                    var mc = mr.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    tempCols.Add(mc);
                }
            }
            Physics.SyncTransforms();

            sb.AppendLine("\n[RAYCAST GRID ON IDLE BACKDROP UPPER-HALF & RIGHT-HALF]:");
            var rayHitCount = new Dictionary<string, (int count, float minDist, string mat, string sh, string tex, string mesh)>();
            for (int gy = 4; gy <= 11; gy++)
            {
                float vy = gy / 12.0f;
                for (int gx = 3; gx <= 15; gx++)
                {
                    float vx = gx / 16.0f;
                    Ray r = cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
                    var hits = Physics.RaycastAll(r, 140f);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    foreach (var h in hits.Take(3))
                    {
                        var mr = h.collider.GetComponent<MeshRenderer>();
                        if (!mr) continue;
                        string key = GetPath(mr.transform);
                        var m0 = mr.sharedMaterial;
                        var mf = mr.GetComponent<MeshFilter>();
                        string sh = (m0 && m0.shader) ? m0.shader.name : "null";
                        Texture tx = m0 ? (m0.HasProperty("_MainTex") ? m0.GetTexture("_MainTex") : (m0.HasProperty("_BaseMap") ? m0.GetTexture("_BaseMap") : null)) : null;
                        if (rayHitCount.TryGetValue(key, out var cur))
                            rayHitCount[key] = (cur.count + 1, Mathf.Min(cur.minDist, h.distance), cur.mat, cur.sh, cur.tex, cur.mesh);
                        else
                            rayHitCount[key] = (1, h.distance, m0 ? m0.name : "null", sh, tx ? tx.name : "none", (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null");
                    }
                }
            }
            foreach (var kv in rayHitCount.OrderBy(k => k.Value.minDist))
                sb.AppendLine($"  RAY d={kv.Value.minDist:5.1f}m hits={kv.Value.count,3} | {kv.Key} | mesh={kv.Value.mesh} | mat={kv.Value.mat} | sh={kv.Value.sh} | tex={kv.Value.tex}");

            sb.AppendLine("\n[ALL SCENE RENDERERS WITH SUSPICIOUS FOLIAGE / ALPHA / DARK / NEG-SCALE / MISSING-TEX]:");
            int susp = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                float det = mr.transform.localToWorldMatrix.determinant;
                foreach (var mt in mr.sharedMaterials)
                {
                    if (!mt) continue;
                    string sh = mt.shader ? mt.shader.name : "null";
                    Texture tx = mt.HasProperty("_MainTex") ? mt.GetTexture("_MainTex") : (mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : null);
                    bool isFol = sh.Contains("Foliage") || sh.Contains("Cutout") || mt.IsKeywordEnabled("_ALPHATEST_ON");
                    bool negDet = det < -1e-4f;
                    bool missingTex = isFol && tx == null;
                    bool weirdCut = isFol && mt.HasProperty("_Cutoff") && mt.GetFloat("_Cutoff") <= 0.12f;
                    if (negDet || missingTex || weirdCut || sh.Contains("Error") || sh == "Standard")
                    {
                        susp++;
                        if (susp <= 60)
                            sb.AppendLine($"  SUSP: {GetPath(mr.transform)} | pos={mr.bounds.center:F1} det={det:F2} | mat={mt.name} sh={sh} tex={(tx ? tx.name : "NONE")} cut={(mt.HasProperty("_Cutoff") ? mt.GetFloat("_Cutoff").ToString("F2") : "-")}");
                    }
                }
            }
            sb.AppendLine($"Total suspicious renderers in Act 2: {susp}");

            foreach (var c in tempCols) UnityEngine.Object.DestroyImmediate(c);
            UnityEngine.Object.DestroyImmediate(camGO);
        }

        static void DiagnoseAct1MirrorAndOpening(StringBuilder sb)
        {
            sb.AppendLine("\n--- [ACT 1: Underworld_URP_Candidate.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                foreach (var mt in mr.sharedMaterials)
                {
                    if (mt && mt.shader && mt.shader.name.Contains("KarmaMirror"))
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        var m = mf ? mf.sharedMesh : null;
                        string uvInfo = "no-mesh";
                        if (m != null && m.uv != null && m.uv.Length > 0)
                        {
                            Vector2 mn = new Vector2(999, 999), mx = new Vector2(-999, -999);
                            foreach (var u in m.uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
                            uvInfo = $"verts={m.vertexCount} localBounds={m.bounds} uvMin={mn:F3} uvMax={mx:F3}";
                        }
                        sb.AppendLine($"KARMA MIRROR: {GetPath(mr.transform)} | worldPos={mr.transform.position:F2} worldBounds={mr.bounds} | mat={mt.name} | {uvInfo}");
                    }
                }
                if (mr.name.Contains("UH10") || mr.name.Contains("生死簿") || mr.name.Contains("判官") || mr.name.Contains("镜") || mr.name.Contains("SpiderLily"))
                {
                    if (mr.name.Contains("SpiderLily") || mr.name.Contains("判官") || mr.name.Contains("生死簿") || mr.name.Contains("镜"))
                        sb.AppendLine($"  UW_OBJ: {GetPath(mr.transform)} pos={mr.transform.position:F2} bounds={mr.bounds.center:F2} size={mr.bounds.size:F2}");
                }
            }

            // Also list all LedgerPickups, WheelHallLit, MainMenu, S1..S4 footsteps/platforms
            foreach (var l in UnityEngine.Object.FindObjectsOfType<UnderworldLedgerPickup>(true))
                sb.AppendLine($"  LEDGER: {GetPath(l.transform)} page={l.page} pos={l.transform.position:F2}");
            foreach (var km in UnityEngine.Object.FindObjectsOfType<UnderworldKarmaMirror>(true))
                sb.AppendLine($"  KM_COMP: {GetPath(km.transform)} pos={km.transform.position:F2} face={(km.face ? km.face.name : "null")} slot={km.materialSlot}");
            foreach (var mm in UnityEngine.Object.FindObjectsOfType<MainMenu>(true))
                sb.AppendLine($"  MAINMENU: {GetPath(mm.transform)} enabled={mm.enabled} goActive={mm.gameObject.activeInHierarchy}");
            var hall = GameObject.Find("WheelHallLit");
            if (hall) sb.AppendLine($"  WheelHallLit: pos={hall.transform.position:F2} rot={hall.transform.eulerAngles:F1}");
            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (player) sb.AppendLine($"  Player: pos={player.transform.position:F2} rot={player.transform.eulerAngles:F1}");
        }

        static void CaptureAct3BeforeShots(StringBuilder sb)
        {
            sb.AppendLine("\n--- [ACT 3: NineHeaven_V6_T3_to_T9_URP.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            var camGO = new GameObject("V32_Act3BeforeCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.nearClipPlane = 0.12f; cam.farClipPlane = 1200f;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            if (ctrl != null && ctrl.profiles != null)
            {
                for (int i = 0; i < ctrl.profiles.Length; i++)
                    sb.AppendLine($"  Profile[{i}]: {ctrl.profiles[i].tierId} sky={(ctrl.profiles[i].skyboxMat ? ctrl.profiles[i].skyboxMat.name : "null")} sunEuler={ctrl.profiles[i].keySunEuler} fog={ctrl.profiles[i].fogColor}");

                // T3 Mountain Temple BEFORE
                ctrl.ApplyProfileImmediate(0);
                var t3Temple = GameObject.Find("T3_V30_HardEdgeMountainTemple");
                if (t3Temple)
                {
                    sb.AppendLine($"  T3_Temple: pos={t3Temple.transform.position:F2} rot={t3Temple.transform.eulerAngles:F1} sc={t3Temple.transform.localScale:F2}");
                    Vector3 frontDir = -t3Temple.transform.forward;
                    cam.fieldOfView = 52f;
                    cam.transform.position = t3Temple.transform.position + frontDir * 11.2f + Vector3.up * 2.55f;
                    cam.transform.LookAt(t3Temple.transform.position + Vector3.up * 3.85f, Vector3.up);
                    RenderToFile(cam, Path.Combine(OutDir, "V32_BEFORE_T3_Temple.png"), 1280, 720);
                }

                // T8 Sky & Corridor BEFORE
                if (ctrl.profiles.Length >= 6)
                {
                    ctrl.ApplyProfileImmediate(5);
                    Vector3 t8Org = ctrl.profiles[5].tierRoot.transform.position;
                    cam.fieldOfView = 58f;
                    cam.transform.position = t8Org + new Vector3(0f, 3.0f, -1.5f);
                    cam.transform.LookAt(t8Org + new Vector3(14f, 6.0f, 45f), Vector3.up);
                    RenderToFile(cam, Path.Combine(OutDir, "V32_BEFORE_T8_Sky.png"), 1280, 720);
                }
                // T9 Sky & Arena BEFORE
                if (ctrl.profiles.Length >= 7)
                {
                    ctrl.ApplyProfileImmediate(6);
                    Vector3 t9Org = ctrl.profiles[6].tierRoot.transform.position;
                    cam.fieldOfView = 58f;
                    cam.transform.position = t9Org + new Vector3(0f, 2.8f, -11.5f);
                    cam.transform.LookAt(t9Org + new Vector3(0.5f, 8.2f, 22f), Vector3.up);
                    RenderToFile(cam, Path.Combine(OutDir, "V32_BEFORE_T9_Sky.png"), 1280, 720);
                }
            }
            UnityEngine.Object.DestroyImmediate(camGO);
        }

        static void RenderToFile(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            rt.Create();
            var res = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            res.Create();
            cam.targetTexture = rt;
            cam.Render();
            Graphics.Blit(rt, res);
            RenderTexture.active = res;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release(); res.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(res);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
