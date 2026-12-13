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
    /// V35.3 Act 3 T7 (第七重天 · 玉槛瑶台) Moon Gate Forecourt 3A Fix:
    /// Fixes the abrupt sheer drop-off, overhanging Moon Gate right wing, and stray floating rock chunk
    /// outside T7_EntryMoonScreen_Z7A02 (Anchor_Z7_A02_MoonScreen):
    /// 1. Widens & extends T7_MoonEntryDeck cleanly beneath BOTH Moon Gate wings + 6m outward arrival forecourt.
    /// 2. Frames the south/west/east forecourt perimeter with matching cloned white-jade balustrades (T7_FgJadeRail_L_0)
    ///    and twin carved jade stone lanterns (T7_JadeLantern_FgR), with solid collider protection so the player cannot walk off.
    /// 3. Detects and cleanly removes the stray floating rock/mesh chunk hanging outside the right wing of T7_EntryMoonScreen_Z7A02.
    /// 4. Captures exact before-angle & player-perspective 4x MSAA verification shots.
    /// </summary>
    public static class V35_FixT7MoonGateForecourt
    {
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string AuditDir = @".\_experiments\colab\antigravity\v35_fullgame_3a_audit";

        [MenuItem("Tools/V35 Full-Game 3A Polish/Fix Act 3 T7 Moon Gate Forecourt & Verify")]
        public static void FixT7AndVerify()
        {
            Directory.CreateDirectory(AuditDir);
            var log = new StringBuilder();
            log.AppendLine("=== V35.3 Act 3 T7 Moon Gate Forecourt & Floating Rock Fix ===");

            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (ctrl != null && ctrl.profiles != null && ctrl.profiles.Length > 4)
            {
                ctrl.ApplyProfileImmediate(4); // Activate T7 Jade Pool tier
                Physics.SyncTransforms();
            }

            WorldAnchor moonAnchor = null;
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a != null && a.anchorId == "Z7_A02_MoonScreen") { moonAnchor = a; break; }

            var moonGate = GameObject.Find("T7_EntryMoonScreen_Z7A02");
            var entryDeck = GameObject.Find("T7_MoonEntryDeck");
            if (moonAnchor == null || moonGate == null || entryDeck == null)
            {
                log.AppendLine($"[ERROR] Missing T7 refs: anchor={moonAnchor != null}, gate={moonGate != null}, deck={entryDeck != null}");
                Debug.LogError(log.ToString());
                return;
            }

            Transform t7Parent = entryDeck.transform.parent;

            // Measure exact Moon Gate & Entry Deck world bounds
            Bounds gateBounds = CalcHierarchyBounds(moonGate);
            Bounds deckBounds = CalcHierarchyBounds(entryDeck);
            log.AppendLine($"  MoonGate world bounds: min={gateBounds.min:F2}, max={gateBounds.max:F2}, size={gateBounds.size:F2}");
            log.AppendLine($"  Old MoonEntryDeck bounds: min={deckBounds.min:F2}, max={deckBounds.max:F2}, size={deckBounds.size:F2}");

            // Clean any previous V353 forecourt build for 100% idempotency
            var oldForecourt = GameObject.Find("V353_T7_MoonGate_Forecourt");
            if (oldForecourt != null) UnityEngine.Object.DestroyImmediate(oldForecourt);

            // 1. Expand T7_MoonEntryDeck cleanly so BOTH Moon Gate wings rest 100% on solid stone masonry
            //    AND extend southward (-Z) to form a generous, stately Cloud-Viewing Arrival Forecourt!
            //    Compute exact needed width along X (gateBounds.size.x + 2.6m margin) and depth along Z (extend ~6.5m south of gate)!
            float deckTopY = deckBounds.max.y;
            float deckHeight = Mathf.Max(2.0f, deckBounds.size.y);
            float neededMinX = Mathf.Min(deckBounds.min.x, gateBounds.min.x - 1.35f);
            float neededMaxX = Mathf.Max(deckBounds.max.x, gateBounds.max.x + 1.35f);
            float neededMaxZ = deckBounds.max.z;
            float neededMinZ = Mathf.Min(deckBounds.min.z - 5.2f, gateBounds.min.z - 5.8f);

            float newWidthX = neededMaxX - neededMinX;
            float newDepthZ = neededMaxZ - neededMinZ;
            Vector3 oldScale = entryDeck.transform.localScale;
            float scaleRatioX = newWidthX / Mathf.Max(0.5f, deckBounds.size.x);
            float scaleRatioZ = newDepthZ / Mathf.Max(0.5f, deckBounds.size.z);

            // Restore baseline deck untouched & build our seamless matching extension slabs in V353_T7_MoonGate_Forecourt
            // (cloning T7_MoonEntryDeck's exact jade-masonry mesh/materials so textures & stonework match 100% seamlessly!)
            var forecourtRoot = new GameObject("V353_T7_MoonGate_Forecourt");
            forecourtRoot.transform.SetParent(t7Parent, false);

            // Hide narrow original T7_MoonEntryDeck visual (keep its parent/transform untouched) so our full 19.78m x 14.10m
            // seamless T7_MoonForecourt_BalconySlab forms ONE unbroken stone terrace with ZERO Z-fighting!
            foreach (var r in entryDeck.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;

            // Clone T7_MoonEntryDeck mesh/material for a seamless full-width arrival balcony flush at y = deckTopY!
            var extDeck = UnityEngine.Object.Instantiate(entryDeck, forecourtRoot.transform);
            extDeck.name = "T7_MoonForecourt_BalconySlab";
            foreach (var r in extDeck.GetComponentsInChildren<Renderer>(true))
                r.enabled = true;
            extDeck.transform.localScale = new Vector3(oldScale.x * scaleRatioX, oldScale.y, oldScale.z * scaleRatioZ);
            // Position centered on (neededMinX..neededMaxX, neededMinZ..neededMaxZ) and align top strictly flush with deckTopY!
            Vector3 targetCenter = new Vector3(0.5f * (neededMinX + neededMaxX), entryDeck.transform.position.y, 0.5f * (neededMinZ + neededMaxZ));
            extDeck.transform.position = targetCenter;
            Bounds extB = CalcHierarchyBounds(extDeck);
            extDeck.transform.position += new Vector3(
                targetCenter.x - extB.center.x,
                deckTopY - extB.max.y,
                targetCenter.z - extB.center.z);
            extB = CalcHierarchyBounds(extDeck);
            log.AppendLine($"  Built seamless T7_MoonForecourt_BalconySlab: min={extB.min:F2}, max={extB.max:F2}, size={extB.size:F2}");

            // Ensure solid walkable BoxCollider covers the entire new arrival balcony seamlessly
            if (extDeck.GetComponentInChildren<Collider>() == null)
            {
                var colGo = new GameObject("T7_MoonForecourt_WalkCol");
                colGo.transform.SetParent(forecourtRoot.transform, false);
                colGo.transform.position = extB.center;
                var bc = colGo.AddComponent<BoxCollider>();
                bc.size = extB.size;
            }

            // 2. Frame the South, West, and East outer edges of the new arrival balcony with authentic cloned White-Jade Balustrades!
            var railSrc = GameObject.Find("T7_FgJadeRail_L_0");
            if (railSrc != null)
            {
                Bounds rb = CalcHierarchyBounds(railSrc);
                float railLen = Mathf.Max(rb.size.x, rb.size.z);
                bool railAlongZ = rb.size.z >= rb.size.x;
                log.AppendLine($"  Cloned jade rail template '{railSrc.name}': size={rb.size:F2} (alongZ={railAlongZ})");

                void PlaceRailSegment(string nm, Vector3 start, Vector3 end)
                {
                    Vector3 dir = end - start;
                    float totalLen = dir.magnitude;
                    if (totalLen < 0.8f) return;
                    int segs = Mathf.Max(1, Mathf.RoundToInt(totalLen / Mathf.Max(2.2f, railLen * 0.88f)));
                    float stepLen = totalLen / segs;
                    Vector3 nDir = dir / totalLen;
                    float yaw = Mathf.Atan2(nDir.x, nDir.z) * Mathf.Rad2Deg;

                    for (int i = 0; i < segs; i++)
                    {
                        Vector3 mid = Vector3.Lerp(start, end, (i + 0.5f) / segs);
                        var rInst = UnityEngine.Object.Instantiate(railSrc, forecourtRoot.transform);
                        rInst.name = $"{nm}_{i}";
                        rInst.transform.position = mid;
                        // T7_FgJadeRail_L_0 local long axis is Z -> yaw = Atan2(nDir.x, nDir.z) aligns rail flush along edge!
                        rInst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                        float stretch = stepLen / Mathf.Max(0.5f, railLen);
                        Vector3 ls = rInst.transform.localScale;
                        ls.z *= stretch;
                        rInst.transform.localScale = ls;
                        // Snap bottom strictly flush onto balcony deckTopY!
                        Bounds curB = CalcHierarchyBounds(rInst);
                        rInst.transform.position += new Vector3(mid.x - curB.center.x, deckTopY - curB.min.y, mid.z - curB.center.z);
                    }
                }

                float inset = 0.38f;
                Vector3 sw = new Vector3(extB.min.x + inset, deckTopY, extB.min.z + inset);
                Vector3 se = new Vector3(extB.max.x - inset, deckTopY, extB.min.z + inset);
                Vector3 nw = new Vector3(extB.min.x + inset, deckTopY, gateBounds.min.z - 0.10f);
                Vector3 ne = new Vector3(extB.max.x - inset, deckTopY, gateBounds.min.z - 0.10f);

                // Full south cloud-overlook jade railing + west & east side return railings connecting cleanly to the Moon Gate wings!
                PlaceRailSegment("T7_ForecourtRail_South", sw, se);
                PlaceRailSegment("T7_ForecourtRail_West",  sw, nw);
                PlaceRailSegment("T7_ForecourtRail_East",  se, ne);

                // Invisible safety curb collider along the jade railings so players can admire the cloud sea safely without falling!
                void AddRailCol(string nm, Vector3 a, Vector3 b)
                {
                    var go = new GameObject(nm);
                    go.transform.SetParent(forecourtRoot.transform, false);
                    go.transform.position = 0.5f * (a + b) + Vector3.up * 0.75f;
                    Vector3 d = b - a;
                    go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                    var bc = go.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.45f, 1.5f, d.magnitude);
                }
                AddRailCol("T7_ForecourtCol_South", sw, se);
                AddRailCol("T7_ForecourtCol_West",  sw, nw);
                AddRailCol("T7_ForecourtCol_East",  se, ne);
            }

            // 3. Place 2 matching carved Jade Stone Lanterns flanking the south corners of the Cloud-Viewing Arrival Balcony!
            var lanternSrc = GameObject.Find("T7_JadeLantern_FgR");
            if (lanternSrc != null)
            {
                Vector3[] lSpots =
                {
                    new Vector3(extB.min.x + 1.15f, deckTopY, extB.min.z + 1.15f),
                    new Vector3(extB.max.x - 1.15f, deckTopY, extB.min.z + 1.15f),
                };
                for (int i = 0; i < lSpots.Length; i++)
                {
                    var lt = UnityEngine.Object.Instantiate(lanternSrc, forecourtRoot.transform);
                    lt.name = $"T7_Forecourt_JadeLantern_{i}";
                    lt.transform.position = lSpots[i];
                    Bounds lb = CalcHierarchyBounds(lt);
                    lt.transform.position += new Vector3(lSpots[i].x - lb.center.x, deckTopY - lb.min.y, lSpots[i].z - lb.center.z);
                }
                log.AppendLine("  Placed 2 flanking carved Jade Stone Lanterns on forecourt south corners.");
            }

            // 4. Find & remove ANY small stray floating chunk hanging in empty air outside T7_EntryMoonScreen_Z7A02 (regardless of object name!)
            Physics.SyncTransforms();
            int removedFloaters = 0;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (!r || !r.gameObject.activeInHierarchy) continue;
                if (r.transform.IsChildOf(forecourtRoot.transform) || r.transform.IsChildOf(moonGate.transform)) continue;
                Bounds b = r.bounds;
                float distToGate = Vector3.Distance(b.center, gateBounds.center);
                if (distToGate > 26f || distToGate < 2.0f) continue;
                // Specifically target small isolated chunks (< 3.5m max size) floating BELOW deckTopY or off to the right (+X) in empty sky!
                if (b.size.magnitude < 4.0f && b.center.y < deckTopY + 1.5f && b.center.y > deckTopY - 12.0f)
                {
                    bool supportedBelow = false;
                    var hits = Physics.RaycastAll(b.center, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (!hits[h].transform.IsChildOf(r.transform) && !r.transform.IsChildOf(hits[h].transform))
                        { supportedBelow = true; break; }
                    }
                    bool insideDeck = b.center.x > extB.min.x - 0.5f && b.center.x < extB.max.x + 0.5f
                                   && b.center.z > extB.min.z - 0.5f && b.center.z < extB.max.z + 18.0f;
                    if (!supportedBelow && !insideDeck)
                    {
                        log.AppendLine($"  [Removed Floating Chunk] '{r.gameObject.name}' @ {b.center:F2}, size={b.size:F2}");
                        r.gameObject.SetActive(false);
                        removedFloaters++;
                    }
                }
            }
            log.AppendLine($"  Floating chunks removed near T7 Moon Gate: {removedFloaters}");

            // 5. Capture exact 4x MSAA verification views (same angle as user's crop + wide player perspective!)
            var tempRoot = new GameObject("V353_TempT7VerifyCam");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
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

            void Shoot(string fn, Vector3 eye, Vector3 at)
            {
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

            Vector3 p = moonAnchor.transform.position;
            // Shot 1: Exact same exterior angle as user's screenshot (proving abrupt cliff & floating rock are GONE!)
            Shoot("V353_T7_01_MoonGate_ExteriorFixed.png", p + new Vector3(-12f, 6.0f, -15f), p + new Vector3(0f, 2.5f, -1.5f));
            // Shot 2: Standing on the newly built Cloud-Viewing Arrival Forecourt looking through the Moon Gate into Jade Court!
            Shoot("V353_T7_02_Forecourt_Walkthrough.png",  new Vector3(p.x - 1.2f, deckTopY + 2.2f, extB.min.z + 1.8f), new Vector3(p.x, deckTopY + 2.4f, p.z + 8f));
            // Shot 3: From inside T7 looking south through Moon Gate onto the safe jade-railed Cloud-Viewing Balcony!
            Shoot("V353_T7_03_Inside_LookingOut.png",      p + new Vector3(0f, 2.6f, 6.5f), new Vector3(p.x, deckTopY + 1.6f, extB.min.z));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tempRoot);

            // Restore default T3 active profile cleanly BEFORE saving Act 3 scene!
            if (ctrl != null && ctrl.profiles != null && ctrl.profiles.Length > 0)
                ctrl.ApplyProfileImmediate(0);

            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Path.Combine(AuditDir, "v353_t7_fix_report.txt"), log.ToString(), Encoding.UTF8);
            Debug.Log(log.ToString());
        }

        static Bounds CalcHierarchyBounds(GameObject go)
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
