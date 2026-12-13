using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng;
using Zaomeng.Realms;
using Zaomeng.Systems;

public static class V79_PlayabilityAndPolishRepair
{
    const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
    const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
    const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
    const string ReportPath = "./_local_artifacts";

    [MenuItem("Tools/Zaomeng/V79 Apply End-to-End Playability Scene Repairs")]
    public static void RunRepair()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== V79 PLAYABILITY & SCENE FLOW REPAIR REPORT ===");
        sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        RepairAct1(sb);
        RepairAct2(sb);
        RepairAct3(sb);

        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[V79_Repair] DONE -> {ReportPath}");
    }

    static void RepairAct1(StringBuilder sb)
    {
        EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
        var scene = SceneManager.GetActiveScene();
        sb.AppendLine($"\n[ACT 1] {scene.name}");

        var playerGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (playerGo != null)
        {
            if (playerGo.tag != "Player") { playerGo.tag = "Player"; sb.AppendLine("  Set Player.tag = 'Player'"); }
            var cp = playerGo.GetComponent<CheckpointManager>();
            if (cp != null && cp.enabled)
            {
                cp.enabled = false;
                sb.AppendLine("  Disabled legacy CheckpointManager on Player (prevents cross-scene/NineHeaven zMark poisoning)");
            }
        }

        // Clear stale legacy white-box NineHeavens boss reference ('巫鹰') on Act 1 GameFlow
        var gf = UnityEngine.Object.FindObjectOfType<GameFlow>(true);
        if (gf != null)
        {
            if (gf.boss != null)
            {
                string oldBoss = gf.boss.name;
                gf.boss = null;
                sb.AppendLine($"  Cleared stale legacy GameFlow.boss ('{oldBoss}') in Act 1");
            }
            if (gf.player == null && playerGo != null)
            {
                gf.player = playerGo.GetComponent<Damageable>();
                sb.AppendLine("  Wired GameFlow.player -> Player Damageable");
            }
        }

        EnsureFlowBridge(scene, suppressTitle: false, titleHost: null, sb);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("  Saved Act 1 cleanly.");
    }

    static void RepairAct2(StringBuilder sb)
    {
        EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
        var scene = SceneManager.GetActiveScene();
        sb.AppendLine($"\n[ACT 2] {scene.name}");

        FixPlayerCameraAndGameFlow(scene, sb);
        var host = MoveMainMenuToInactiveHost(scene, sb);
        EnsureFlowBridge(scene, suppressTitle: true, titleHost: host, sb);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("  Saved Act 2 cleanly.");
    }

    static void RepairAct3(StringBuilder sb)
    {
        EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
        var scene = SceneManager.GetActiveScene();
        sb.AppendLine($"\n[ACT 3] {scene.name}");

        FixPlayerCameraAndGameFlow(scene, sb);
        var host = MoveMainMenuToInactiveHost(scene, sb);
        EnsureFlowBridge(scene, suppressTitle: true, titleHost: host, sb);

        // Activate all tiers temporarily for accurate physics raycasting, then restore original state
        var realmCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
        bool[] origActive = realmCtrl != null ? realmCtrl.profiles.Select(p => p.tierRoot != null && p.tierRoot.activeSelf).ToArray() : Array.Empty<bool>();
        if (realmCtrl != null)
        {
            foreach (var p in realmCtrl.profiles) if (p.tierRoot != null) p.tierRoot.SetActive(true);
            Physics.SyncTransforms();
        }

        // 1. Rescue V25_Portal_T3_To_T4 from Cliff_SculptedWall_V3_B overhang (-2.17m buried!) onto unobstructed T3_J3_TransitionDeck
        var t3PortalGo = GameObject.Find("V25_Portal_T3_To_T4");
        var t3DeckGo = GameObject.Find("T3_J3_TransitionDeck");
        if (t3PortalGo != null)
        {
            Vector3 oldPos = t3PortalGo.transform.position;
            Vector3 deckCenter = t3DeckGo != null ? t3DeckGo.transform.position : new Vector3(51.15f, 193.63f, 26.31f);
            Vector3 safeBack = new Vector3(46.43f, 193.63f, 24.40f); // Z3_A06_JianmuAscent

            Vector3 chosen = oldPos;
            bool foundClear = false;
            // Search from T3_J3_TransitionDeck center back toward T3_TopTempleTerrace for a spot with solid floor AND >= 3.5m clear sky headroom!
            for (int step = 0; step <= 12; step++)
            {
                Vector3 cand = Vector3.Lerp(deckCenter, safeBack, step / 12f);
                if (Physics.Raycast(cand + Vector3.up * 3.8f, Vector3.down, out RaycastHit downHit, 8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool hitCliffAbove = downHit.collider.name.IndexOf("Cliff", StringComparison.OrdinalIgnoreCase) >= 0 && downHit.point.y > cand.y + 0.6f;
                    bool headroomClear = !Physics.SphereCast(downHit.point + Vector3.up * 0.6f, 0.55f, Vector3.up, out _, 3.2f, ~0, QueryTriggerInteraction.Ignore);
                    if (!hitCliffAbove && headroomClear && downHit.normal.y > 0.85f)
                    {
                        chosen = downHit.point + Vector3.up * 0.25f;
                        foundClear = true;
                        sb.AppendLine($"  Rescued V25_Portal_T3_To_T4 from buried {oldPos:F2} -> clear {chosen:F2} on '{downHit.collider.name}' (step={step})");
                        break;
                    }
                }
            }
            if (foundClear) t3PortalGo.transform.position = chosen;
            else sb.AppendLine($"  ! Could not find alternate clear spot for V25_Portal_T3_To_T4 (kept {oldPos:F2})");
        }

        // 2. Unbury Z3_A07_SecretCanopyNest (-0.46m under Cliff_SculptedWall_V3_B)
        var allAnchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true);
        var nestAnchor = allAnchors.FirstOrDefault(a => string.Equals(a.anchorId, "Z3_A07_SecretCanopyNest", StringComparison.OrdinalIgnoreCase));
        if (nestAnchor != null)
        {
            Vector3 oldA = nestAnchor.transform.position;
            if (Physics.Raycast(oldA + Vector3.up * 3.5f, Vector3.down, out RaycastHit ah, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (ah.point.y > oldA.y - 0.02f)
                {
                    nestAnchor.transform.position = ah.point + Vector3.up * 0.08f;
                    sb.AppendLine($"  Unburied WorldAnchor Z3_A07_SecretCanopyNest {oldA:F2} -> {nestAnchor.transform.position:F2} (on '{ah.collider.name}')");
                }
            }
        }

        // 3. Wire T9 Summit Cloud-South-Gate Finale Portal (unseals automatically when FLAG_JULINGSHEN_DEFEATED is set!)
        var t9Root = GameObject.Find("TierRoot_T9_ChangheTwinQue");
        if (t9Root != null)
        {
            Transform existing = t9Root.transform.Find("V79_Portal_T9_CloudSouthGateFinale");
            GameObject pGo = existing != null ? existing.gameObject : new GameObject("V79_Portal_T9_CloudSouthGateFinale");
            pGo.transform.SetParent(t9Root.transform, false);

            var overlook = allAnchors.FirstOrDefault(a => string.Equals(a.anchorId, "T9_A04_SouthGateOverlook", StringComparison.OrdinalIgnoreCase));
            Vector3 desiredWorld = overlook != null
                ? overlook.transform.position + new Vector3(0f, 0f, 0.5f)
                : t9Root.transform.position + new Vector3(0f, 4.32f, 36.2f);

            if (Physics.Raycast(desiredWorld + Vector3.up * 4.5f, Vector3.down, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore))
                pGo.transform.position = hit.point + Vector3.up * 0.08f;
            else
                pGo.transform.position = desiredWorld;

            var portal = pGo.GetComponent<NineHeavenRealmPortal>() ?? pGo.AddComponent<NineHeavenRealmPortal>();
            portal.mode = NineHeavenRealmPortal.PortalMode.TriggerEndingCinema;
            portal.portalLabel = "遥望南天门 · 开启上篇终章大片";
            portal.triggerRadius = 3.8f;
            portal.requireInteractKey = true;
            portal.interactKey = KeyCode.F;
            portal.isSealed = true;
            portal.unlockWorldFlag = "FLAG_JULINGSHEN_DEFEATED";
            portal.sealReason = "阊阖古禁未解 · 需先击败镇关巨灵神";

            sb.AppendLine($"  Wired T9 Summit Finale Portal '{pGo.name}' @ {pGo.transform.position:F2} (unlockFlag={portal.unlockWorldFlag})");
        }

        // Restore original tier active states
        if (realmCtrl != null)
        {
            for (int i = 0; i < realmCtrl.profiles.Length; i++)
                if (realmCtrl.profiles[i].tierRoot != null) realmCtrl.profiles[i].tierRoot.SetActive(origActive[i]);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("  Saved Act 3 cleanly.");
    }

    static void FixPlayerCameraAndGameFlow(Scene scene, StringBuilder sb)
    {
        var playerGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (playerGo != null)
        {
            if (playerGo.tag != "Player")
            {
                playerGo.tag = "Player";
                sb.AppendLine("  Fixed Player.tag: 'Untagged' -> 'Player'");
            }
            var cp = playerGo.GetComponent<CheckpointManager>();
            if (cp != null && cp.enabled)
            {
                cp.enabled = false;
                sb.AppendLine("  Disabled legacy CheckpointManager on Player (prevents cross-act Y=-75m respawn poisoning)");
            }
            var gf = UnityEngine.Object.FindObjectOfType<GameFlow>(true);
            if (gf != null && gf.player == null)
            {
                gf.player = playerGo.GetComponent<Damageable>();
                sb.AppendLine("  Wired GameFlow.player -> Player Damageable");
            }
            var cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (cam != null)
            {
                var tpc = cam.GetComponent<ThirdPersonCamera>();
                if (tpc != null && tpc.target == null)
                {
                    tpc.target = playerGo.transform;
                    sb.AppendLine("  Wired MainCamera ThirdPersonCamera.target -> Player");
                }
                if (Vector3.Distance(cam.transform.position, playerGo.transform.position) > 20f)
                {
                    Vector3 oldCam = cam.transform.position;
                    cam.transform.position = playerGo.transform.position + new Vector3(0f, 2.5f, -5.2f);
                    cam.transform.LookAt(playerGo.transform.position + Vector3.up * 1.4f);
                    sb.AppendLine($"  Repositioned MainCamera from stale {oldCam:F1} -> behind Player {cam.transform.position:F1}");
                }
            }
        }
    }

    static GameObject MoveMainMenuToInactiveHost(Scene scene, StringBuilder sb)
    {
        var hud = GameObject.Find("TravelHUD");
        if (hud == null)
        {
            sb.AppendLine("  ! TravelHUD not found");
            return null;
        }

        Transform hostTr = hud.transform.Find("V79_TitleMenuHost");
        GameObject hostGo = hostTr != null ? hostTr.gameObject : new GameObject("V79_TitleMenuHost");
        hostGo.transform.SetParent(hud.transform, false);
        hostGo.SetActive(false);

        var mmOnHud = hud.GetComponent<MainMenu>();
        if (mmOnHud != null)
        {
            if (hostGo.GetComponent<MainMenu>() == null)
            {
                UnityEditorInternal.ComponentUtility.CopyComponent(mmOnHud);
                UnityEditorInternal.ComponentUtility.PasteComponentAsNew(hostGo);
            }
            UnityEngine.Object.DestroyImmediate(mmOnHud);
            sb.AppendLine("  Moved MainMenu from TravelHUD -> inactive TravelHUD/V79_TitleMenuHost");
        }
        else if (hostGo.GetComponent<MainMenu>() == null)
        {
            hostGo.AddComponent<MainMenu>();
            sb.AppendLine("  Added MainMenu on inactive TravelHUD/V79_TitleMenuHost");
        }
        else
        {
            sb.AppendLine("  TravelHUD/V79_TitleMenuHost already hosts MainMenu cleanly (inactive)");
        }
        return hostGo;
    }

    static void EnsureFlowBridge(Scene scene, bool suppressTitle, GameObject titleHost, StringBuilder sb)
    {
        var bridge = UnityEngine.Object.FindObjectOfType<RealmActFlowBridge>(true);
        if (bridge == null)
        {
            var go = new GameObject("V79_RealmActFlowBridge");
            bridge = go.AddComponent<RealmActFlowBridge>();
        }
        bridge.suppressTitleOnCrossActArrival = suppressTitle;
        bridge.titleMenuHost = titleHost;
        sb.AppendLine($"  Wired RealmActFlowBridge (suppressTitle={suppressTitle}, titleHost={(titleHost ? titleHost.name : "NULL")})");
    }
}
