using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V31 Non-Destructive 3A Immersion & Grounding Decal Applier across all 3 Playable URP Acts:
    /// - Activates URP 14 ScreenSpace DecalRendererFeature via SetupNineHeavenURP_V9
    /// - Creates 4 URP Decal materials (MossSeam, WaterPuddle, AshScorch, SnowFootprint)
    /// - Wires RealmSurfaceMicroInteraction, RealmSpatialAudioDirector, RealmCinematicVistaDirector
    /// - Places raycast-grounded architectural weathering DecalProjectors (zero floating, zero visual clutter)
    /// NEVER modifies legacy baseline scenes, shared Systems/Player/UI scripts, or Wukong V4 candidate prefabs!
    /// </summary>
    public static class V31_Apply3AImmersionAndDecals
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string DecalTexDir = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Textures/Decals";
        const string DecalMatDir = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Materials/Decals";

        struct DecalPack
        {
            public Material moss;
            public Material puddle;
            public Material scorch;
            public Material snowPrint;
        }

        [MenuItem("Tools/忆西游/V31 3A Immersion/Apply Decals + Audio + Micro-Interaction + Vista Banner (All 3 Acts)")]
        public static void ApplyAllThreeActs()
        {
            Debug.Log("[V31_IMMERSION] === Starting V31 3A Decals, Micro-Interaction, 3D Spatial Audio & Vista Banner Setup ===");

            // 1. Ensure URP Pipeline & ScreenSpace DecalRendererFeature are active and saved!
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Build/Refresh the 4 URP Decal Materials
            var pack = BuildDecalMaterials();

            // 3. Wire all 3 playable scenes cleanly
            ApplyToScene(SceneAct1, 1, pack);
            ApplyToScene(SceneAct2, 2, pack);
            ApplyToScene(SceneAct3, 3, pack);

            AssetDatabase.SaveAssets();
            Debug.Log("[V31_IMMERSION] === DONE! All 3 Acts upgraded with URP Decals, Micro-Interaction, 3D Spatial Audio & Calligraphy Vista Banners! ===");
        }

        static DecalPack BuildDecalMaterials()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + DecalMatDir));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var shDecal = Shader.Find("Shader Graphs/Decal")
                       ?? AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Decal.shadergraph");
            if (!shDecal)
                throw new Exception("[V31_IMMERSION] Could not locate URP 14 Decal shader ('Shader Graphs/Decal')!");

            Material MakeDecalMat(string matName, string pngName)
            {
                string texPath = DecalTexDir + "/" + pngName;
                var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti != null)
                {
                    bool changed = false;
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                    if (changed) ti.SaveAndReimport();
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (!tex) Debug.LogWarning($"[V31_IMMERSION] Missing decal texture: {texPath}");

                string matPath = DecalMatDir + "/" + matName + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shDecal) { name = matName };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = shDecal;
                }

                if (tex)
                {
                    if (mat.HasProperty("Base_Map")) mat.SetTexture("Base_Map", tex);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
                if (mat.HasProperty("Normal_Blend")) mat.SetFloat("Normal_Blend", 0.35f);
                EditorUtility.SetDirty(mat);
                return AssetDatabase.LoadAssetAtPath<Material>(matPath);
            }

            var pack = new DecalPack
            {
                moss = MakeDecalMat("M_V31_Decal_MossSeam", "T_V31_Decal_MossSeam.png"),
                puddle = MakeDecalMat("M_V31_Decal_WaterPuddle", "T_V31_Decal_WaterPuddle.png"),
                scorch = MakeDecalMat("M_V31_Decal_AshScorch", "T_V31_Decal_AshScorch.png"),
                snowPrint = MakeDecalMat("M_V31_Decal_SnowFootprint", "T_V31_Decal_SnowFootprint.png"),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[V31_IMMERSION] Built 4 URP 14 Decal materials cleanly.");
            return pack;
        }

        static void ApplyToScene(string scenePath, int actNum, DecalPack pack)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                Debug.LogWarning($"[V31_IMMERSION] Scene not found: {scenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            // Remove previous V31 root cleanly for idempotent re-runs
            foreach (var rgo in scene.GetRootGameObjects())
                if (rgo.name == "V31_3A_Immersion_And_Decals")
                    UnityEngine.Object.DestroyImmediate(rgo);

            var root = new GameObject("V31_3A_Immersion_And_Decals");

            // 1. Player Surface Micro-Interaction + Material-Aware Footsteps
            var micro = root.AddComponent<RealmSurfaceMicroInteraction>();
            micro.snowFootprintDecalMat = pack.snowPrint;
            micro.isUnderworldAct = (actNum == 1);
            micro.isAct3MultiTier = (actNum == 3);
            micro.defaultSurface = actNum == 1
                ? RealmSurfaceMicroInteraction.SurfaceKind.WetStone
                : RealmSurfaceMicroInteraction.SurfaceKind.DryStone;
            micro.footstepVolume = 0.34f;

            // 2. 3D Spatial Audio & Dynamic Zone Crossfade Director
            var audioDir = root.AddComponent<RealmSpatialAudioDirector>();
            audioDir.actMode = actNum == 1
                ? RealmSpatialAudioDirector.ActMode.Act1Underworld
                : (actNum == 2 ? RealmSpatialAudioDirector.ActMode.Act2NineHeavensT1T2 : RealmSpatialAudioDirector.ActMode.Act3NineHeavensT3T9);
            audioDir.ambientVolume = actNum == 1 ? 0.22f : 0.19f;
            audioDir.spatialEmitterVolume = 0.28f;

            // 3. Cinematic Vista Camera Framing + Eastern Ink-Brush Calligraphy Zone Title Banner
            var vista = root.AddComponent<RealmCinematicVistaDirector>();
            vista.actId = actNum == 1
                ? RealmCinematicVistaDirector.ActId.Act1Underworld
                : (actNum == 2 ? RealmCinematicVistaDirector.ActId.Act2NineHeavensT1T2 : RealmCinematicVistaDirector.ActId.Act3NineHeavensT3T9);
            vista.chimeVolume = 0.26f;
            vista.vistaFovBoost = 4.0f;

            // Ensure Underworld also has a subtle NineHeavenWindField for eerie subterranean draft & _NH_PlayerPos sync
            // AND disable legacy UnderworldPreview + hide legacy upper white-box bridge roots directly in the saved Act 1 scene!
            if (actNum == 1)
            {
                if (UnityEngine.Object.FindObjectOfType<NineHeavenWindField>(true) == null)
                {
                    var wf = root.AddComponent<NineHeavenWindField>();
                    wf.windDirection = new Vector3(0.45f, -0.05f, 0.88f);
                    wf.baseWindStrength = 0.35f;
                    wf.gustBonusStrength = 0.45f;
                    wf.gustFrequency = 0.12f;
                }
                foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true))
                {
                    if (!mb) continue;
                    string tn = mb.GetType().Name;
                    if (tn == "UnderworldPreview" || tn == "RealmAtmosphere" || tn == "RealmSky")
                    {
                        mb.enabled = false;
                        EditorUtility.SetDirty(mb);
                    }
                }
                GameObject hall = null;
                foreach (var rgo in scene.GetRootGameObjects())
                {
                    string rn = rgo.name;
                    if (rn == "WheelHallLit") { hall = rgo; rgo.SetActive(true); continue; }
                    if (rn.Contains("十八狱")) { rgo.SetActive(true); continue; }
                    bool isLegacyWhite =
                        rn.StartsWith("Terrace_T") || rn.StartsWith("Stairs_Tier") || rn.StartsWith("BossArena") ||
                        rn.StartsWith("TierGate_") || rn.Contains("StoneForest") || rn.StartsWith("AIGate_") ||
                        rn == "RailLeft" || rn == "RailRight" || rn == "GroundCollider" || rn == "SpawnPadCollider" ||
                        rn == "RealmSky" || rn == "Realm Midground" || rn == "Kit_Demo" || rn.Contains("九重天");
                    if (isLegacyWhite) rgo.SetActive(false);
                }
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo && hall)
                {
                    Vector3 spawnPos = hall.transform.TransformPoint(new Vector3(23.0f, 1.40f, 0.0f));
                    Vector3 probeTop = hall.transform.TransformPoint(new Vector3(23.0f, 6.5f, 0.0f));
                    Physics.SyncTransforms();
                    if (Physics.Raycast(probeTop, Vector3.down, out RaycastHit sh, 14.0f))
                        spawnPos = sh.point + Vector3.up * 0.12f;
                    pGo.transform.position = spawnPos;
                    Vector3 lookPt = hall.transform.TransformPoint(new Vector3(0f, 1.4f, 0f));
                    pGo.transform.LookAt(new Vector3(lookPt.x, spawnPos.y, lookPt.z));
                    EditorUtility.SetDirty(pGo.transform);
                }
            }

            // 4. Grounded Architectural Weathering Decals (Raycast-Snapped to Floor Surfaces!)
            var decalParent = new GameObject("V31_WeatheringDecals").transform;
            decalParent.SetParent(root.transform, false);

            var placed = new List<Vector3>();
            int decalCount = 0;
            int maxDecals = actNum == 3 ? 42 : 24;
            var rng = new System.Random(actNum * 31337 + 7);

            bool CanPlace(Vector3 p, float minDist)
            {
                for (int i = 0; i < placed.Count; i++)
                    if (Vector3.SqrMagnitude(placed[i] - p) < minDist * minDist) return false;
                return true;
            }

            void TrySpawnDecal(string tag, Vector3 probePos, Material mat, float width, float length, float fade, float minSep)
            {
                if (decalCount >= maxDecals || !mat) return;
                // Raycast downward from slightly above base to snap cleanly onto actual floor surface
                if (!Physics.Raycast(probePos + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 4.2f, ~0, QueryTriggerInteraction.Ignore))
                    return;
                // Only project onto horizontal/walkable stone surfaces (avoid vertical walls)
                if (hit.normal.y < 0.72f) return;
                if (!CanPlace(hit.point, minSep)) return;

                placed.Add(hit.point);
                decalCount++;

                var dgo = new GameObject($"Decal_{decalCount:00}_{tag}");
                dgo.transform.SetParent(decalParent, false);
                dgo.transform.position = hit.point + hit.normal * 0.12f;
                float yaw = (float)(rng.NextDouble() * 360.0);
                Vector3 fwd = Quaternion.AngleAxis(yaw, hit.normal) * Vector3.ProjectOnPlane(Vector3.forward, hit.normal).normalized;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.right;
                dgo.transform.rotation = Quaternion.LookRotation(-hit.normal, fwd);

                var dp = dgo.AddComponent<DecalProjector>();
                dp.material = mat;
                dp.size = new Vector3(width, length, 0.55f);
                dp.fadeFactor = fade;
                dp.drawDistance = 68f;
            }

            // Scan scene props for natural grounding decal anchors (braziers, lanterns, lions, pillars, gates, shrines, landings)
            foreach (var rgo in scene.GetRootGameObjects())
            {
                if (!rgo.activeInHierarchy || rgo == root) continue;
                foreach (var tr in rgo.GetComponentsInChildren<Transform>(false))
                {
                    if (decalCount >= maxDecals) break;
                    string nm = tr.name.ToLowerInvariant();

                    if (nm.Contains("brazier") || nm.Contains("beacon") || nm.Contains("censer"))
                    {
                        TrySpawnDecal("Scorch_" + tr.name, tr.position, pack.scorch, 3.2f, 3.2f, 0.78f, 3.5f);
                    }
                    else if (nm.Contains("lantern") || nm.Contains("lion") || nm.Contains("stele") || nm.Contains("banner"))
                    {
                        TrySpawnDecal("Moss_" + tr.name, tr.position, pack.moss, 2.3f, 2.3f, 0.64f, 3.2f);
                    }
                    else if (nm.Contains("shrine") || nm.Contains("gate") || nm.Contains("temple") || nm.Contains("pavilion") || nm.Contains("dais"))
                    {
                        TrySpawnDecal("MossEntry_" + tr.name, tr.position + tr.forward * 1.6f, pack.moss, 3.8f, 3.8f, 0.58f, 5.0f);
                        if (actNum == 1 || (actNum == 3 && tr.position.y > 490f && tr.position.y < 710f))
                            TrySpawnDecal("Puddle_" + tr.name, tr.position - tr.forward * 2.4f, pack.puddle, 3.6f, 3.1f, 0.54f, 5.5f);
                    }
                    else if (nm.Contains("landing") || nm.Contains("plaza") || nm.Contains("courtyard") || nm.Contains("deck"))
                    {
                        if (actNum == 1 || actNum == 2 || (actNum == 3 && (tr.position.y < 280f || (tr.position.y > 490f && tr.position.y < 710f))))
                            TrySpawnDecal("PuddleDeck_" + tr.name, tr.position + new Vector3(1.2f, 0f, -0.8f), pack.puddle, 3.4f, 2.9f, 0.48f, 7.5f);
                    }
                }
            }

            // 5. In Act 3, apply the V31 T3 JianmuForest 60+ FPS foliage shadow-caster budget in-place (preserves baked OptiX lightmaps & hero canopy shadows!)
            if (actNum == 3)
            {
                int optShadowsOff = 0;
                foreach (var rgo in scene.GetRootGameObjects())
                {
                    if (!rgo.name.Contains("Z3_Jianmu") && !rgo.name.Contains("T3_Jianmu")) continue;
                    Vector3 t3Origin = rgo.transform.position;
                    foreach (var r in rgo.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r) continue;
                        string rn = r.gameObject.name;
                        bool isHeroTree = rn.Contains("HeroJianmu") || (r.transform.parent && r.transform.parent.name.Contains("HeroJianmu"));
                        bool hasFoliageMat = false;
                        foreach (var mt in r.sharedMaterials)
                            if (mt && mt.shader && mt.shader.name.Contains("LivingFoliage"))
                                hasFoliageMat = true;
                        if (hasFoliageMat && !isHeroTree)
                        {
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            optShadowsOff++;
                        }
                        else if (!isHeroTree && Vector3.Distance(r.bounds.center, t3Origin) > 36f)
                        {
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            optShadowsOff++;
                        }
                    }
                }
                Debug.Log($"[V31_IMMERSION] Act 3 T3 JianmuForest 60+ FPS shadow budget applied: disabled redundant 4096 alpha-cutout shadow casting on {optShadowsOff} secondary foliage/distant renderers (hero Jianmu canopies preserved!).");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[V31_IMMERSION] Act {actNum} ({Path.GetFileName(scenePath)}): Wired MicroInteraction + 3D Spatial Audio + Calligraphy Vista + {decalCount} grounded URP Decals!");
        }
    }
}
