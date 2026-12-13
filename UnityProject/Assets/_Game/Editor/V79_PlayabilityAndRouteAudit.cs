using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zaomeng;
using Zaomeng.Realms;
using Zaomeng.Systems;

public static class V79_PlayabilityAndRouteAudit
{
    static readonly string[] TargetScenes =
    {
        "Assets/_Game/Scenes/Underworld_URP_Candidate.unity",
        "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity",
        "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity"
    };

    const string ReportPath = "./_local_artifacts";

    [MenuItem("Tools/Zaomeng/V79 Playability & Route Full Audit")]
    public static void RunAudit()
    {
        var sb = new StringBuilder();
        sb.AppendLine("==========================================================================");
        sb.AppendLine("  V79 FULL-SCENES NON-CHARACTER PLAYABILITY, COLLIDER, TRIGGER & FLOW AUDIT");
        sb.AppendLine($"  Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine("==========================================================================");

        // Check BuildSettings scenes first
        sb.AppendLine("\n[BUILD SETTINGS SCENES]");
        var buildSceneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < EditorBuildSettings.scenes.Length; i++)
        {
            var s = EditorBuildSettings.scenes[i];
            string nm = Path.GetFileNameWithoutExtension(s.path);
            if (s.enabled) buildSceneNames.Add(nm);
            sb.AppendLine($"  [{i}] enabled={s.enabled} name={nm} path={s.path}");
        }

        foreach (string scenePath in TargetScenes)
        {
            if (!File.Exists(scenePath))
            {
                sb.AppendLine($"\n!!! MISSING SCENE: {scenePath}");
                continue;
            }
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            AuditScene(scene, buildSceneNames, sb);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[V79_Audit] DONE -> {ReportPath}");
    }

    static void AuditScene(Scene scene, HashSet<string> buildScenes, StringBuilder sb)
    {
        sb.AppendLine("\n==========================================================================");
        sb.AppendLine($"SCENE: {scene.name} ({scene.path})");
        sb.AppendLine("==========================================================================");

        // 1. Missing Scripts / AudioListeners / EventSystems / Broken MeshColliders
        int missingScripts = 0;
        int nullMeshColliders = 0;
        int brokenMaterials = 0;
        int nullAudioSources = 0;
        var allGos = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(g => g.scene == scene).ToArray();

        foreach (var go in allGos)
        {
            var comps = go.GetComponents<Component>();
            foreach (var c in comps)
                if (c == null) missingScripts++;
        }

        var listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>(true)
            .Where(l => l.gameObject.scene == scene).ToArray();
        var activeListeners = listeners.Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
        var eventSystems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true)
            .Where(e => e.gameObject.scene == scene).ToArray();

        foreach (var mc in UnityEngine.Object.FindObjectsOfType<MeshCollider>(true))
        {
            if (mc.gameObject.scene != scene) continue;
            if (mc.enabled && mc.gameObject.activeInHierarchy && mc.sharedMesh == null)
                nullMeshColliders++;
        }

        var brokenMatList = new List<string>();
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
        {
            if (r.gameObject.scene != scene || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].shader == null || mats[i].shader.name == "Hidden/InternalErrorShader")
                {
                    brokenMaterials++;
                    if (brokenMatList.Count < 10)
                        brokenMatList.Add($"{GetPath(r.transform)}[slot {i}]");
                }
            }
        }

        var nullAudioList = new List<string>();
        foreach (var a in UnityEngine.Object.FindObjectsOfType<AudioSource>(true))
        {
            if (a.gameObject.scene != scene || !a.enabled || !a.gameObject.activeInHierarchy) continue;
            if (a.playOnAwake && a.clip == null)
            {
                nullAudioSources++;
                if (nullAudioList.Count < 8) nullAudioList.Add(GetPath(a.transform));
            }
        }

        sb.AppendLine($"[SANITY] GOs={allGos.Length}, MissingScripts={missingScripts}, NullActiveMeshColliders={nullMeshColliders}, BrokenActiveMats={brokenMaterials}, NullPlayOnAwakeAudio={nullAudioSources}");
        sb.AppendLine($"[AUDIO/UI] AudioListeners(total={listeners.Length}, active={activeListeners.Length}: {string.Join(", ", activeListeners.Select(l => l.gameObject.name))}), EventSystems={eventSystems.Length}");
        if (brokenMatList.Count > 0) sb.AppendLine($"  BrokenMats: {string.Join("; ", brokenMatList)}");
        if (nullAudioList.Count > 0) sb.AppendLine($"  NullPlayOnAwakeAudio: {string.Join("; ", nullAudioList)}");

        // 2. Key Systems: TravelHUD, MainMenu, GameFlow, CheckpointManager, UnderworldPreview, ToD, RealmController
        sb.AppendLine("\n[SYSTEMS & FLOW WIRING]");
        var mainMenus = UnityEngine.Object.FindObjectsOfType<MainMenu>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var m in mainMenus)
            sb.AppendLine($"  MainMenu: go='{GetPath(m.transform)}' activeInHierarchy={m.gameObject.activeInHierarchy} enabled={m.enabled}");

        var gameFlows = UnityEngine.Object.FindObjectsOfType<GameFlow>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var gf in gameFlows)
            sb.AppendLine($"  GameFlow: go='{GetPath(gf.transform)}' active={gf.gameObject.activeInHierarchy} enabled={gf.enabled} player={(gf.player ? gf.player.name : "NULL")} boss={(gf.boss ? gf.boss.name : "NULL")}");

        var checkpoints = UnityEngine.Object.FindObjectsOfType<CheckpointManager>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var cp in checkpoints)
            sb.AppendLine($"  CheckpointManager: go='{GetPath(cp.transform)}' active={cp.gameObject.activeInHierarchy} enabled={cp.enabled} player={(cp.player ? cp.player.name : "NULL")} marks={cp.zMarks?.Length}");

        var uwPrevs = UnityEngine.Object.FindObjectsOfType<UnderworldPreview>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var uw in uwPrevs)
            sb.AppendLine($"  UnderworldPreview: go='{GetPath(uw.transform)}' active={uw.gameObject.activeInHierarchy} enabled={uw.enabled} mainCampaign={uw.mainCampaign}");

        var tods = UnityEngine.Object.FindObjectsOfType<NineHeavenTimeOfDayController>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var tod in tods)
            sb.AppendLine($"  TimeOfDayController: go='{GetPath(tod.transform)}' active={tod.gameObject.activeInHierarchy} enabled={tod.enabled} curatedDefault={tod.useCuratedDefault} hours={tod.timeOfDayHours:F2} keySun={(tod.keyDirectionalLight ? tod.keyDirectionalLight.name : "NULL")} vol={(tod.globalVolume ? tod.globalVolume.name : "NULL")}");

        var audioDirs = UnityEngine.Object.FindObjectsOfType<RealmSpatialAudioDirector>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var ad in audioDirs)
            sb.AppendLine($"  RealmSpatialAudioDirector: go='{GetPath(ad.transform)}' mode={ad.actMode} enabled={ad.enabled}");

        var vistaDirs = UnityEngine.Object.FindObjectsOfType<RealmCinematicVistaDirector>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var vd in vistaDirs)
            sb.AppendLine($"  RealmCinematicVistaDirector: go='{GetPath(vd.transform)}' actId={vd.actId} enabled={vd.enabled}");

        var surfDirs = UnityEngine.Object.FindObjectsOfType<RealmSurfaceMicroInteraction>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var sd in surfDirs)
            sb.AppendLine($"  RealmSurfaceMicroInteraction: go='{GetPath(sd.transform)}' uw={sd.isUnderworldAct} act3={sd.isAct3MultiTier} enabled={sd.enabled}");

        var uwAtmos = UnityEngine.Object.FindObjectsOfType<UnderworldURPAtmosphereController>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var ua in uwAtmos)
            sb.AppendLine($"  UnderworldURPAtmosphereController: go='{GetPath(ua.transform)}' enabled={ua.enabled}");

        var uwOpen = UnityEngine.Object.FindObjectsOfType<UnderworldOpeningEncounterDirector>(true).Where(x => x.gameObject.scene == scene).ToArray();
        foreach (var uo in uwOpen)
            sb.AppendLine($"  UnderworldOpeningEncounterDirector: go='{GetPath(uo.transform)}' enabled={uo.enabled}");

        // 3. Player & Camera check
        sb.AppendLine("\n[PLAYER & CAMERA]");
        var playerGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (playerGo != null)
        {
            var cc = playerGo.GetComponent<CharacterController>();
            var respawn = playerGo.GetComponent<PlayerRespawn>();
            var tc = playerGo.GetComponent<TravelController>();
            var motor = playerGo.GetComponent<Motor3D>();
            Physics.SyncTransforms();
            string groundStr = ProbeGround(playerGo.transform.position, 2.5f, 8f);
            sb.AppendLine($"  Player: pos={playerGo.transform.position:F2} active={playerGo.activeInHierarchy} CC={(cc ? $"r={cc.radius:F2},h={cc.height:F2},step={cc.stepOffset:F2},slope={cc.slopeLimit:F0}" : "NONE")} Motor={(motor != null)} TC={(tc != null)} Respawn={(respawn != null)}");
            sb.AppendLine($"  Player Ground Probe: {groundStr}");
        }
        else
        {
            sb.AppendLine("  !!! NO Player GameObject in scene (relies on NineHeavenSceneBinder)");
        }

        var cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
        if (cam != null)
        {
            var tpc = cam.GetComponent<ThirdPersonCamera>();
            sb.AppendLine($"  MainCamera: go='{cam.name}' pos={cam.transform.position:F2} near={cam.nearClipPlane} far={cam.farClipPlane} hdr={cam.allowHDR} TPC={(tpc ? $"enabled={tpc.enabled},target={(tpc.target ? tpc.target.name : "NULL")}" : "NONE")}");
        }

        // 4. River renderer check (especially important for Act 1 PlayerRespawn.CheckDrown!)
        var riverRenderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true)
            .Where(r => r.gameObject.scene == scene && (r.name.IndexOf("river", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("naihe", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0))
            .ToArray();
        if (riverRenderers.Length > 0)
        {
            sb.AppendLine("\n[WATER / RIVER RENDERERS]");
            foreach (var rr in riverRenderers)
            {
                var col = rr.GetComponent<Collider>();
                bool matchesRespawnQuery = rr.enabled && rr.gameObject.activeInHierarchy && rr.name.IndexOf("river", StringComparison.OrdinalIgnoreCase) >= 0;
                sb.AppendLine($"  '{rr.name}' active={rr.gameObject.activeInHierarchy} enabled={rr.enabled} matchesRespawnRiver={matchesRespawnQuery} bounds={rr.bounds.center:F1} size={rr.bounds.size:F1} collider={(col ? $"{col.GetType().Name}(en={col.enabled},trig={col.isTrigger})" : "NONE")}");
            }
        }

        // 5. Portals Audit
        var portals = UnityEngine.Object.FindObjectsOfType<NineHeavenRealmPortal>(true)
            .Where(p => p.gameObject.scene == scene).ToArray();
        var realmCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
        sb.AppendLine($"\n[PORTALS ({portals.Length})]");
        foreach (var p in portals)
        {
            string srcGround = ProbeGroundWithTierActivation(p.transform.position, realmCtrl, GetTierIndexForY(p.transform.position.y, realmCtrl));
            string destInfo;
            if (p.mode == NineHeavenRealmPortal.PortalMode.LoadScene)
            {
                bool inBuild = buildScenes.Contains(p.targetSceneName);
                destInfo = $"LoadScene '{p.targetSceneName}' inBuildSettings={inBuild}";
            }
            else
            {
                string dstGround = ProbeGroundWithTierActivation(p.targetWorldPosition, realmCtrl, p.targetRealmProfileIndex);
                destInfo = $"TeleportInScene pos={p.targetWorldPosition:F2} profIdx={p.targetRealmProfileIndex} destGround=[{dstGround}]";
            }
            sb.AppendLine($"  Portal '{p.name}' active={p.gameObject.activeInHierarchy} label='{p.portalLabel}' pos={p.transform.position:F2} rad={p.triggerRadius:F1} key={p.requireInteractKey}({p.interactKey}) sealed={p.isSealed}");
            sb.AppendLine($"    srcGround=[{srcGround}]");
            sb.AppendLine($"    -> {destInfo}");
        }

        // 6. Act 1 Specific Landmarks & Puzzles
        if (scene.name.IndexOf("Underworld", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            AuditAct1Specifics(scene, sb);
        }

        // 7. Act 2 Specific Route & Collider Sweep
        if (scene.name.IndexOf("T1_J1_T2", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            AuditAct2Specifics(scene, sb);
        }

        // 8. Act 3 Multi-Tier Profiles, Anchors, Walkability & Collider Sweep
        if (realmCtrl != null)
        {
            AuditAct3Specifics(scene, realmCtrl, sb);
        }

        // 9. WorldAnchors Grounding Check (all scenes)
        AuditWorldAnchors(scene, realmCtrl, sb);

        // 10. Walkable-Named Visual Meshes Without Colliders Check
        AuditWalkableSurfaceColliders(scene, realmCtrl, sb);
    }

    static void AuditAct1Specifics(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("\n[ACT 1 UNDERWORLD ROUTE & MECHANICS AUDIT]");

        // Check WheelHall spawn point used by UnderworldURPAtmosphereController
        var hall = GameObject.Find("WheelHallLit");
        if (hall != null)
        {
            Vector3 wp = hall.transform.TransformPoint(new Vector3(23.0f, 1.40f, 0.0f));
            sb.AppendLine($"  WheelHall spawn target={wp:F2} ground=[{ProbeGround(wp, 5f, 14f)}]");
        }
        else sb.AppendLine("  !!! WheelHallLit NOT FOUND!");

        // Check UnderworldOpeningEncounterDirector landmarks
        string[] landmarkNames = { "JudgeDesk", "Ledger", "KarmaMirror", "UH10", "V34_UW_GhostGate_BossTerrace", "V25_Portal_Underworld_To_NineHeaven_T1", "NaiheBridge" };
        foreach (var key in landmarkNames)
        {
            var found = UnityEngine.Object.FindObjectsOfType<Transform>(true)
                .Where(t => t.gameObject.scene == scene && t.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                .Take(4).ToArray();
            foreach (var t in found)
                sb.AppendLine($"  Landmark '{t.name}' active={t.gameObject.activeInHierarchy} pos={t.position:F2} ground=[{ProbeGround(t.position, 3f, 10f)}]");
        }

        // Check legacy interactive puzzle components
        var winches = UnityEngine.Object.FindObjectsOfType<UnderworldWinchBridge>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var breakIce = UnityEngine.Object.FindObjectsOfType<UnderworldBreakableIce>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var iceBars = UnityEngine.Object.FindObjectsOfType<UnderworldIceBarrier>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var illWalls = UnityEngine.Object.FindObjectsOfType<UnderworldIllusionWall>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var ledgers = UnityEngine.Object.FindObjectsOfType<UnderworldLedgerPickup>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var mirrors = UnityEngine.Object.FindObjectsOfType<UnderworldKarmaMirror>(true).Where(x => x.gameObject.scene == scene).ToArray();
        var hazards = UnityEngine.Object.FindObjectsOfType<HazardVolume>(true).Where(x => x.gameObject.scene == scene).ToArray();
        sb.AppendLine($"  Puzzles/Hazards: WinchBridge={winches.Length}, BreakableIce={breakIce.Length}, IceBarrier={iceBars.Length}, IllusionWall={illWalls.Length}, LedgerPickup={ledgers.Length}, KarmaMirror={mirrors.Length}, HazardVolumes={hazards.Length}");
        foreach (var w in winches) sb.AppendLine($"    Winch '{w.name}' active={w.gameObject.activeInHierarchy} enabled={w.enabled} pos={w.transform.position:F2}");
        foreach (var b in breakIce) sb.AppendLine($"    BreakableIce '{b.name}' active={b.gameObject.activeInHierarchy} enabled={b.enabled} pos={b.transform.position:F2}");
        foreach (var b in iceBars) sb.AppendLine($"    IceBarrier '{b.name}' active={b.gameObject.activeInHierarchy} enabled={b.enabled} pos={b.transform.position:F2}");
        foreach (var b in illWalls) sb.AppendLine($"    IllusionWall '{b.name}' active={b.gameObject.activeInHierarchy} enabled={b.enabled} pos={b.transform.position:F2}");
        foreach (var h in hazards) sb.AppendLine($"    HazardVolume '{h.name}' active={h.gameObject.activeInHierarchy} enabled={h.enabled} pos={h.transform.position:F2}");

        // Probe Act 1 stair flights & main corridor waypoints (WheelHall -> S1 -> S2 -> S3 -> S4)
        var flightRoots = UnityEngine.Object.FindObjectsOfType<Transform>(true)
            .Where(t => t.gameObject.scene == scene && t.gameObject.activeInHierarchy &&
                (t.name.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Stair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Landing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Terrace", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Walkway", StringComparison.OrdinalIgnoreCase) >= 0))
            .ToArray();

        int noColCount = 0;
        var noColSamples = new List<string>();
        foreach (var tr in flightRoots)
        {
            var r = tr.GetComponent<Renderer>();
            if (r == null || !r.enabled) continue;
            if (r.bounds.size.x < 1.2f && r.bounds.size.z < 1.2f) continue;
            if (tr.name.IndexOf("Rail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tr.name.IndexOf("Lantern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tr.name.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tr.name.IndexOf("Moss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tr.name.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            // Check if raycast from slightly above bounds center hits ANY collider within 1.5m of bounds top
            Vector3 c = r.bounds.center;
            Vector3 probe = new Vector3(c.x, r.bounds.max.y + 0.6f, c.z);
            bool hit = Physics.Raycast(probe, Vector3.down, out RaycastHit h, r.bounds.size.y + 1.5f, ~0, QueryTriggerInteraction.Ignore);
            if (!hit)
            {
                noColCount++;
                if (noColSamples.Count < 15)
                    noColSamples.Add($"{tr.name} @ {c:F1} size={r.bounds.size:F1}");
            }
        }
        sb.AppendLine($"  Act1 Stair/Bridge/Landing Visuals Missing Collider Below Top: {noColCount}");
        foreach (var s in noColSamples) sb.AppendLine($"    ! NO_COLLIDER: {s}");
    }

    static void AuditAct2Specifics(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("\n[ACT 2 NINE HEAVENS (T1-J1-T2) ROUTE WALKABILITY AUDIT]");
        var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true)
            .Where(a => a.gameObject.scene == scene)
            .OrderBy(a => a.anchorId, StringComparer.OrdinalIgnoreCase).ToList();

        var waypoints = new List<(string name, Vector3 pos)>();
        var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
        if (player != null) waypoints.Add(("Spawn", player.transform.position));
        foreach (var a in anchors) waypoints.Add((a.anchorId, a.transform.position));
        var portal = UnityEngine.Object.FindObjectsOfType<NineHeavenRealmPortal>(true).FirstOrDefault(p => p.gameObject.scene == scene);
        if (portal != null) waypoints.Add((portal.name, portal.transform.position));

        // Sample ground along consecutive segments along Z
        var ordered = waypoints.OrderBy(w => w.pos.z).ToList();
        for (int i = 0; i < ordered.Count - 1; i++)
        {
            var a = ordered[i];
            var b = ordered[i + 1];
            float dist = Vector3.Distance(a.pos, b.pos);
            int samples = Mathf.Clamp(Mathf.CeilToInt(dist / 2.5f), 2, 24);
            int holes = 0;
            float maxStep = 0f;
            float prevY = float.NaN;
            Vector3 firstHole = Vector3.zero;
            for (int s = 0; s <= samples; s++)
            {
                float t = s / (float)samples;
                Vector3 p = Vector3.Lerp(a.pos, b.pos, t);
                if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit h, 18f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!float.IsNaN(prevY))
                        maxStep = Mathf.Max(maxStep, Mathf.Abs(h.point.y - prevY));
                    prevY = h.point.y;
                }
                else
                {
                    if (holes == 0) firstHole = p;
                    holes++;
                }
            }
            if (holes > 0 || maxStep > 2.2f)
                sb.AppendLine($"  Segment {a.name}({a.pos:F1}) -> {b.name}({b.pos:F1}) dist={dist:F1}m: holes={holes}/{samples + 1} (first@{firstHole:F1}) maxDeltaY={maxStep:F2}m");
        }
        sb.AppendLine($"  Act2 ordered Z-route waypoints checked: {ordered.Count}");
    }

    static void AuditAct3Specifics(Scene scene, NineHeavenURPRealmController ctrl, StringBuilder sb)
    {
        sb.AppendLine($"\n[ACT 3 MULTI-TIER AUDIT (profiles={ctrl.profiles.Length}, enableTierCulling={ctrl.enableTierCulling}, keepAdj={ctrl.keepAdjacentTierRange})]");

        // Remember original active states
        bool[] origActive = new bool[ctrl.profiles.Length];
        for (int i = 0; i < ctrl.profiles.Length; i++)
            origActive[i] = ctrl.profiles[i].tierRoot != null && ctrl.profiles[i].tierRoot.activeSelf;

        for (int i = 0; i < ctrl.profiles.Length; i++)
        {
            var prof = ctrl.profiles[i];
            if (prof.tierRoot != null) prof.tierRoot.SetActive(true);
            Physics.SyncTransforms();

            Vector3 origin = prof.tierRoot ? prof.tierRoot.transform.position : Vector3.zero;
            Vector3 warpSpawn = origin + new Vector3(0f, 0.35f, -5.5f);
            string warpProbe = ProbeGround(warpSpawn, 4f, 12f);

            // Find all portals & anchors in this tier
            string prefix = (prof.tierId ?? "").Split('_')[0]; // T3, T4, ...
            var tierAnchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true)
                .Where(a => a.gameObject.scene == scene && a.anchorId.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
                .OrderBy(a => a.anchorId).ToArray();

            int badAnchors = 0;
            var badAnchorNotes = new List<string>();
            foreach (var a in tierAnchors)
            {
                if (!Physics.Raycast(a.transform.position + Vector3.up * 3.5f, Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore))
                {
                    badAnchors++;
                    badAnchorNotes.Add($"{a.anchorId}@{a.transform.position:F1}:NO_FLOOR");
                }
                else
                {
                    float dy = a.transform.position.y - h.point.y;
                    if (dy < -0.4f || dy > 1.8f)
                    {
                        badAnchors++;
                        badAnchorNotes.Add($"{a.anchorId}@{a.transform.position:F1}:dy={dy:F2}m({h.collider.name})");
                    }
                }
            }

            sb.AppendLine($"  [{i}] {prof.tierId} Y=[{prof.minAltitudeY:F0}..{prof.maxAltitudeY:F0}] root={(prof.tierRoot ? prof.tierRoot.name : "NULL")} rootPos={origin:F1} sky={(prof.skyboxMat ? prof.skyboxMat.name : "NULL")}");
            sb.AppendLine($"      WarpSpawn({warpSpawn:F1}) -> [{warpProbe}] | Anchors={tierAnchors.Length}, OffGroundAnchors={badAnchors}");
            foreach (var bn in badAnchorNotes) sb.AppendLine($"      ! ANCHOR_ISSUE: {bn}");
        }

        // Restore original active states
        for (int i = 0; i < ctrl.profiles.Length; i++)
            if (ctrl.profiles[i].tierRoot != null) ctrl.profiles[i].tierRoot.SetActive(origActive[i]);
    }

    static void AuditWorldAnchors(Scene scene, NineHeavenURPRealmController ctrl, StringBuilder sb)
    {
        var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true)
            .Where(a => a.gameObject.scene == scene).OrderBy(a => a.anchorId).ToArray();
        sb.AppendLine($"\n[WORLD ANCHORS ({anchors.Length})]");
        if (ctrl != null)
        {
            foreach (var p in ctrl.profiles) if (p.tierRoot != null) p.tierRoot.SetActive(true);
            Physics.SyncTransforms();
        }
        int floatCount = 0;
        int buriedCount = 0;
        int noFloorCount = 0;
        foreach (var a in anchors)
        {
            if (!Physics.Raycast(a.transform.position + Vector3.up * 3.0f, Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                noFloorCount++;
                sb.AppendLine($"  ! NO_FLOOR: {a.anchorId} ({a.zoneId}) @ {a.transform.position:F2}");
            }
            else
            {
                float dy = a.transform.position.y - h.point.y;
                if (dy > 1.4f)
                {
                    floatCount++;
                    sb.AppendLine($"  ! FLOATING (+{dy:F2}m): {a.anchorId} @ {a.transform.position:F2} over '{h.collider.name}' y={h.point.y:F2}");
                }
                else if (dy < -0.35f)
                {
                    buriedCount++;
                    sb.AppendLine($"  ! BURIED ({dy:F2}m): {a.anchorId} @ {a.transform.position:F2} under '{h.collider.name}' y={h.point.y:F2}");
                }
            }
        }
        sb.AppendLine($"  Summary: total={anchors.Length}, noFloor={noFloorCount}, floating(>1.4m)={floatCount}, buried(<-0.35m)={buriedCount}");
    }

    static void AuditWalkableSurfaceColliders(Scene scene, NineHeavenURPRealmController ctrl, StringBuilder sb)
    {
        sb.AppendLine("\n[WALKABLE-SURFACE COLLIDER COVERAGE CHECK]");
        if (ctrl != null)
        {
            foreach (var p in ctrl.profiles) if (p.tierRoot != null) p.tierRoot.SetActive(true);
            Physics.SyncTransforms();
        }

        string[] walkKeys = { "bridge", "stair", "step", "deck", "plaza", "terrace", "courtyard", "walkway", "landing", "road", "path", "platform", "boardwalk", "causeway" };
        string[] ignoreKeys = { "rail", "balustrade", "lantern", "lamp", "pillar", "column", "roof", "eave", "moss", "decal", "puddle", "trim", "post", "fence", "sign", "fx", "vfx", "mist", "fog", "cloud", "banner", "flag", "chain", "rope", "grass", "flower", "leaf", "vine", "shadow", "quad", "proxy" };

        var missing = new List<string>();
        foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
        {
            if (r.gameObject.scene != scene || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            string nm = r.name.ToLowerInvariant();
            bool isWalk = false;
            for (int k = 0; k < walkKeys.Length; k++) if (nm.Contains(walkKeys[k])) { isWalk = true; break; }
            if (!isWalk) continue;

            bool isIgnore = false;
            for (int k = 0; k < ignoreKeys.Length; k++) if (nm.Contains(ignoreKeys[k])) { isIgnore = true; break; }
            if (isIgnore) continue;

            if (r.bounds.size.x < 1.5f && r.bounds.size.z < 1.5f) continue;

            // Test center & 2 ends for ANY collider underneath top surface
            Vector3 c = r.bounds.center;
            float topY = r.bounds.max.y;
            bool hitC = Physics.Raycast(new Vector3(c.x, topY + 0.5f, c.z), Vector3.down, out RaycastHit hc, r.bounds.size.y + 1.2f, ~0, QueryTriggerInteraction.Ignore);
            if (!hitC)
            {
                missing.Add($"{GetPath(r.transform)} pos={c:F1} size={r.bounds.size:F1}");
            }
        }
        sb.AppendLine($"  Walkable-named meshes with NO collider hit at top-center: {missing.Count}");
        for (int i = 0; i < Mathf.Min(35, missing.Count); i++)
            sb.AppendLine($"    ! UNCOLLIDED: {missing[i]}");
        if (missing.Count > 35) sb.AppendLine($"    ... (+{missing.Count - 35} more)");
    }

    static int GetTierIndexForY(float y, NineHeavenURPRealmController ctrl)
    {
        if (ctrl == null || ctrl.profiles == null) return -1;
        int best = 0;
        for (int i = 0; i < ctrl.profiles.Length; i++)
            if (y >= ctrl.profiles[i].minAltitudeY) best = i;
        return best;
    }

    static string ProbeGroundWithTierActivation(Vector3 pos, NineHeavenURPRealmController ctrl, int tierIdx)
    {
        bool prev = false;
        GameObject root = null;
        if (ctrl != null && tierIdx >= 0 && tierIdx < ctrl.profiles.Length && ctrl.profiles[tierIdx].tierRoot != null)
        {
            root = ctrl.profiles[tierIdx].tierRoot;
            prev = root.activeSelf;
            root.SetActive(true);
            Physics.SyncTransforms();
        }
        string res = ProbeGround(pos, 4.0f, 14.0f);
        if (root != null) root.SetActive(prev);
        return res;
    }

    static string ProbeGround(Vector3 pos, float up, float dist)
    {
        if (Physics.Raycast(pos + Vector3.up * up, Vector3.down, out RaycastHit h, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            float dy = pos.y - h.point.y;
            return $"HIT '{h.collider.name}' hitY={h.point.y:F2} (dy={dy:+0.00;-0.00}m, nY={h.normal.y:F2})";
        }
        return "NO_GROUND_HIT!";
    }

    static string GetPath(Transform t)
    {
        var list = new List<string>();
        while (t != null) { list.Add(t.name); t = t.parent; }
        list.Reverse();
        return string.Join("/", list);
    }
}
