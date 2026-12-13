using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V77 Comprehensive Read-Only Deep Forensic Audit across ALL 3 shipping scenes of 《忆西游》:
    /// Act 1 (Underworld_URP_Candidate), Act 2 (NineHeaven_V6_T1_J1_T2), Act 3 (NineHeaven_V6_T3_to_T9_URP).
    /// Audits: Missing Scripts, Null Meshes/Materials/Shaders, Legacy Non-URP Shaders, Pink/Error Shaders,
    /// Texture Import Issues, Player Spawns & WorldAnchors Floor Raycasts, Portal Targets, Negative-Scale Colliders,
    /// Floating Props, Lights/Shadows/Volumes/Probes/AudioListeners/EventSystems/Cameras, Occlusion Data,
    /// Standalone Shader Stripping Risk, plus Player-Eye First-Frame Captures!
    /// </summary>
    public static class V77_FullScenesDeepAudit
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string OutDir    = @"./_local_artifacts";

        static readonly string[] ShippingScenes = { SceneAct1, SceneAct2, SceneAct3 };

        static readonly string[] RuntimeShaderFindList =
        {
            "Hidden/YiXiYou/CinematicGrading",
            "Hidden/Zaomeng/NineHeaven/CinematicPostFX",
            "Zaomeng/InkCloudTransition",
            "Zaomeng/NineHeaven/BossEnergy3A_URP",
            "Zaomeng/NineHeaven/CharAAA_URP",
            "Zaomeng/NineHeaven/CharClothWind_URP",
            "Zaomeng/NineHeaven/GroundCrackAAA",
            "Zaomeng/NineHeaven/SlashAAA",
            "Zaomeng/RealmSkyBlend",
            "Zaomeng/SoftAdditiveParticle",
            "Zaomeng/SoftSmokeParticle",
            "Zaomeng/TitleLiveBackdrop",
            "Zaomeng/UI3A/FrostedPaperPanel",
            "Zaomeng/UI3A/GoldFoilFlow",
            "Zaomeng/UI3A/InkWashDissolve",
            "Zaomeng/UI3A/KintsugiMindscape",
            "Zaomeng/WukongV4/InkGoldTrail_URP",
            "Zaomeng/WukongV4/ShockwaveCloudRing_URP",
            "Zaomeng/WukongV4/SoftParticle_URP",
            "Zaomeng/NineHeaven/PhysicalWater_URP",
            "Zaomeng/NineHeaven/AmbientParticle_URP",
            "Zaomeng/Underworld/NaiRiver_URP",
            "Zaomeng/Underworld/BossFlipbookFire_URP",
            "Zaomeng/Underworld/BossBrazierFire_URP",
        };

        public static void RunFullDeepAudit()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V77 FULL-GAME DEEP SCENE AUDIT REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            var sceneReferencedShaders = new HashSet<string>();

            // 1. Audit Project-wide Build & Shader Safety
            AuditProjectSettings(sb);

            // 2. Audit each of the 3 shipping scenes thoroughly
            AuditScene(SceneAct1, "Act1_Underworld", sb, sceneReferencedShaders, true);
            AuditScene(SceneAct2, "Act2_NineHeaven_T1T2", sb, sceneReferencedShaders, false);
            AuditScene(SceneAct3, "Act3_NineHeaven_T3T9", sb, sceneReferencedShaders, false);

            // 3. Cross-check Resources/ prefabs & materials for shader references
            CollectResourcesShaders(sceneReferencedShaders);
            AuditRuntimeShaderInclusion(sb, sceneReferencedShaders);

            string rptPath = Path.Combine(OutDir, "v77_deep_audit_report.txt");
            File.WriteAllText(rptPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V77_AUDIT_DONE] Report written to: " + rptPath);
        }

        static void AuditProjectSettings(StringBuilder sb)
        {
            sb.AppendLine("\n[PROJECT SETTINGS]");
            var rp = GraphicsSettings.defaultRenderPipeline;
            sb.AppendLine($"  DefaultRenderPipeline: {(rp ? rp.name : "NULL")}");
            sb.AppendLine($"  QualityRenderPipeline: {(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "NULL")}");
            sb.AppendLine($"  ColorSpace: {PlayerSettings.colorSpace}");
            sb.AppendLine("  EditorBuildSettings.scenes:");
            foreach (var es in EditorBuildSettings.scenes)
                sb.AppendLine($"    [{(es.enabled ? "ON " : "OFF")}] {es.path} (exists={File.Exists(Path.Combine(Application.dataPath, "../" + es.path))})");
        }

        static void AuditScene(string scenePath, string label, StringBuilder sb, HashSet<string> usedShaders, bool isUnderworld)
        {
            sb.AppendLine($"\n=================================================================");
            sb.AppendLine($"[SCENE] {label} ({scenePath})");
            sb.AppendLine($"=================================================================");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var allGos = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(g => g != null && g.scene == scene).ToList();
            var activeGos = allGos.Where(g => g.activeInHierarchy).ToList();
            sb.AppendLine($"  GameObjects: total={allGos.Count} | activeInHierarchy={activeGos.Count}");

            // A. Missing Scripts
            var missingScripts = new List<string>();
            foreach (var go in allGos)
            {
                var comps = go.GetComponents<Component>();
                for (int i = 0; i < comps.Length; i++)
                {
                    if (comps[i] == null)
                        missingScripts.Add($"{GetPath(go)} (active={go.activeInHierarchy})");
                }
            }
            sb.AppendLine($"  [A1] Missing Scripts: {missingScripts.Count}");
            foreach (var ms in missingScripts.Take(30)) sb.AppendLine("    - " + ms);

            // B. Meshes, Materials, Shaders
            var nullMeshes = new List<string>();
            var brokenMats = new List<string>();
            var legacyBuiltInMats = new List<string>();
            var pinkParticleMats = new List<string>();
            int activeMR = 0, activeSMR = 0, shadowCasters = 0;

            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                if (r == null || r.gameObject.scene != scene) continue;
                bool act = r.enabled && r.gameObject.activeInHierarchy;
                if (act)
                {
                    if (r is MeshRenderer) activeMR++;
                    else if (r is SkinnedMeshRenderer) activeSMR++;
                    if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCasters++;
                }

                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (act && (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0))
                        nullMeshes.Add($"{GetPath(r.gameObject)} (MeshRenderer missing/empty mesh)");
                }
                else if (r is SkinnedMeshRenderer smr)
                {
                    if (act && (smr.sharedMesh == null || smr.sharedMesh.vertexCount == 0))
                        nullMeshes.Add($"{GetPath(r.gameObject)} (SkinnedMeshRenderer missing/empty mesh)");
                }

                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null)
                    {
                        if (act) brokenMats.Add($"{GetPath(r.gameObject)} mat[{i}]=NULL");
                        continue;
                    }
                    var sh = m.shader;
                    if (sh == null || sh.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(sh))
                    {
                        brokenMats.Add($"{GetPath(r.gameObject)} active={act} mat='{m.name}' shader='{(sh ? sh.name : "NULL")}'");
                        continue;
                    }
                    usedShaders.Add(sh.name);
                    bool isLegacy = sh.name == "Standard" || sh.name == "Standard (Specular setup)"
                        || sh.name.StartsWith("Legacy Shaders/") || sh.name.StartsWith("FX/Water")
                        || sh.name.StartsWith("Nature/") || sh.name.StartsWith("Particles/Standard");
                    if (isLegacy && act)
                    {
                        if (r is ParticleSystemRenderer)
                            pinkParticleMats.Add($"{GetPath(r.gameObject)} mat='{m.name}' shader='{sh.name}'");
                        else
                            legacyBuiltInMats.Add($"{GetPath(r.gameObject)} mat='{m.name}' shader='{sh.name}'");
                    }
                }
            }
            sb.AppendLine($"  [A2] Active Renderers: MeshRenderer={activeMR} | Skinned={activeSMR} | ShadowCasters={shadowCasters}");
            sb.AppendLine($"  [A3] Null/Empty Meshes (active): {nullMeshes.Count}");
            foreach (var x in nullMeshes.Take(25)) sb.AppendLine("    - " + x);
            sb.AppendLine($"  [A4] Broken/Error/Null Materials: {brokenMats.Count}");
            foreach (var x in brokenMats.Take(30)) sb.AppendLine("    - " + x);
            sb.AppendLine($"  [A5] Legacy Built-in Non-URP Active Materials: {legacyBuiltInMats.Count}");
            foreach (var x in legacyBuiltInMats.Take(30)) sb.AppendLine("    - " + x);
            sb.AppendLine($"  [A6] Legacy Particle Materials (active): {pinkParticleMats.Count}");
            foreach (var x in pinkParticleMats.Take(20)) sb.AppendLine("    - " + x);

            // C. Colliders & Negative Scale / Null MeshCollider
            var badColliders = new List<string>();
            int activeColliders = 0;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Collider>(true))
            {
                if (c == null || c.gameObject.scene != scene || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                activeColliders++;
                Vector3 ls = c.transform.lossyScale;
                if (ls.x < 0f || ls.y < 0f || ls.z < 0f)
                {
                    if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider)
                        badColliders.Add($"NegScale PrimitiveCollider: {GetPath(c.gameObject)} scale={ls}");
                }
                if (c is MeshCollider mc)
                {
                    if (mc.sharedMesh == null || mc.sharedMesh.vertexCount == 0)
                        badColliders.Add($"Null MeshCollider: {GetPath(c.gameObject)}");
                    else if (Mathf.Abs(ls.x) < 1e-4f || Mathf.Abs(ls.y) < 1e-4f || Mathf.Abs(ls.z) < 1e-4f)
                        badColliders.Add($"ZeroScale MeshCollider: {GetPath(c.gameObject)} scale={ls}");
                }
            }
            sb.AppendLine($"  [B1] Active Colliders: {activeColliders} | Bad Colliders: {badColliders.Count}");
            foreach (var x in badColliders.Take(25)) sb.AppendLine("    - " + x);

            // D. Player Spawn & WorldAnchor Grounding Raycasts
            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (player != null)
            {
                Vector3 pp = player.transform.position;
                bool hitFloor = RaycastFloor(pp + Vector3.up * 1.4f, 12f, out RaycastHit hit, player.transform);
                float gap = hitFloor ? (pp.y - hit.point.y) : 999f;
                sb.AppendLine($"  [B2] Player Spawn: pos={pp:F2} | floorHit={hitFloor} | gap={gap:F3}m | hitCol={(hitFloor ? hit.collider.name : "NONE")} @ {(hitFloor ? hit.point.ToString("F2") : "-")}");
            }
            else
            {
                sb.AppendLine("  [B2] Player Spawn: MISSING!");
            }

            var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true).Where(a => a != null && a.gameObject.scene == scene).ToList();
            var badAnchors = new List<string>();
            // Temporarily enable all tier roots in Act 3 to test anchors cleanly, then restore
            var tierRestore = new List<(GameObject go, bool was)>();
            var nhCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (nhCtrl != null && nhCtrl.profiles != null)
            {
                foreach (var p in nhCtrl.profiles)
                {
                    if (p?.tierRoot != null)
                    {
                        tierRestore.Add((p.tierRoot, p.tierRoot.activeSelf));
                        p.tierRoot.SetActive(true);
                    }
                }
                Physics.SyncTransforms();
            }
            foreach (var a in anchors)
            {
                Vector3 ap = a.transform.position;
                bool hf = RaycastFloor(ap + Vector3.up * 1.6f, 14f, out RaycastHit h, a.transform);
                float gap = hf ? (ap.y - h.point.y) : 999f;
                if (!hf || Mathf.Abs(gap) > 0.65f)
                    badAnchors.Add($"{a.anchorId} @ {ap:F2} -> hit={hf} gap={gap:F2}m col={(hf ? h.collider.name : "NONE")}");
            }
            sb.AppendLine($"  [B3] WorldAnchors: total={anchors.Count} | GroundingAlerts(|gap|>0.65m or no floor)={badAnchors.Count}");
            foreach (var x in badAnchors.Take(30)) sb.AppendLine("    - " + x);

            // E. Scene Portals & Realm Directors Check
            sb.AppendLine("  [B4] Portals, Triggers & Directors:");
            foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                if (mb == null || mb.gameObject.scene != scene) continue;
                string tn = mb.GetType().Name;
                if (tn.Contains("Portal") || tn.Contains("Transition") || tn.Contains("RealmController") || tn.Contains("Director") || tn.Contains("MainMenu") || tn.Contains("BossAI"))
                {
                    sb.AppendLine($"    - {tn} on '{GetPath(mb.gameObject)}' (active={mb.gameObject.activeInHierarchy}, enabled={mb.enabled})");
                    // Inspect public string/Object fields for empty/null clues
                    var fields = mb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                    foreach (var f in fields)
                    {
                        if (f.FieldType == typeof(string) && (f.Name.ToLower().Contains("scene") || f.Name.ToLower().Contains("anchor") || f.Name.ToLower().Contains("target")))
                            sb.AppendLine($"        {f.Name} = '{f.GetValue(mb)}'");
                    }
                }
            }

            // F. Key Prop Grounding Scan (Lanterns, Braziers, Cauldrons, Shrines, Pillars)
            var floatingProps = new List<string>();
            string[] checkKeywords = { "lantern", "brazier", "cauldron", "ding", "incense", "altar", "shrine", "pavilion", "boss" };
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || mr.gameObject.scene != scene || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                string low = mr.name.ToLowerInvariant();
                if (!checkKeywords.Any(k => low.Contains(k))) continue;
                if (low.Contains("flame") || low.Contains("fire") || low.Contains("glow") || low.Contains("halo") || low.Contains("hanging") || low.Contains("suspend") || low.Contains("pendant") || low.Contains("roof") || low.Contains("beam") || low.Contains("quad") || low.Contains("decal") || low.Contains("vfx")) continue;
                Bounds b = mr.bounds;
                if (b.size.y < 0.25f || b.size.x > 16f) continue;
                Vector3 probeOrigin = new Vector3(b.center.x, b.min.y + 0.35f, b.center.z);
                if (RaycastFloor(probeOrigin, 8f, out RaycastHit fh, mr.transform))
                {
                    float gap = b.min.y - fh.point.y;
                    if (gap > 0.28f)
                        floatingProps.Add($"{GetPath(mr.gameObject)} minY={b.min.y:F2} floorY={fh.point.y:F2} GAP=+{gap:F2}m over '{fh.collider.name}'");
                }
            }
            sb.AppendLine($"  [B5] Potential Floating Props (gap>0.28m): {floatingProps.Count}");
            foreach (var x in floatingProps.Take(30)) sb.AppendLine("    - " + x);

            // Restore Act 3 tier roots
            foreach (var (go, was) in tierRestore) if (go) go.SetActive(was);

            // G. Cameras, AudioListeners, EventSystems, Lights, Volumes, ReflectionProbes, Particles, Occlusion
            var cams = UnityEngine.Object.FindObjectsOfType<Camera>(false).Where(c => c.enabled && c.gameObject.scene == scene).ToList();
            var listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>(false).Where(a => a.enabled && a.gameObject.scene == scene).ToList();
            var evSys = UnityEngine.Object.FindObjectsOfType<EventSystem>(false).Where(e => e.enabled && e.gameObject.scene == scene).ToList();
            sb.AppendLine($"  [C1] Active Cameras={cams.Count} | AudioListeners={listeners.Count} | EventSystems={evSys.Count}");
            foreach (var c in cams)
            {
                var uacd = c.GetUniversalAdditionalCameraData();
                sb.AppendLine($"    Cam '{GetPath(c.gameObject)}' tag={c.tag} clear={c.clearFlags} HDR={c.allowHDR} MSAA={c.allowMSAA} PostFX={uacd?.renderPostProcessing} Shadows={uacd?.renderShadows} Near={c.nearClipPlane} Far={c.farClipPlane}");
            }
            if (listeners.Count != 1)
                foreach (var l in listeners) sb.AppendLine($"    [WARN AudioListener] {GetPath(l.gameObject)}");

            var lights = UnityEngine.Object.FindObjectsOfType<Light>(false).Where(l => l.enabled && l.gameObject.scene == scene).ToList();
            int dirL = lights.Count(l => l.type == LightType.Directional);
            int shadL = lights.Count(l => l.shadows != LightShadows.None);
            sb.AppendLine($"  [C2] Active Lights={lights.Count} | Directional={dirL} | ShadowCasters={shadL}");
            foreach (var l in lights.Where(x => x.type == LightType.Directional || x.shadows != LightShadows.None || x.intensity > 120f))
                sb.AppendLine($"    Light '{GetPath(l.gameObject)}' type={l.type} int={l.intensity:F2} range={l.range:F1} shad={l.shadows} col={l.color}");

            var vols = UnityEngine.Object.FindObjectsOfType<Volume>(false).Where(v => v.enabled && v.gameObject.scene == scene).ToList();
            sb.AppendLine($"  [C3] Active Volumes={vols.Count}");
            foreach (var v in vols)
            {
                string prof = v.sharedProfile != null ? v.sharedProfile.name : "NULL_PROFILE";
                string ovs = "";
                if (v.sharedProfile != null)
                {
                    if (v.sharedProfile.TryGet<ColorAdjustments>(out var ca) && ca.active)
                        ovs += $"PostExp={ca.postExposure.value:F2},Sat={ca.saturation.value:F1},Con={ca.contrast.value:F1}; ";
                    if (v.sharedProfile.TryGet<Bloom>(out var bl) && bl.active)
                        ovs += $"Bloom(i={bl.intensity.value:F2},t={bl.threshold.value:F2}); ";
                    if (v.sharedProfile.TryGet<Tonemapping>(out var tm) && tm.active)
                        ovs += $"Tone={tm.mode.value}; ";
                }
                sb.AppendLine($"    Vol '{GetPath(v.gameObject)}' global={v.isGlobal} prio={v.priority:F0} weight={v.weight:F2} profile={prof} | {ovs}");
            }

            var probes = UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true).Where(p => p.gameObject.scene == scene).ToList();
            int badProbes = 0;
            foreach (var p in probes)
            {
                bool hasTex = (p.mode == ReflectionProbeMode.Realtime) || (p.customBakedTexture != null) || (p.bakedTexture != null);
                if (!hasTex && p.enabled && p.gameObject.activeInHierarchy) badProbes++;
            }
            sb.AppendLine($"  [C4] ReflectionProbes: total={probes.Count} | activeWithoutTexture={badProbes}");
            foreach (var p in probes.Where(x => x.enabled && x.gameObject.activeInHierarchy && x.mode != ReflectionProbeMode.Realtime && x.customBakedTexture == null && x.bakedTexture == null))
                sb.AppendLine($"    [WARN ProbeNoTex] {GetPath(p.gameObject)} mode={p.mode}");

            var lpgs = UnityEngine.Object.FindObjectsOfType<LightProbeGroup>(true).Where(g => g.gameObject.scene == scene).ToList();
            var pss = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(true).Where(ps => ps.gameObject.scene == scene).ToList();
            string occAsset = Path.Combine(Path.GetDirectoryName(scenePath) ?? "", Path.GetFileNameWithoutExtension(scenePath), "OcclusionCullingData.asset");
            long occBytes = File.Exists(occAsset) ? new FileInfo(occAsset).Length : 0;
            sb.AppendLine($"  [C5] LightProbeGroups={lpgs.Count} | ParticleSystems={pss.Count} | Skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "NULL")} | Fog={RenderSettings.fog}({RenderSettings.fogMode}, d={RenderSettings.fogDensity:F4}) | OcclusionBytes={occBytes}");

            // H. Capture Player-Eye First-Frame Spawn Screenshot (exact first impression when entering the scene!)
            if (player != null)
                CapturePlayerEyeView(scene, label, player, isUnderworld, sb);
        }

        static void CapturePlayerEyeView(Scene scene, string label, GameObject player, bool isUnderworld, StringBuilder sb)
        {
            var temp = new GameObject("V77_TempSpawnCam");
            SceneManager.MoveGameObjectToScene(temp, scene);
            var cam = temp.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.15f; cam.farClipPlane = 650f;
            cam.clearFlags = isUnderworld ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            cam.backgroundColor = isUnderworld ? new Color(0.022f, 0.034f, 0.048f) : new Color(0.54f, 0.65f, 0.75f);
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;

            if (isUnderworld)
            {
                var uw = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                if (uw != null) { uw.ApplyCavernAtmosphere(); uw.ForceRefreshLights(player.transform.position); }
                NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
                NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0.42f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(0.036f, 0.082f, 0.105f, 1f);
            }
            else
            {
                NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
                var nh = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
                if (nh != null) nh.ApplyProfileImmediate(0);
            }
            DynamicGI.UpdateEnvironment();

            Vector3 p = player.transform.position;
            Vector3 fwd = player.transform.forward;
            Vector3 eye = p - fwd * 4.8f + Vector3.up * 2.5f;
            Vector3 tgt = p + fwd * 8.0f + Vector3.up * 1.5f;
            cam.transform.position = eye;
            cam.transform.LookAt(tgt);

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            string outImg = Path.Combine(OutDir, $"SpawnEye_{label}.png");
            File.WriteAllBytes(outImg, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(temp);
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            sb.AppendLine($"  [SPAWN SHOT] Saved {outImg} from eye={eye:F2} -> tgt={tgt:F2}");
        }

        static void CollectResourcesShaders(HashSet<string> usedShaders)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Resources" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && m.shader != null) usedShaders.Add(m.shader.name);
            }
        }

        static void AuditRuntimeShaderInclusion(StringBuilder sb, HashSet<string> sceneOrResShaders)
        {
            sb.AppendLine("\n[STANDALONE SHADER STRIPPING AUDIT]");
            var gsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            var alwaysSet = new HashSet<string>();
            if (gsAsset != null)
            {
                var so = new SerializedObject(gsAsset);
                var prop = so.FindProperty("m_AlwaysIncludedShaders");
                for (int i = 0; i < prop.arraySize; i++)
                {
                    var sh = prop.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                    if (sh != null) alwaysSet.Add(sh.name);
                }
            }
            sb.AppendLine($"  AlwaysIncludedShaders count={alwaysSet.Count} | Scene/Resources Referenced Shaders={sceneOrResShaders.Count}");
            foreach (string sn in RuntimeShaderFindList)
            {
                var sh = Shader.Find(sn);
                bool exists = sh != null;
                bool hasErr = exists && ShaderUtil.ShaderHasError(sh);
                bool inAlways = alwaysSet.Contains(sn);
                bool inSceneOrRes = sceneOrResShaders.Contains(sn);
                string status = !exists ? "NOT_FOUND" : (hasErr ? "COMPILE_ERROR" : ((inAlways || inSceneOrRes) ? "SAFE" : "RISK_STRIPPED_IN_EXE!"));
                if (status != "SAFE")
                    sb.AppendLine($"    [{status}] {sn} (inAlways={inAlways}, inSceneOrRes={inSceneOrRes})");
                else
                    sb.AppendLine($"    [SAFE] {sn} (inAlways={inAlways}, inSceneOrRes={inSceneOrRes})");
            }
        }

        static bool RaycastFloor(Vector3 origin, float maxDist, out RaycastHit bestHit, Transform ignoreRoot)
        {
            bestHit = default;
            var hits = Physics.RaycastAll(origin, Vector3.down, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (ignoreRoot != null && (h.collider.transform == ignoreRoot || h.collider.transform.IsChildOf(ignoreRoot))) continue;
                if (h.distance < bestD)
                {
                    bestD = h.distance;
                    bestHit = h;
                    found = true;
                }
            }
            return found;
        }

        static string GetPath(GameObject go)
        {
            if (go == null) return "null";
            var parts = new List<string>();
            var t = go.transform;
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static void InspectSuspectObjects()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V77 FORENSIC DRILL-DOWN ON SUSPECT OBJECTS ===");

            // 1. Check PH_grass_medium_01 source asset in project
            sb.AppendLine("\n[0] PH_grass_medium_01 Assets:");
            foreach (string guid in AssetDatabase.FindAssets("grass_medium_01"))
            {
                string ap = AssetDatabase.GUIDToAssetPath(guid);
                var subMeshes = AssetDatabase.LoadAllAssetsAtPath(ap).OfType<Mesh>().Select(m => $"{m.name}({m.vertexCount}v)").ToList();
                sb.AppendLine($"  {ap} | meshes=[{string.Join(", ", subMeshes.Take(8))}] (total={subMeshes.Count})");
            }

            // 2. Act 1 Drill-Down
            sb.AppendLine("\n[1] ACT 1 DRILL-DOWN:");
            EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            Physics.SyncTransforms();
            sb.AppendLine("  All ReflectionProbes in Act 1:");
            foreach (var p in UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true))
                sb.AppendLine($"    '{GetPath(p.gameObject)}' active={p.gameObject.activeInHierarchy} en={p.enabled} mode={p.mode} prio={p.importance} pos={p.transform.position:F1} size={p.size:F1} custom={(p.customBakedTexture ? p.customBakedTexture.name : "null")} baked={(p.bakedTexture ? p.bakedTexture.name : "null")}");
            sb.AppendLine("  Act 1 S1 Upper-Left Twig Suspects (x:-24..-10, y:-75..-64, z:-205..-182):");
            DumpRenderersInBox(sb, new Vector3(-24, -75, -205), new Vector3(-10, -64, -182), new[] { "tree", "twig", "branch", "vine", "dead", "root", "grass", "bush", "wood" });
            sb.AppendLine("  Act 1 S3 KarmaMirror Oblique Black Line Suspects (x:2..20, y:-35..-28, z:-126..-110):");
            DumpRenderersInBox(sb, new Vector3(2, -35, -126), new Vector3(20, -28, -110), new[] { "rail", "rod", "bar", "pipe", "line", "stair", "balust", "hand", "fence", "pole", "wire", "beam" });
            sb.AppendLine("  Act 1 S4 Arena Floor Disc / Reflection Suspects (x:-20..-6, y:-13..-10, z:-104..-91):");
            DumpRenderersInBox(sb, new Vector3(-20, -13, -104), new Vector3(-6, -10, -91), new[] { "disc", "disk", "ring", "seal", "decal", "quad", "puddle", "water", "mirror", "plan", "floor", "plate", "plinth", "stool", "stone", "rock", "brazier", "cauldron" });

            // 3. Act 2 Drill-Down
            sb.AppendLine("\n[2] ACT 2 DRILL-DOWN:");
            EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            Physics.SyncTransforms();
            var p2 = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p2)
            {
                sb.AppendLine($"  Act 2 Player: pos={p2.transform.position:F2} rot={p2.transform.eulerAngles:F1} comps=[{string.Join(", ", p2.GetComponents<Component>().Where(c => c).Select(c => c.GetType().Name))}]");
                var hits = Physics.RaycastAll(p2.transform.position + Vector3.up * 8f, Vector3.down, 16f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
                sb.AppendLine("  Vertical hits at Player X/Z from y+8 down:");
                foreach (var h in hits)
                    sb.AppendLine($"    hit y={h.point.y:F3} col='{GetPath(h.collider.gameObject)}' norm={h.normal:F2}");
            }
            sb.AppendLine("  Act 2 WorldAnchors (T1..T2):");
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true).OrderBy(x => x.anchorId))
            {
                bool hf = RaycastFloor(a.transform.position + Vector3.up * 2f, 10f, out var hit, a.transform);
                sb.AppendLine($"    {a.anchorId,-28} pos={a.transform.position:F2} floorY={(hf ? hit.point.y.ToString("F2") : "NONE")} col={(hf ? hit.collider.name : "-")}");
            }
            var t2Lantern = GameObject.Find("S6_T2_FgLantern_4K");
            if (t2Lantern)
            {
                var r = t2Lantern.GetComponentInChildren<Renderer>();
                sb.AppendLine($"  S6_T2_FgLantern_4K pos={t2Lantern.transform.position:F2} boundsMinY={(r ? r.bounds.min.y : 0):F2}");
            }

            // 4. Act 3 Drill-Down
            sb.AppendLine("\n[3] ACT 3 DRILL-DOWN:");
            EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var nhCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (nhCtrl != null && nhCtrl.profiles != null)
                foreach (var pr in nhCtrl.profiles) if (pr?.tierRoot) pr.tierRoot.SetActive(true);
            Physics.SyncTransforms();

            sb.AppendLine("  Act 3 ALL NineHeavenRealmPortal destinations raycast check:");
            foreach (var portal in UnityEngine.Object.FindObjectsOfType<NineHeavenRealmPortal>(true))
            {
                Vector3 wp = portal.targetWorldPosition;
                bool hf = RaycastFloor(wp + Vector3.up * 2.5f, 15f, out var h, portal.transform);
                bool hSrc = RaycastFloor(portal.transform.position + Vector3.up * 2f, 10f, out var hs, portal.transform);
                sb.AppendLine($"    Portal '{portal.name}' mode={portal.mode} prof={portal.targetRealmProfileIndex} srcPos={portal.transform.position:F2}(floorGap={(hSrc ? (portal.transform.position.y - hs.point.y).ToString("F2") : "NONE")}) -> dstPos={wp:F2} dstFloorHit={hf} dstGap={(hf ? (wp.y - h.point.y).ToString("F2") : "NONE")} col={(hf ? h.collider.name : "NONE")}");
            }

            sb.AppendLine("  Act 3 T3 Spawn Vicinity Suspects (flowers, sticks, lanterns, cliff patches):");
            DumpRenderersInBox(sb, new Vector3(-8, 183, -6), new Vector3(8, 191, 14), new[] { "flower", "peach", "blossom", "petal", "stick", "branch", "root", "log", "wood", "lantern", "grass", "fern", "shrub", "bush" });
            sb.AppendLine("  Act 3 T3 Far Right Cliff Wall Suspects (x:6..35, y:186..202, z:6..38):");
            DumpRenderersInBox(sb, new Vector3(6, 186, 6), new Vector3(35, 202, 38), new[] { "wall", "tile", "quad", "decal", "brick", "stone", "patch", "slab", "block", "cliff" });

            sb.AppendLine("  Act 3 Floating Lanterns exact check:");
            foreach (string ln in new[] { "T3_FgTangStoneLantern_L", "T3_FarStairLantern_1", "T3_FarStairLantern_2", "T7_JadeLantern_FgR" })
            {
                var go = GameObject.Find(ln);
                if (!go) { sb.AppendLine($"    {ln}: NOT FOUND"); continue; }
                var rs = go.GetComponentsInChildren<Renderer>(true);
                float minY = rs.Length > 0 ? rs.Min(x => x.bounds.min.y) : go.transform.position.y;
                Vector3 c = rs.Length > 0 ? rs[0].bounds.center : go.transform.position;
                bool hf = RaycastFloor(new Vector3(c.x, minY + 0.5f, c.z), 12f, out var hit, go.transform);
                sb.AppendLine($"    {ln} pos={go.transform.position:F2} minY={minY:F2} floorHit={hf} floorY={(hf ? hit.point.y.ToString("F2") : "-")} gap={(hf ? (minY - hit.point.y).ToString("F2") : "-")} col={(hf ? hit.collider.name : "-")}");
            }

            sb.AppendLine("  Act 3 T9 Boss Arena Floor Patches / Shadow Quads / Decals:");
            var t9a = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true).FirstOrDefault(a => a.anchorId == "T9_A04_BossArena");
            if (t9a != null)
            {
                Vector3 bp = t9a.transform.position;
                sb.AppendLine($"    T9_A04_BossArena @ {bp:F2}");
                DumpRenderersInBox(sb, bp + new Vector3(-16, -2, -16), bp + new Vector3(16, 4, 16), new[] { "quad", "decal", "puddle", "tile", "floor", "slab", "shadow", "patch", "arena", "deck", "boot", "scorch", "ring" });
                foreach (var dp in UnityEngine.Object.FindObjectsOfType<DecalProjector>(true))
                    if (Vector3.Distance(dp.transform.position, bp) < 22f)
                        sb.AppendLine($"    Decal '{GetPath(dp.gameObject)}' pos={dp.transform.position:F2} size={dp.size:F2} mat={(dp.material ? dp.material.name : "null")} fade={dp.fadeFactor:F2}");
            }

            string outp = Path.Combine(OutDir, "v77_suspects_drilldown.txt");
            File.WriteAllText(outp, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V77_DRILLDOWN_DONE] " + outp);
        }

        static void DumpRenderersInBox(StringBuilder sb, Vector3 bmin, Vector3 bmax, string[] kw)
        {
            var box = new Bounds((bmin + bmax) * 0.5f, bmax - bmin);
            int shown = 0;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!box.Intersects(r.bounds)) continue;
                string p = GetPath(r.gameObject);
                string pl = p.ToLowerInvariant();
                if (kw != null && kw.Length > 0 && !kw.Any(k => pl.Contains(k))) continue;
                string mName = (r.sharedMaterial != null) ? r.sharedMaterial.name : "null";
                sb.AppendLine($"    - '{p}' pos={r.transform.position:F2} bMin={r.bounds.min:F2} bMax={r.bounds.max:F2} mat={mName}");
                if (++shown >= 35) { sb.AppendLine("    ... (truncated)"); break; }
            }
        }

        public static void InspectRemainingVisualClues()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V77 VISUAL CLUES EXACT OBJECT IDENTIFICATION ===");

            // Act 1: S3 thin oblique line & S4 bottom-left tilted green disc
            EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            sb.AppendLine("\n[ACT 1 S3 ALL renderers in stair right edge (x:5..15, y:-32.5..-29.5, z:-120..-113)]:");
            DumpRenderersInBox(sb, new Vector3(5, -32.5f, -120), new Vector3(15, -29.5f, -113), null);
            sb.AppendLine("\n[ACT 1 S4 ALL renderers in front-left arena floor (x:-16..-10, y:-12.2..-10.5, z:-100..-94)]:");
            DumpRenderersInBox(sb, new Vector3(-16, -12.2f, -100), new Vector3(-10, -10.5f, -94), null);
            sb.AppendLine("\n[ACT 1 S1 GhostTree_R/L]:");
            foreach (var go in UnityEngine.Object.FindObjectsOfType<Transform>(true))
                if (go.name.Contains("GhostTree"))
                    sb.AppendLine($"    '{GetPath(go.gameObject)}' active={go.gameObject.activeInHierarchy} pos={go.position:F2} scale={go.lossyScale:F2}");

            // Act 2: Check clear open floor from z=2..12 along x=0 so we pick the safest spawn point for Player & follow camera!
            EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            Physics.SyncTransforms();
            sb.AppendLine("\n[ACT 2 SPAWN CORRIDOR RAYCAST (x=0, z=2..12)]:");
            for (float z = 2f; z <= 12f; z += 1.0f)
            {
                var hits = Physics.RaycastAll(new Vector3(0f, 8f, z), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
                string hs = string.Join(" | ", hits.Select(h => $"{h.collider.name}@y={h.point.y:F2}"));
                sb.AppendLine($"    z={z:F1}: {hs}");
            }

            // Act 3: T3 center stair pink flower, bottom-left stick, T3_FarStairLantern_2 nearby meshes, and T9 arena floor tiles/overlays!
            EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var nhCtrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (nhCtrl != null && nhCtrl.profiles != null)
                foreach (var pr in nhCtrl.profiles) if (pr?.tierRoot) pr.tierRoot.SetActive(true);
            Physics.SyncTransforms();

            sb.AppendLine("\n[ACT 3 T3 Center Stair Pink Flower (x:-2.5..2.0, y:184.8..187.5, z:-2.5..3.5)]:");
            DumpRenderersInBox(sb, new Vector3(-2.5f, 184.8f, -2.5f), new Vector3(2.0f, 187.5f, 3.5f), null);

            sb.AppendLine("\n[ACT 3 T3 Bottom-Left Floating Stick (x:-9.5..-3.5, y:184.0..186.8, z:-6.0..-0.5)]:");
            DumpRenderersInBox(sb, new Vector3(-9.5f, 184.0f, -6.0f), new Vector3(-3.5f, 186.8f, -0.5f), null);

            sb.AppendLine("\n[ACT 3 T3_FarStairLantern_2 Nearby Renderers (31.76, 188.23, 22.63) +-2m]:");
            DumpRenderersInBox(sb, new Vector3(29.5f, 185.5f, 20.5f), new Vector3(34.0f, 190.5f, 25.0f), null);

            sb.AppendLine("\n[ACT 3 T9 Arena Center Floor ALL Renderers (x:2270..2290, y:928.8..930.5, z:18..38)]:");
            DumpRenderersInBox(sb, new Vector3(2270f, 928.8f, 18f), new Vector3(2290f, 930.5f, 38f), null);

            string outp = Path.Combine(OutDir, "v77_visual_clues.txt");
            File.WriteAllText(outp, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V77_CLUES_DONE] " + outp);
        }
    }
}
