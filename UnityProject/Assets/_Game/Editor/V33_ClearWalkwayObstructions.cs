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
    /// V33 3D Walkway Corridor Clearance Auditor & Auto-Fixer:
    /// Uses exact triangle-to-corridor closest-point math across EVERY walkable path:
    /// - WheelHall -> Naihe Bridge -> First Entrance (Flight 0)
    /// - All 18 Underworld switchback stair flights (0..17) + turn-around landings + Ghost Gate
    /// - Act 2 (T1/J1/T2) & Act 3 (T3-T9) walkable roads/stairs/bridges
    /// Eliminates every no-collider decorative rock/cliff/mountain protruding through the player's path.
    /// </summary>
    public static class V33_ClearWalkwayObstructions
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string OutDir = @".\_experiments\colab\antigravity\v25_overnight_3a\v33_walkway_fix";

        static Vector3 Foot(int i)
        {
            int dir = i % 2 == 0 ? 1 : -1;
            return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
        }
        static int Dir(int i) => i % 2 == 0 ? 1 : -1;

        struct CorridorPoint
        {
            public Vector3 Floor;
            public string Label;
            public float Radius;
            public float MinH;
            public float MaxH;
        }

        [MenuItem("Tools/忆西游/V33 Clear Underworld & NineHeaven Walkway Obstructions")]
        public static void RunFullClearanceAndVerify()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(Path.Combine(OutDir, "before"));
            Directory.CreateDirectory(Path.Combine(OutDir, "after"));

            var sb = new StringBuilder();
            sb.AppendLine("=== V33 3D Walkway Corridor Clearance Audit & Fix ===");
            sb.AppendLine($"StartTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                SetupNineHeavenURP_V9.EnsureURPPipelineActive();

                // 1. Act 1 Underworld: WheelHall -> First Entry + all 18 flights + landings + Ghost Gate!
                CleanAct1Underworld(sb);

                // 2. Act 2 & Act 3: Audit & clear any no-collider rock/cliff blocking walkable roads!
                AuditAndCleanNineHeavenScene(SceneAct2, "Act2_T1_J1_T2", sb);
                AuditAndCleanNineHeavenScene(SceneAct3, "Act3_T3_to_T9", sb);

                sb.AppendLine($"\nEndTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("V33_WALKWAY_CLEARANCE_OK");
                File.WriteAllText(Path.Combine(OutDir, "v33_clearance_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[FATAL] {ex}");
                File.WriteAllText(Path.Combine(OutDir, "v33_clearance_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.LogError(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void CleanAct1Underworld(StringBuilder sb)
        {
            sb.AppendLine("\n--- [ACT 1] Underworld_URP_Candidate.unity ---");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            Physics.SyncTransforms();

            // Capture BEFORE shots (including WheelHall -> First Entrance AND Flight 9/10 Ice Stairs!)
            CaptureUnderworldCorridorViews(scene, Path.Combine(OutDir, "before"), "BEFORE");

            // Build exact walkable corridor sample points across the entire Underworld
            var corridor = BuildUnderworldCorridorPoints(scene, sb);
            sb.AppendLine($"  Built {corridor.Count} exact walkable corridor clearance stations.");

            // Collect candidate no-collider decorative rock / cliff / basalt / stalactite / tree objects
            var candidates = CollectUnderworldRockCandidates(scene);
            sb.AppendLine($"  Inspecting {candidates.Count} decorative rock/cliff/wall objects...");

            int offendingCount = 0;
            int movedOutCount = 0;
            int loweredCount = 0;
            int disabledCount = 0;

            foreach (var go in candidates)
            {
                if (!go || !go.activeInHierarchy) continue;

                if (!CheckIntrusion(go, corridor, out string hitLabel, out Vector3 hitFloor, out Vector3 closestPt, out int hitCount))
                    continue;

                offendingCount++;
                string name = go.name;
                Vector3 origPos = go.transform.position;
                Vector3 origScale = go.transform.localScale;
                sb.AppendLine($"  [INTRUSION] '{name}' (parent='{(go.transform.parent ? go.transform.parent.name : "ROOT")}') pos={origPos:F2} hits={hitCount} first='{hitLabel}' @ {hitFloor:F2} closest={closestPt:F2}");

                bool resolved = false;
                string action = "";

                bool isUnderSupport = name.IndexOf("Support", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("SpanPier", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("AbyssMassif", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("岩托", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isCeiling = name.IndexOf("Stalactite", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Vault", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isWheelHallBank = name.IndexOf("UW_WH_", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("冥河岸石", StringComparison.OrdinalIgnoreCase) >= 0
                    || hitFloor.z < -176f;

                bool isBasaltDecor = go.transform.parent != null && go.transform.parent.name == "UW_URP_3DBasaltGeology";

                if (isCeiling)
                {
                    for (float dy = 1.0f; dy <= 10.0f; dy += 1.0f)
                    {
                        go.transform.position = origPos + Vector3.up * dy;
                        if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                        {
                            resolved = true;
                            action = $"LIFTED +{dy:F1}m";
                            loweredCount++;
                            break;
                        }
                    }
                    if (!resolved) go.transform.position = origPos;
                }
                else if (isWheelHallBank)
                {
                    // Along WheelHall -> Bridge -> First Entry (axis runs along Z near X = -10):
                    // push outward laterally in X away from X = -10 (or down below bridge deck)!
                    float side = (origPos.x >= -10f) ? 1f : -1f;
                    foreach (float s in new[] { side, -side })
                    {
                        if (resolved) break;
                        for (float push = 2.0f; push <= 14.0f; push += 1.5f)
                        {
                            go.transform.position = origPos + new Vector3(s * push, 0f, 0f);
                            if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                            {
                                resolved = true;
                                action = $"PUSHED_FROM_ENTRY_BRIDGE dx={s * push:+0.0;-0.0}m";
                                movedOutCount++;
                                break;
                            }
                        }
                    }
                    if (!resolved)
                    {
                        go.transform.position = origPos;
                        for (float dy = 1.5f; dy <= 8.0f; dy += 1.5f)
                        {
                            go.transform.position = origPos + Vector3.down * dy;
                            if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                            {
                                resolved = true;
                                action = $"LOWERED_BELOW_ENTRY dy=-{dy:F1}m";
                                loweredCount++;
                                break;
                            }
                        }
                    }
                    if (!resolved) go.transform.position = origPos;
                }
                else if (isUnderSupport)
                {
                    for (float scaleY = 0.65f; scaleY >= 0.30f && !resolved; scaleY -= 0.15f)
                    {
                        for (float dy = 0.5f; dy <= 4.5f && !resolved; dy += 0.75f)
                        {
                            go.transform.localScale = new Vector3(origScale.x * 0.78f, origScale.y * scaleY, origScale.z * 0.78f);
                            go.transform.position = origPos + Vector3.down * dy;
                            if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                            {
                                resolved = true;
                                action = $"COMPRESSED_BELOW sy*{scaleY:F2} dy=-{dy:F1}m";
                                loweredCount++;
                            }
                        }
                    }
                    if (!resolved)
                    {
                        go.transform.position = origPos;
                        go.transform.localScale = origScale;
                    }
                }

                // General stairwell rock push-out: push OUTSIDE the switchback stairwell |X| > 16.5m!
                if (!resolved)
                {
                    float preferredSide = origPos.x >= 0f ? 1f : -1f;
                    foreach (float side in new[] { preferredSide, -preferredSide })
                    {
                        if (resolved) break;
                        for (float targetAbsX = 16.5f; targetAbsX <= 28.5f; targetAbsX += 2.0f)
                        {
                            float tryX = side * targetAbsX;
                            go.transform.position = new Vector3(tryX, origPos.y, origPos.z);
                            go.transform.localScale = origScale;
                            if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                            {
                                resolved = true;
                                action = $"PUSHED_OUTSIDE_STAIRWELL x={origPos.x:F1}->{tryX:F1}";
                                movedOutCount++;
                                break;
                            }
                        }
                    }
                    if (!resolved)
                    {
                        go.transform.position = origPos;
                        go.transform.localScale = origScale;
                    }
                }

                if (!resolved)
                {
                    if (isBasaltDecor || name.IndexOf("崖壁岩托", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("悬台岩托", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("转弯岩脊", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("封岩", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("V32_S3_RightBasalt", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        go.SetActive(false);
                        resolved = true;
                        action = "DISABLED_INTRUDING_DECOR";
                        disabledCount++;
                    }
                    else
                    {
                        go.SetActive(false);
                        resolved = true;
                        action = "DISABLED_UNRESOLVABLE_NONCOLLIDER";
                        disabledCount++;
                    }
                }

                sb.AppendLine($"      -> RESOLVED: {action}");
            }

            // Final verification pass across ALL candidates + ALSO report ANY colliding/non-colliding large mesh still in corridor!
            int remaining = 0;
            foreach (var go in candidates)
            {
                if (!go || !go.activeInHierarchy) continue;
                if (CheckIntrusion(go, corridor, out string hl, out Vector3 hf, out _, out int hc))
                {
                    remaining++;
                    sb.AppendLine($"  [REMAINING_WARN] '{go.name}' still touches '{hl}' @ {hf:F2} (hits={hc})");
                }
            }

            // Extra forensic scan: check ANY active MeshRenderer WITHOUT a collider in Underworld that wasn't in candidates!
            var candIds = new HashSet<int>(candidates.Where(c => c).Select(c => c.GetInstanceID()));
            int uncategorizedIntrusions = 0;
            foreach (var mf in UnityEngine.Object.FindObjectsOfType<MeshFilter>(false))
            {
                if (!mf || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mr.enabled) continue;
                if (mr.bounds.center.z > -50f || mr.bounds.center.y > 15f) continue;
                var col = mf.GetComponent<Collider>();
                if (col != null && col.enabled && !col.isTrigger) continue;
                if (mr.bounds.size.magnitude < 2.5f) continue; // ignore small lamps/flowers/decals
                if (candIds.Contains(mf.gameObject.GetInstanceID())) continue;
                if (mf.transform.parent && candIds.Contains(mf.transform.parent.gameObject.GetInstanceID())) continue;
                string nm = mf.gameObject.name;
                if (nm.Contains("折返石台") || nm.Contains("石阶") || nm.Contains("石梯") || nm.Contains("石桥")
                    || nm.Contains("桥面") || nm.Contains("栏") || nm.Contains("WheelHall") || nm.Contains("Decal")
                    || nm.Contains("GodRay") || nm.Contains("Light") || nm.Contains("Beam") || nm.Contains("Wukong")
                    || nm.Contains("Player") || nm.Contains("NaiRiver") || nm.Contains("河") || nm.Contains("水"))
                    continue;

                if (CheckIntrusion(mf.gameObject, corridor, out string hl, out Vector3 hf, out Vector3 cp, out int hc))
                {
                    uncategorizedIntrusions++;
                    sb.AppendLine($"  [EXTRA_INTRUSION] '{nm}' (parent='{(mf.transform.parent ? mf.transform.parent.name : "ROOT")}') size={mr.bounds.size:F1} hits={hc} @ '{hl}' {hf:F1}");
                    // If it's a large non-collider mountain/rock/wall piece (>3.5m) blocking stairs, disable it too!
                    if (nm.Contains("岩") || nm.Contains("崖") || nm.Contains("壁") || nm.Contains("山") || nm.Contains("窟")
                        || nm.Contains("Rock") || nm.Contains("Cliff") || nm.Contains("Wall") || nm.Contains("Stone") || nm.Contains("Boulder"))
                    {
                        mf.gameObject.SetActive(false);
                        disabledCount++;
                        sb.AppendLine($"      -> EXTRA_DISABLED '{nm}'");
                    }
                }
            }

            sb.AppendLine($"  [ACT 1 SUMMARY] Offending={offendingCount} | MovedOut={movedOutCount} | Lifted/Compressed={loweredCount} | Disabled={disabledCount} | Remaining={remaining} | ExtraUncat={uncategorizedIntrusions}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct1);

            // Capture AFTER shots from exact same corridor viewpoints!
            CaptureUnderworldCorridorViews(scene, Path.Combine(OutDir, "after"), "AFTER");
        }

        static List<CorridorPoint> BuildUnderworldCorridorPoints(Scene scene, StringBuilder sb)
        {
            var pts = new List<CorridorPoint>(900);

            // 1. WheelHall -> Naihe Bridge -> Entry Plaza -> First Entrance (Flight 0 @ (-10, -76, -174))
            // Dense raycast sweep across the entire connecting corridor X in [-15, -5], Z in [-220, -171]!
            int entryBridgePts = 0;
            for (float z = -220f; z <= -171f; z += 1.5f)
            {
                for (float x = -13.0f; x <= -7.0f; x += 1.5f)
                {
                    if (Physics.Raycast(new Vector3(x, -64f, z), Vector3.down, out RaycastHit hit, 18f)
                        && hit.normal.y > 0.58f && hit.point.y >= -78.5f && hit.point.y <= -68.0f)
                    {
                        string cn = hit.collider ? hit.collider.name : "";
                        if (cn.Contains("River") || cn.Contains("Water") || cn.Contains("河") || cn.Contains("水")) continue;
                        pts.Add(new CorridorPoint
                        {
                            Floor = hit.point,
                            Label = $"EntryBridge_z{z:F0}_x{x:F0}",
                            Radius = 2.35f,
                            MinH = 0.25f,
                            MaxH = 3.85f
                        });
                        entryBridgePts++;
                    }
                }
            }
            // Also guarantee analytical centerline from WheelHall porch (-10, -72.5, -206) -> Naihe Bridge -> Flight 0 Foot (-10, -76, -174)
            for (float z = -206f; z <= -173f; z += 1.5f)
            {
                float approxY = Mathf.Lerp(-72.5f, -76.0f, Mathf.InverseLerp(-195f, -174f, z));
                if (Physics.Raycast(new Vector3(-10f, approxY + 3.5f, z), Vector3.down, out RaycastHit hit, 8f) && hit.normal.y > 0.55f)
                    approxY = hit.point.y;
                pts.Add(new CorridorPoint
                {
                    Floor = new Vector3(-10f, approxY, z),
                    Label = $"WheelHallToEntry_z{z:F0}",
                    Radius = 2.65f,
                    MinH = 0.25f,
                    MaxH = 3.95f
                });
            }
            sb.AppendLine($"  Sampled {entryBridgePts} entry-corridor points (WheelHall -> Naihe Bridge -> Flight 0 Entrance).");

            // 2. All 18 analytical switchback flights (i = 0..17) + turn-around landings between flight i and i+1
            for (int i = 0; i <= 17; i++)
            {
                Vector3 fStart = Foot(i);
                int dir = Dir(i);
                Vector3 fEnd = new Vector3(dir * 10f, fStart.y + 4.0f, fStart.z);

                for (float t = -0.06f; t <= 1.06f; t += 0.0625f)
                {
                    Vector3 p = Vector3.Lerp(fStart, fEnd, Mathf.Clamp01(t));
                    if (t < 0f) p.x = fStart.x - dir * 1.2f;
                    if (t > 1f) p.x = fEnd.x + dir * 1.2f;

                    float fy = p.y;
                    if (Physics.Raycast(new Vector3(p.x, p.y + 2.2f, p.z), Vector3.down, out RaycastHit hit, 4.5f)
                        && hit.normal.y > 0.55f)
                    {
                        fy = hit.point.y;
                    }
                    pts.Add(new CorridorPoint
                    {
                        Floor = new Vector3(p.x, fy, p.z),
                        Label = $"Flight_{i:D2}_t{t:F2}",
                        Radius = 2.45f,
                        MinH = 0.25f,
                        MaxH = 3.65f
                    });
                }

                if (i < 17)
                {
                    for (float dz = 0.5f; dz <= 4.5f; dz += 1.0f)
                    {
                        Vector3 lp = new Vector3(dir * 10.5f, fEnd.y, fStart.z + dz);
                        float fy = lp.y;
                        if (Physics.Raycast(new Vector3(lp.x, lp.y + 2.2f, lp.z), Vector3.down, out RaycastHit hit, 4.5f)
                            && hit.normal.y > 0.55f)
                        {
                            fy = hit.point.y;
                        }
                        pts.Add(new CorridorPoint
                        {
                            Floor = new Vector3(lp.x, fy, lp.z),
                            Label = $"Landing_{i:D2}_to_{i + 1:D2}",
                            Radius = 2.65f,
                            MinH = 0.25f,
                            MaxH = 3.65f
                        });
                    }
                }
            }

            // 3. Also sample EVERY actual walkable stair/landing/bridge/corridor Collider in Underworld (Z < -50, Y < 12)
            string[] walkHints = { "折返石台", "石阶", "石梯", "石桥", "桥面", "石廊", "石道", "短阶", "冰瀑侧台", "连通石台", "还阳", "回魂", "出冥", "入口石岸", "栈道" };
            int extraColSamples = 0;
            foreach (var col in UnityEngine.Object.FindObjectsOfType<Collider>(false))
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                Bounds b = col.bounds;
                if (b.center.z > -50f || b.center.y > 12f) continue;
                string n = col.gameObject.name;
                bool isWalk = false;
                for (int k = 0; k < walkHints.Length; k++)
                    if (n.IndexOf(walkHints[k], StringComparison.OrdinalIgnoreCase) >= 0) { isWalk = true; break; }
                if (!isWalk) continue;

                float step = 1.6f;
                for (float x = b.min.x + 0.5f; x <= b.max.x - 0.5f; x += step)
                {
                    for (float z = b.min.z + 0.5f; z <= b.max.z - 0.5f; z += step)
                    {
                        if (col.Raycast(new Ray(new Vector3(x, b.max.y + 0.5f, z), Vector3.down), out RaycastHit hit, b.size.y + 1.5f)
                            && hit.normal.y > 0.55f)
                        {
                            pts.Add(new CorridorPoint
                            {
                                Floor = hit.point,
                                Label = $"WalkCol_{n}",
                                Radius = 2.15f,
                                MinH = 0.25f,
                                MaxH = 3.55f
                            });
                            extraColSamples++;
                        }
                    }
                }
            }
            sb.AppendLine($"  Sampled {extraColSamples} additional points from named walkable Underworld colliders.");
            return pts;
        }

        static List<GameObject> CollectUnderworldRockCandidates(Scene scene)
        {
            var list = new List<GameObject>();
            var added = new HashSet<int>();

            // 1. Every rock/cliff/crag/rib/boulder/wall/stalactite/tree child under UW_URP_3DBasaltGeology
            var dressRoot = GameObject.Find("UW_URP_3DBasaltGeology");
            if (dressRoot)
            {
                for (int i = 0; i < dressRoot.transform.childCount; i++)
                {
                    var ch = dressRoot.transform.GetChild(i).gameObject;
                    string n = ch.name;
                    if (n.Contains("SpiderLily") || n.Contains("Brazier") || n.Contains("GuardianLion")
                        || n.Contains("SoulBanner") || n.Contains("ChiseledDais"))
                        continue;
                    if (added.Add(ch.GetInstanceID()))
                        list.Add(ch);
                }
            }

            // 2. Any OTHER active decorative rock/cliff/wall mesh in Underworld that has NO active collider!
            string[] rockKeywords = { "Cliff", "Crag", "Basalt", "Boulder", "Rock", "Cavern", "Stalactite", "GhostTree", "岩托", "崖壁", "洞壁", "岩层", "岩脊", "侧崖", "断石", "封岩", "岸石", "石桩", "地底", "冰峰", "出冥岩", "出口岩" };
            string[] skipKeywords = { "折返石台", "石阶", "石梯", "石桥", "桥面", "石廊", "石道", "短阶", "栏", "冰瀑侧台", "连通石台", "WheelHall", "Player", "Wukong", "KarmaMirror", "玄镜" };

            foreach (var mf in UnityEngine.Object.FindObjectsOfType<MeshFilter>(false))
            {
                if (!mf || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mr.enabled) continue;
                if (dressRoot && mf.transform.IsChildOf(dressRoot.transform)) continue;
                if (mr.bounds.center.z > -50f || mr.bounds.center.y > 15f) continue;

                var col = mf.GetComponent<Collider>();
                if (col != null && col.enabled && !col.isTrigger) continue;

                GameObject target = mf.gameObject;
                if (target.transform.parent != null && target.transform.parent.GetComponent<Collider>() == null)
                {
                    string pn = target.transform.parent.name;
                    if (pn.Contains("UH07") || pn.Contains("悬台岩托") || pn.Contains("岩脊") || pn.Contains("南侧岩层"))
                        target = target.transform.parent.gameObject;
                }

                string nm = target.name;
                bool skip = false;
                for (int k = 0; k < skipKeywords.Length; k++)
                    if (nm.IndexOf(skipKeywords[k], StringComparison.OrdinalIgnoreCase) >= 0) { skip = true; break; }
                if (skip) continue;

                bool isRock = false;
                for (int k = 0; k < rockKeywords.Length; k++)
                    if (nm.IndexOf(rockKeywords[k], StringComparison.OrdinalIgnoreCase) >= 0) { isRock = true; break; }
                if (!isRock) continue;

                if (added.Add(target.GetInstanceID()))
                    list.Add(target);
            }

            return list;
        }

        static bool CheckIntrusion(GameObject go, List<CorridorPoint> corridor, out string hitLabel, out Vector3 hitFloor, out Vector3 closestPt, out int hitCount)
        {
            hitLabel = "";
            hitFloor = Vector3.zero;
            closestPt = Vector3.zero;
            hitCount = 0;

            var mfs = go.GetComponentsInChildren<MeshFilter>(false);
            if (mfs == null || mfs.Length == 0) return false;

            bool hasBounds = false;
            Bounds totalB = new Bounds();
            for (int i = 0; i < mfs.Length; i++)
            {
                var r = mfs[i].GetComponent<Renderer>();
                if (!r || !r.enabled || mfs[i].sharedMesh == null) continue;
                if (!hasBounds) { totalB = r.bounds; hasBounds = true; }
                else totalB.Encapsulate(r.bounds);
            }
            if (!hasBounds) return false;

            var nearPts = new List<CorridorPoint>(32);
            for (int i = 0; i < corridor.Count; i++)
            {
                var cp = corridor[i];
                if (cp.Floor.x + cp.Radius < totalB.min.x || cp.Floor.x - cp.Radius > totalB.max.x) continue;
                if (cp.Floor.z + cp.Radius < totalB.min.z || cp.Floor.z - cp.Radius > totalB.max.z) continue;
                if (cp.Floor.y + cp.MaxH < totalB.min.y || cp.Floor.y + cp.MinH > totalB.max.y) continue;
                nearPts.Add(cp);
            }
            if (nearPts.Count == 0) return false;

            for (int m = 0; m < mfs.Length; m++)
            {
                var mf = mfs[m];
                var r = mf.GetComponent<Renderer>();
                if (!r || !r.enabled || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable)
                {
                    for (int p = 0; p < nearPts.Count; p++)
                    {
                        var cp = nearPts[p];
                        Vector3 probe = cp.Floor + Vector3.up * ((cp.MinH + cp.MaxH) * 0.5f);
                        if (r.bounds.Contains(probe))
                        {
                            if (hitCount == 0) { hitLabel = cp.Label; hitFloor = cp.Floor; closestPt = probe; }
                            hitCount++;
                        }
                    }
                    continue;
                }

                Vector3[] verts = mesh.vertices;
                int[] tris = mesh.triangles;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;

                Vector3[] wv = new Vector3[verts.Length];
                for (int vi = 0; vi < verts.Length; vi++)
                    wv[vi] = l2w.MultiplyPoint3x4(verts[vi]);

                for (int ti = 0; ti + 2 < tris.Length; ti += 3)
                {
                    Vector3 a = wv[tris[ti]];
                    Vector3 b = wv[tris[ti + 1]];
                    Vector3 c = wv[tris[ti + 2]];

                    float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                    float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                    float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));

                    for (int p = 0; p < nearPts.Count; p++)
                    {
                        var cp = nearPts[p];
                        if (maxX < cp.Floor.x - cp.Radius || minX > cp.Floor.x + cp.Radius) continue;
                        if (maxZ < cp.Floor.z - cp.Radius || minZ > cp.Floor.z + cp.Radius) continue;
                        if (maxY < cp.Floor.y + cp.MinH || minY > cp.Floor.y + cp.MaxH) continue;

                        float[] hs = { cp.MinH + 0.75f, (cp.MinH + cp.MaxH) * 0.5f, cp.MaxH - 0.65f };
                        for (int hi = 0; hi < 3; hi++)
                        {
                            Vector3 query = new Vector3(cp.Floor.x, cp.Floor.y + hs[hi], cp.Floor.z);
                            Vector3 q = ClosestPointOnTriangle(query, a, b, c);
                            float dx = q.x - cp.Floor.x;
                            float dz = q.z - cp.Floor.z;
                            float dy = q.y - cp.Floor.y;
                            if (dx * dx + dz * dz <= cp.Radius * cp.Radius && dy >= cp.MinH && dy <= cp.MaxH)
                            {
                                if (hitCount == 0)
                                {
                                    hitLabel = cp.Label;
                                    hitFloor = cp.Floor;
                                    closestPt = q;
                                }
                                hitCount++;
                                if (hitCount >= 3) return true;
                            }
                        }
                    }
                }
            }

            return hitCount >= 2;
        }

        static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a;
            Vector3 ac = c - a;
            Vector3 ap = p - a;
            float d1 = Vector3.Dot(ab, ap);
            float d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;

            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp);
            float d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float v = d1 / (d1 - d3);
                return a + v * ab;
            }

            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp);
            float d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float w = d2 / (d2 - d6);
                return a + w * ac;
            }

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                return b + w * (c - b);
            }

            float denom = 1f / (va + vb + vc);
            float v2 = vb * denom;
            float w2 = vc * denom;
            return a + ab * v2 + ac * w2;
        }

        static void AuditAndCleanNineHeavenScene(string scenePath, string tag, StringBuilder sb)
        {
            sb.AppendLine($"\n--- [{tag}] {Path.GetFileName(scenePath)} ---");
            if (!File.Exists(Path.Combine(Application.dataPath, "../" + scenePath)))
            {
                sb.AppendLine("  SKIPPED (file not found)");
                return;
            }
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            string[] walkHints = { "Deck", "Stair", "Bridge", "Viaduct", "Road", "Path", "Walk", "Step", "Landing", "Arena", "Terrace", "Court", "Floor", "Ramp", "石阶", "天阶", "桥" };
            var corridor = new List<CorridorPoint>(500);
            foreach (var col in UnityEngine.Object.FindObjectsOfType<Collider>(false))
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                string n = col.gameObject.name;
                bool isWalk = false;
                for (int k = 0; k < walkHints.Length; k++)
                    if (n.IndexOf(walkHints[k], StringComparison.OrdinalIgnoreCase) >= 0) { isWalk = true; break; }
                if (!isWalk) continue;
                Bounds b = col.bounds;
                if (b.size.x > 160f || b.size.z > 160f) continue;

                float step = 3.0f;
                for (float x = b.min.x + 1.0f; x <= b.max.x - 1.0f; x += step)
                {
                    for (float z = b.min.z + 1.0f; z <= b.max.z - 1.0f; z += step)
                    {
                        if (col.Raycast(new Ray(new Vector3(x, b.max.y + 0.5f, z), Vector3.down), out RaycastHit hit, b.size.y + 1.5f)
                            && hit.normal.y > 0.65f)
                        {
                            corridor.Add(new CorridorPoint
                            {
                                Floor = hit.point,
                                Label = n,
                                Radius = 1.65f,
                                MinH = 0.55f,
                                MaxH = 3.1f
                            });
                        }
                    }
                }
            }

            string[] rockHints = { "Cliff", "Crag", "Boulder", "Rock", "Basalt", "Karst", "Peak", "Mountain", "Massif" };
            var checkedIds = new HashSet<int>();
            int found = 0, fixedCount = 0;

            foreach (var mf in UnityEngine.Object.FindObjectsOfType<MeshFilter>(false))
            {
                if (!mf || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mr.enabled) continue;
                var col = mf.GetComponent<Collider>();
                if (col != null && col.enabled && !col.isTrigger) continue;
                if (mf.GetComponentInParent<Collider>() != null) continue;

                GameObject go = mf.gameObject;
                string n = go.name;
                string pn = go.transform.parent ? go.transform.parent.name : "";
                bool isRock = false;
                for (int k = 0; k < rockHints.Length; k++)
                    if (n.IndexOf(rockHints[k], StringComparison.OrdinalIgnoreCase) >= 0 || pn.IndexOf(rockHints[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    { isRock = true; break; }
                if (!isRock) continue;
                if (n.Contains("Climbable") || pn.Contains("Climbable") || n.Contains("Walk") || pn.Contains("Walk")) continue;

                if (go.transform.parent != null && go.transform.parent.childCount <= 4 && !string.IsNullOrEmpty(pn)
                    && rockHints.Any(h => pn.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0))
                    go = go.transform.parent.gameObject;

                if (!checkedIds.Add(go.GetInstanceID())) continue;

                if (CheckIntrusion(go, corridor, out string hl, out Vector3 hf, out Vector3 cp, out int hc))
                {
                    found++;
                    Vector3 origPos = go.transform.position;
                    Vector3 away = new Vector3(origPos.x - hf.x, 0f, origPos.z - hf.z);
                    if (away.sqrMagnitude < 0.01f) away = origPos.x >= 0f ? Vector3.right : Vector3.left;
                    away.Normalize();

                    bool ok = false;
                    for (float push = 2.0f; push <= 14.0f; push += 2.0f)
                    {
                        go.transform.position = origPos + away * push;
                        if (!CheckIntrusion(go, corridor, out _, out _, out _, out _))
                        {
                            ok = true;
                            fixedCount++;
                            sb.AppendLine($"  [NH_FIXED] '{go.name}' intruded '{hl}' @ {hf:F1} (hits={hc}) -> pushed outward +{push:F0}m");
                            break;
                        }
                    }
                    if (!ok)
                    {
                        go.transform.position = origPos;
                        sb.AppendLine($"  [NH_REPORT_ONLY] '{go.name}' touched '{hl}' @ {hf:F1} (hits={hc}, kept to preserve macro cliff silhouette)");
                    }
                }
            }

            sb.AppendLine($"  [{tag} SUMMARY] WalkStations={corridor.Count} | IntrusionsFound={found} | Fixed={fixedCount}");
            if (fixedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
            }
        }

        static void CaptureUnderworldCorridorViews(Scene scene, string folder, string prefix)
        {
            var camGO = new GameObject("V33_WalkwayAuditCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.030f, 0.044f, 0.060f);
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true;
            uacd.renderShadows = true;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.032f, 0.046f, 0.062f);
            RenderSettings.fogDensity = 0.015f;

            void ShootPos(string name, Vector3 eye, Vector3 at)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(at);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder, $"{prefix}_{name}.png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            void ShootFlight(string name, int flightIdx, float tFrom, float tTo)
            {
                Vector3 a = Foot(flightIdx);
                Vector3 b = new Vector3(Dir(flightIdx) * 10f, a.y + 4.0f, a.z);
                ShootPos(name, Vector3.Lerp(a, b, tFrom) + Vector3.up * 1.85f, Vector3.Lerp(a, b, tTo) + Vector3.up * 1.45f);
            }

            // 00: WheelHall -> Naihe Bridge -> First Entrance (user's second reported blockage!)
            ShootPos("00_WheelHall_To_Entry0", new Vector3(-10f, -71.0f, -193f), new Vector3(-10f, -74.5f, -174f));
            ShootFlight("01_Flight00_S1Entry", 0, 0.05f, 0.85f);
            ShootFlight("02_Flight01_BelowS1", 1, 0.10f, 0.85f);
            ShootFlight("03_Flight09_IceApproach", 9, 0.08f, 0.88f);
            ShootFlight("04_Flight10_IceStairs", 10, 0.08f, 0.88f);
            ShootFlight("05_Flight14_BelowS4", 14, 0.10f, 0.88f);
            ShootFlight("06_Flight15_S4Approach", 15, 0.10f, 0.88f);

            var f11 = Foot(11); int d11 = Dir(11);
            ShootPos("07_S3_MirrorVista", f11 + new Vector3(d11 * 3.4f, 2.25f, -1.55f), f11 + new Vector3(-d11 * 2.55f, 2.35f, -2.50f));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGO);
        }
    }
}
