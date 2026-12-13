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
using Zaomeng;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// Non-destructive URP 14 Photorealistic Cloner & Verifier for Underworld_Travel.unity.
    /// Produces isolated Assets/_Game/Scenes/Underworld_URP_Candidate.unity + isolated URP materials
    /// under Assets/_Game/Models/Realms/Underworld_URP_Candidate/ (NEVER modifies Underworld_Travel.unity
    /// or WheelHallSurfaces/*.mat in place!).
    /// </summary>
    public static class BuildUnderworldURPCandidate
    {
        const string SourceScene = "Assets/_Game/Scenes/Underworld_Travel.unity";
        const string TargetScene = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string RootDir = "Assets/_Game/Models/Realms/Underworld_URP_Candidate";
        const string MatsDir = RootDir + "/Materials";
        const string ProbesDir = RootDir + "/BakedProbes";
        const string ProfilePath = RootDir + "/Underworld_URP_PostProfile.asset";
        const string PbrDir = "Assets/_Game/Models/Realms/RealisticPBR";
        const string OutDir = "../../_experiments/colab/antigravity/underworld_urp_renders";

        static Vector3 Foot(int i)
        {
            int dir = i % 2 == 0 ? 1 : -1;
            return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
        }
        static int Dir(int i) => i % 2 == 0 ? 1 : -1;

        [MenuItem("Tools/忆西游/Build Underworld URP 14 Candidate")]
        public static void BuildAndVerify()
        {
            Debug.Log("[UW_URP] === Starting Non-Destructive Underworld URP 14 Candidate Build ===");
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + MatsDir));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + ProbesDir));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Clone Underworld_Travel.unity safely without EVER touching the source scene!
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScene) != null)
                AssetDatabase.DeleteAsset(TargetScene);
            if (!AssetDatabase.CopyAsset(SourceScene, TargetScene))
                throw new Exception($"[UW_URP] Failed to copy {SourceScene} -> {TargetScene}");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);

            // V25 PLAYABLE ISOLATION FIX: Hide legacy upper Nine Heavens white-box roots inside this Act 1 Underworld clone
            // (so Wukong plays 100% inside the dark subterranean Underworld, never seeing the old white bridge & slashing ~7,000 wasted renderers!)
            int hiddenLegacyRoots = 0;
            foreach (var rgo in scene.GetRootGameObjects())
            {
                string rn = rgo.name;
                bool isLegacyNineHeaven =
                    rn.StartsWith("Terrace_T") || rn.StartsWith("Stairs_Tier") || rn.StartsWith("BossArena") ||
                    rn.StartsWith("TierGate_") || rn.Contains("StoneForest") || rn.StartsWith("AIGate_") ||
                    rn == "RailLeft" || rn == "RailRight" || rn == "GroundCollider" || rn == "SpawnPadCollider" ||
                    rn == "RealmSky" || rn == "Realm Midground" || rn == "Kit_Demo" ||
                    rn.Contains("九重天");
                if (isLegacyNineHeaven)
                {
                    rgo.SetActive(false);
                    hiddenLegacyRoots++;
                }
            }
            // Disable legacy RealmAtmosphere / RealmSky / MainMenu scripts AND configure UnderworldPreview to auto-enter Wheel Hall on Play!
            foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!mb) continue;
                string tn = mb.GetType().Name;
                if (tn == "RealmAtmosphere" || tn == "RealmSky" || tn == "SummitRevealCamera" || tn == "MainMenu" || tn == "UnderworldPreview")
                    mb.enabled = false;
            }
            // Position Player cleanly on Naihe Bridge / WheelHall forecourt (Z0 start) and tag as "Player"!
            var hallStart = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
            var uwPlayer = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Player");
            if (uwPlayer)
            {
                uwPlayer.tag = "Player";
                Vector3 spawnProbe = hallStart
                    ? hallStart.transform.TransformPoint(new Vector3(23.0f, 5.5f, 0f))
                    : Foot(0) + new Vector3(0f, 4.0f, -2.0f);
                Physics.SyncTransforms();
                Vector3 finalSpawn = hallStart
                    ? hallStart.transform.TransformPoint(new Vector3(23.0f, 1.35f, 0f))
                    : Foot(0) + new Vector3(0f, 0.8f, 0f);
                if (Physics.Raycast(spawnProbe, Vector3.down, out RaycastHit sh, 12.0f))
                    finalSpawn = sh.point + Vector3.up * 0.20f;
                uwPlayer.transform.position = finalSpawn;
                if (hallStart)
                {
                    Vector3 lookPt = hallStart.transform.TransformPoint(new Vector3(0f, finalSpawn.y - hallStart.transform.position.y, 0f));
                    uwPlayer.transform.LookAt(new Vector3(lookPt.x, finalSpawn.y, lookPt.z));
                }
                var mainCamUw = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
                if (mainCamUw)
                {
                    mainCamUw.clearFlags = CameraClearFlags.SolidColor;
                    mainCamUw.backgroundColor = new Color(0.032f, 0.040f, 0.052f);
                    mainCamUw.transform.position = finalSpawn - uwPlayer.transform.forward * 4.5f + Vector3.up * 2.2f;
                    mainCamUw.transform.LookAt(finalSpawn + Vector3.up * 1.4f);
                }
                Debug.Log($"[UW_URP] Isolated Act 1 Underworld: hid {hiddenLegacyRoots} legacy NineHeaven white-box roots, spawned Player@{finalSpawn:F2}");
            }
            // Clear any inherited static occlusion data (subterranean enclosed caverns must NOT use Umbra Occlusion Culling!)
            StaticOcclusionCulling.Clear();

            // 2. Load URP 14 Shaders & Certified 4K Poly Haven Stone/Rock PBR Maps for V30 Full-3A Underworld Overhaul!
            var shRealist = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP");
            var shIce = Shader.Find("Zaomeng/NineHeaven/GlacialIce_URP");
            var shShaft = Shader.Find("Zaomeng/Underworld/HeavenShaft_URP");
            var shRiver = Shader.Find("Zaomeng/Underworld/NaiRiver_URP");
            var shMirror = Shader.Find("Zaomeng/Underworld/KarmaMirror_URP");
            var shLit = Shader.Find("Universal Render Pipeline/Lit");
            var shUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            var shPartUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (!shRealist || !shIce || !shShaft || !shRiver || !shMirror || !shLit || !shUnlit)
                throw new Exception($"[UW_URP] Missing URP shaders! realist={shRealist} ice={shIce} shaft={shShaft} river={shRiver} mirror={shMirror} lit={shLit}");

            const string V6Tex = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Textures";
            var basaltNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(PbrDir + "/DampBasalt/normal.png");
            var pbrPack = new UnderworldPbrPack
            {
                slateAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CastleSlates_albedo.png"),
                slateNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CastleSlates_normal.png"),
                slateAO  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CastleSlates_ao.png"),
                slateMS  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CastleSlates_metallic_smoothness.png"),
                wallAlb  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrokenWall_albedo.png"),
                wallNrm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrokenWall_normal.png"),
                wallAO   = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrokenWall_ao.png"),
                wallMS   = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrokenWall_metallic_smoothness.png"),
                cliffAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_albedo.png"),
                cliffNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_normal.png"),
                cliffAO  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_ao.png"),
                cliffMS  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_metallic_smoothness.png"),
            };

            // 3. Clone & Upgrade EVERY Renderer material in Underworld_URP_Candidate.unity to 100% Native URP 14 (skip Player hierarchy!)
            var matCache = new Dictionary<string, Material>();
            int clonedCount = 0;
            var shaderSummary = new Dictionary<string, int>();

            foreach (var root in scene.GetRootGameObjects())
            {
                if (uwPlayer != null && root == uwPlayer) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (uwPlayer != null && r.transform.IsChildOf(uwPlayer.transform)) continue;
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (!src) continue;

                        string srcShader = src.shader ? src.shader.name : "NULL";
                        if (srcShader.StartsWith("Universal Render Pipeline/") || srcShader.EndsWith("_URP"))
                            continue;

                        string roleTag = ClassifyUnderworldMatRole(src, srcShader, r.gameObject.name);
                        string cacheKey = $"{src.GetInstanceID()}_{roleTag}";
                        if (matCache.TryGetValue(cacheKey, out var cached))
                        {
                            mats[i] = cached;
                            changed = true;
                            continue;
                        }

                        var dst = UpgradeSingleMaterial(src, srcShader, r.gameObject.name, roleTag,
                            shRealist, shIce, shShaft, shRiver, shMirror, shLit, shUnlit, shPartUnlit ?? shUnlit, basaltNrm, pbrPack);
                        dst.enableInstancing = true;

                        string safeName = SanitizeFileName(src.name + "_" + roleTag) + "_" + Mathf.Abs(src.GetInstanceID()).ToString("X4");
                        string assetPath = MatsDir + "/" + safeName + ".mat";
                        if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
                            AssetDatabase.DeleteAsset(assetPath);
                        AssetDatabase.CreateAsset(dst, assetPath);
                        dst = AssetDatabase.LoadAssetAtPath<Material>(assetPath);

                        matCache[cacheKey] = dst;
                        mats[i] = dst;
                        changed = true;
                        clonedCount++;

                        string key = $"{srcShader} [{roleTag}] -> {dst.shader.name}";
                        shaderSummary[key] = shaderSummary.TryGetValue(key, out int c) ? c + 1 : 1;
                    }
                    if (changed)
                    {
                        r.sharedMaterials = mats;
                        EditorUtility.SetDirty(r);
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[UW_URP] Non-destructively cloned & upgraded {clonedCount} unique materials to URP 14.");

            // 4. Configure URP 14 Cameras, disable legacy Built-in UnderworldCinematicFX, attach isolated dark-cinematic URP Volume + Cavern Atmosphere Controller
            foreach (var cam in UnityEngine.Object.FindObjectsOfType<Camera>(true))
            {
                var legacyFx = cam.GetComponent<UnderworldCinematicFX>();
                if (legacyFx) legacyFx.enabled = false;
                cam.allowHDR = true;
                var uacd = cam.GetUniversalAdditionalCameraData();
                uacd.renderPostProcessing = true;
                uacd.requiresDepthOption = CameraOverrideOption.On;
                uacd.requiresColorOption = CameraOverrideOption.On;
                uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                uacd.antialiasingQuality = AntialiasingQuality.High;
                uacd.renderShadows = true;
                uacd.dithering = true;
                EditorUtility.SetDirty(cam.gameObject);
            }

            var oldCtrl = GameObject.Find("Underworld_URP_AtmosphereRig");
            if (oldCtrl) UnityEngine.Object.DestroyImmediate(oldCtrl);
            var rig = new GameObject("Underworld_URP_AtmosphereRig");
            var atmo = rig.AddComponent<UnderworldURPAtmosphereController>();
            atmo.ambientSky = new Color(0.62f, 0.74f, 0.90f);
            atmo.ambientEquator = new Color(0.42f, 0.48f, 0.58f);
            atmo.ambientGround = new Color(0.24f, 0.28f, 0.36f);
            atmo.ApplyCavernAtmosphere();

            // V25 3A Living Subterranean Environment (Naihe mist, lantern dust, molten embers/ash, glacial frost crystals, Ghost Gate heaven motes + Procedural 3D Cavern Soundscape!)
            var uwLiving = rig.AddComponent<UnderworldLivingEnvironment>();
            uwLiving.autoInitializeOnStart = true;
            var uwAudio = rig.AddComponent<NineHeavenAmbientSoundscape>();
            uwAudio.soundscapeMode = NineHeavenAmbientSoundscape.SoundscapeKind.UnderworldCavern;

            // Subterranean cavern vault directional bounce (V30 dramatic moody cool depth so warm bronze firelight, crimson spider lilies & cyan mirror pop!)
            var rimGo = new GameObject("Underworld_URP_CavernSkylight");
            rimGo.transform.SetParent(rig.transform, false);
            rimGo.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.50f, 0.68f, 0.88f);
            rimLight.intensity = 0.78f;
            rimLight.shadows = LightShadows.None;
            RenderSettings.sun = rimLight;

            SetupUnderworldURPVolume(rig.transform);

            // Physically-based Built-in Deferred -> URP 14 Inverse-Square Punctual Light Energy Calibration!
            int calibratedLights = 0;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>(true))
            {
                if (l == rimLight) continue;
                if (l.type == LightType.Point)
                {
                    float r = Mathf.Max(3f, l.range);
                    float scale = Mathf.Clamp(r * r * 0.088f, 5.5f, 165f);
                    l.intensity = Mathf.Clamp(l.intensity * scale, 2.5f, 340f);
                    l.range = r * 1.35f;
                    calibratedLights++;
                }
                else if (l.type == LightType.Spot)
                {
                    float r = Mathf.Max(5f, l.range);
                    float scale = Mathf.Clamp(r * r * 0.16f, 10.0f, 380f);
                    l.intensity = Mathf.Clamp(l.intensity * scale, 5.0f, 650f);
                    l.range = r * 1.35f;
                    calibratedLights++;
                }
            }
            // Dedicated URP Hero Accent Lights for WheelHall (Zone 0), S1 Lantern Stairs (Zone 1), and S3 Glacial Mirror Abyss (Zone 3)
            var hallObj = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
            if (hallObj)
            {
                var hKey = new GameObject("UW_URP_WheelHallMoonKey").AddComponent<Light>();
                hKey.transform.SetParent(rig.transform, false);
                hKey.transform.position = hallObj.transform.TransformPoint(new Vector3(25f, 15.5f, -5.5f));
                hKey.transform.LookAt(hallObj.transform.TransformPoint(new Vector3(2f, 5.5f, 0f)));
                hKey.type = LightType.Spot;
                hKey.spotAngle = 78f;
                hKey.color = new Color(0.64f, 0.80f, 1.0f);
                hKey.intensity = 520f;
                hKey.range = 65f;
                hKey.shadows = LightShadows.None;

                var hWarm = new GameObject("UW_URP_WheelHallPorchAmber").AddComponent<Light>();
                hWarm.transform.SetParent(rig.transform, false);
                hWarm.transform.position = hallObj.transform.TransformPoint(new Vector3(11.5f, 4.8f, 0f));
                hWarm.type = LightType.Point;
                hWarm.color = new Color(1.0f, 0.62f, 0.24f);
                hWarm.intensity = 135f;
                hWarm.range = 26f;
                hWarm.shadows = LightShadows.None;

                // V25 3A WheelHall Naihe River moonlit water shimmer + upper double-eave cool grazing rim (eliminates crushed black roof/banks!)
                var hRiver = new GameObject("UW_URP_NaiRiverMoonShimmer").AddComponent<Light>();
                hRiver.transform.SetParent(rig.transform, false);
                hRiver.transform.position = hallObj.transform.TransformPoint(new Vector3(18.5f, 5.2f, 0f));
                hRiver.type = LightType.Point;
                hRiver.color = new Color(0.46f, 0.70f, 0.96f);
                hRiver.intensity = 155f;
                hRiver.range = 38f;
                hRiver.shadows = LightShadows.None;
                uwLiving.wheelHallOrigin = hallObj.transform.position;
            }
            // V25 3A FIX for Z2 S2 Molten Cliff (eliminates ink-black void -> readable chains, bronze Taotie winch teeth, lava cliffs & wet stairs!)
            var f6 = Foot(6); int d6 = Dir(6);
            var s2Magma = new GameObject("UW_URP_S2_MoltenVolcanicGlow").AddComponent<Light>();
            s2Magma.transform.SetParent(rig.transform, false);
            s2Magma.transform.position = f6 + new Vector3(d6 * 4.5f, 2.2f, -3.5f);
            s2Magma.type = LightType.Point;
            s2Magma.color = new Color(1.0f, 0.36f, 0.08f);
            s2Magma.intensity = 220f;
            s2Magma.range = 34f;
            s2Magma.shadows = LightShadows.None;

            var s2StairRim = new GameObject("UW_URP_S2_StairCavernRimFill").AddComponent<Light>();
            s2StairRim.transform.SetParent(rig.transform, false);
            s2StairRim.transform.position = f6 + new Vector3(-d6 * 2.5f, 5.8f, 1.5f);
            s2StairRim.type = LightType.Point;
            s2StairRim.color = new Color(0.54f, 0.66f, 0.86f);
            s2StairRim.intensity = 195f;
            s2StairRim.range = 36f;
            s2StairRim.shadows = LightShadows.None;

            var s2WinchFill = new GameObject("UW_URP_S2_WinchChainBounce").AddComponent<Light>();
            s2WinchFill.transform.SetParent(rig.transform, false);
            s2WinchFill.transform.position = f6 + new Vector3(d6 * 1.6f, 3.6f, -1.6f);
            s2WinchFill.type = LightType.Point;
            s2WinchFill.color = new Color(1.0f, 0.56f, 0.20f);
            s2WinchFill.intensity = 120f;
            s2WinchFill.range = 20f;
            s2WinchFill.shadows = LightShadows.None;
            // S1 Lantern Staircase + Life-and-Death Book Scroll Altar warm amber + misty teal-blue cavern fill (EXACT 区域 1 concept!)
            var s1Warm = new GameObject("UW_URP_S1_StairAmberPool").AddComponent<Light>();
            s1Warm.transform.SetParent(rig.transform, false);
            s1Warm.transform.position = Foot(2) + new Vector3(-Dir(2) * 1.1f, 2.8f, -2.6f);
            s1Warm.type = LightType.Point;
            s1Warm.color = new Color(1.0f, 0.72f, 0.34f);
            s1Warm.intensity = 90f;
            s1Warm.range = 20f;
            s1Warm.shadows = LightShadows.None;

            var s1Rim = new GameObject("UW_URP_S1_CavernCoolFill").AddComponent<Light>();
            s1Rim.transform.SetParent(rig.transform, false);
            s1Rim.transform.position = Foot(2) + new Vector3(Dir(2) * 4.5f, 5.2f, -1.8f);
            s1Rim.type = LightType.Point;
            s1Rim.color = new Color(0.42f, 0.64f, 0.88f);
            s1Rim.intensity = 135f;
            s1Rim.range = 28f;
            s1Rim.shadows = LightShadows.None;

            // S3 Glacial Mirror Abyss: V30 Balanced Glacial Cyan Rim (FIXED white soffit overexposure!) + Eerie Mirror Vortex Aura + Warm Amber Lantern Contrast!
            var fm3 = Foot(11); int dm3 = Dir(11);
            var s3Ice = new GameObject("UW_URP_S3_GlacialCrystalGlow").AddComponent<Light>();
            s3Ice.transform.SetParent(rig.transform, false);
            s3Ice.transform.position = fm3 + new Vector3(-dm3 * 2.2f, 3.0f, -4.2f);
            s3Ice.type = LightType.Point;
            s3Ice.color = new Color(0.36f, 0.78f, 1.0f);
            s3Ice.intensity = 42f;
            s3Ice.range = 24f;
            s3Ice.shadows = LightShadows.None;

            // Dedicated soft pale moonlight-white rim light behind overhead S3 hanging icicles (colorless wet glass glints, NOT neon cyan!)
            var s3IceBack = new GameObject("UW_URP_S3_OverheadIceBacklight").AddComponent<Light>();
            s3IceBack.transform.SetParent(rig.transform, false);
            s3IceBack.transform.position = fm3 + new Vector3(-dm3 * 5.6f, 6.2f, -3.0f);
            s3IceBack.type = LightType.Point;
            s3IceBack.color = new Color(0.84f, 0.91f, 0.97f);
            s3IceBack.intensity = 38f;
            s3IceBack.range = 16f;
            s3IceBack.shadows = LightShadows.None;

            var s3MirrorGlow = new GameObject("UW_URP_S3_KarmaMirrorAura").AddComponent<Light>();
            s3MirrorGlow.transform.SetParent(rig.transform, false);
            s3MirrorGlow.transform.position = fm3 + new Vector3(-dm3 * 1.4f, 2.25f, -2.25f);
            s3MirrorGlow.type = LightType.Point;
            s3MirrorGlow.color = new Color(0.24f, 0.82f, 0.92f);
            s3MirrorGlow.intensity = 42f;
            s3MirrorGlow.range = 12f;
            s3MirrorGlow.shadows = LightShadows.None;

            var s3Warm = new GameObject("UW_URP_S3_MirrorLanternWarm").AddComponent<Light>();
            s3Warm.transform.SetParent(rig.transform, false);
            s3Warm.transform.position = fm3 + new Vector3(-dm3 * 1.55f, 2.15f, 0.95f);
            s3Warm.type = LightType.Point;
            s3Warm.color = new Color(1.0f, 0.64f, 0.24f);
            s3Warm.intensity = 68f;
            s3Warm.range = 15f;
            s3Warm.shadows = LightShadows.None;

            // S4 Ghost Gate Skylight: Dramatic 3A Heaven Skylight pouring cool golden-cyan beam down onto darkened Xuanwu Ghost Gate + flanking warm bronze braziers!
            var f16 = Foot(16); int d16 = Dir(16);
            var s4Plaque = new GameObject("UW_URP_S4_GhostGatePlaqueFill").AddComponent<Light>();
            s4Plaque.transform.SetParent(rig.transform, false);
            s4Plaque.transform.position = f16 + new Vector3(-d16 * 2.2f, 5.2f, 1.8f);
            s4Plaque.type = LightType.Point;
            s4Plaque.color = new Color(0.76f, 0.88f, 1.0f);
            s4Plaque.intensity = 155f;
            s4Plaque.range = 28f;
            s4Plaque.shadows = LightShadows.None;

            var s4SkySpot = new GameObject("UW_URP_S4_HeavenSkylightBeam").AddComponent<Light>();
            s4SkySpot.transform.SetParent(rig.transform, false);
            s4SkySpot.transform.position = f16 + new Vector3(d16 * 1.8f, 15.5f, -1.2f);
            s4SkySpot.transform.LookAt(f16 + new Vector3(0f, 1.8f, -0.5f));
            s4SkySpot.type = LightType.Spot;
            s4SkySpot.spotAngle = 74f;
            s4SkySpot.color = new Color(0.84f, 0.92f, 1.0f);
            s4SkySpot.intensity = 680f;
            s4SkySpot.range = 46f;
            s4SkySpot.shadows = LightShadows.None;

            var s4StairFill = new GameObject("UW_URP_S4_AscentStairCoolFill").AddComponent<Light>();
            s4StairFill.transform.SetParent(rig.transform, false);
            s4StairFill.transform.position = f16 + new Vector3(-d16 * 6.5f, 4.6f, 4.8f);
            s4StairFill.type = LightType.Point;
            s4StairFill.color = new Color(0.52f, 0.68f, 0.88f);
            s4StairFill.intensity = 135f;
            s4StairFill.range = 28f;
            s4StairFill.shadows = LightShadows.None;

            // Subtle physical volumetric Heaven Skylight shaft cone pouring cleanly through the Ghost Gate ceiling opening!
            var shGodRay = Shader.Find("Zaomeng/NineHeaven/GodRay_URP") ?? shShaft;
            if (shGodRay)
            {
                var rayMat = new Material(shGodRay) { name = "M_UW_S4_HeavenSkylightRay" };
                rayMat.SetColor("_Color", new Color(0.84f, 0.93f, 1.0f, 0.24f));
                if (rayMat.HasProperty("_SoftEdge")) rayMat.SetFloat("_SoftEdge", 1.8f);
                if (rayMat.HasProperty("_Intensity")) rayMat.SetFloat("_Intensity", 1.05f);
                string rmPath = MatsDir + "/M_UW_S4_HeavenSkylightRay.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(rmPath) != null) AssetDatabase.DeleteAsset(rmPath);
                AssetDatabase.CreateAsset(rayMat, rmPath);
                for (int k = 0; k < 2; k++)
                {
                    var rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.DestroyImmediate(rq.GetComponent<Collider>());
                    rq.name = $"UW_URP_S4_HeavenGodRay_{k}";
                    rq.transform.SetParent(rig.transform, false);
                    rq.transform.position = f16 + new Vector3(d16 * 0.4f, 7.6f, -0.6f);
                    rq.transform.rotation = Quaternion.Euler(0f, -24f + k * 75f, 12f);
                    rq.transform.localScale = new Vector3(7.2f, 16.5f, 1f);
                    var mr = rq.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = rayMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            // V25/V30 3A Subterranean Basalt Cavern Volume, Spider Lilies, Nether Braziers, Soul Banners, Guardian Lions & Stalactite Vaults!
            DressUnderworld3DCavernVolume(scene, rig.transform, hallObj, shRealist, shIce, shLit, pbrPack);

            // V25 Act 1 -> Act 2 Seamless Campaign Portal right through Zone 4 Ghost Gate Archway -> NineHeaven_V6_T1_J1_T2!
            var exitPortalGo = new GameObject("V25_Portal_Underworld_To_NineHeaven_T1");
            exitPortalGo.transform.SetParent(rig.transform, false);
            exitPortalGo.transform.position = Foot(16) + new Vector3(Dir(16) * 1.4f, 0.5f, -0.6f);
            var exitPortal = exitPortalGo.AddComponent<NineHeavenRealmPortal>();
            exitPortal.portalLabel = "踏出鬼门关 · 登临九重天";
            exitPortal.mode = NineHeavenRealmPortal.PortalMode.LoadScene;
            exitPortal.targetSceneName = "NineHeaven_V6_T1_J1_T2";
            exitPortal.triggerRadius = 3.2f;
            exitPortal.requireInteractKey = false;
            Debug.Log($"[UW_URP] Physically calibrated {calibratedLights} Built-in Point/Spot lights to URP 14 inverse-square energy.");

            // Refresh Reflection Probes AFTER URP light calibration so wet basalt, black ice, and obsidian mirror catch real fiery/amber/cyan reflections!
            int bakedProbes = 0;
            foreach (var rp in UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true))
            {
                rp.mode = ReflectionProbeMode.Baked;
                rp.intensity = 1.25f;
                string exr = ProbesDir + "/" + SanitizeFileName(rp.gameObject.name) + "_" + bakedProbes + ".exr";
                Lightmapping.BakeReflectionProbe(rp, exr);
                bakedProbes++;
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScene);

            // 5. Hard Zero-Pink Shader Audit!
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);
            var sb = new StringBuilder();
            sb.AppendLine("=== Underworld_URP_Candidate.unity Hard Shader & Scene Audit ===");
            int totalRenderers = 0, errorPink = 0, legacyNonURP = 0;
            var bad = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    totalRenderers++;
                    foreach (var mt in r.sharedMaterials)
                    {
                        if (!mt || !mt.shader) { errorPink++; bad.Add($"NULL:{r.name}"); continue; }
                        string sn = mt.shader.name;
                        if (sn.Contains("Error") || !mt.shader.isSupported) { errorPink++; bad.Add($"ERR:{r.name}:{sn}"); }
                        else if (!sn.StartsWith("Universal Render Pipeline/") && !sn.EndsWith("_URP")) { legacyNonURP++; bad.Add($"LEGACY:{r.name}:{sn}"); }
                    }
                }
            }
            sb.AppendLine($"[1. SHADERS] Renderers={totalRenderers} | UpgradedUniqueMats={clonedCount} | ErrorPink={errorPink} | LegacyNonURP={legacyNonURP} -> {(errorPink == 0 && legacyNonURP == 0 ? "PASS" : "FAIL")}");
            sb.AppendLine($"[2. PROBES]  BakedReflectionProbes={bakedProbes}");
            sb.AppendLine("[3. SHADER MAPPINGS]");
            foreach (var kv in shaderSummary.OrderByDescending(k => k.Value))
                sb.AppendLine($"   {kv.Value,3}x  {kv.Key}");
            foreach (var b in bad) sb.AppendLine("   ! " + b);
            File.WriteAllText(Path.Combine(absOut, "underworld_urp_audit.txt"), sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());

            // 6. Simulate Underworld Living VFX for offline audit frames, render ALL 5 Zones + 2 Hero Closeups, then clean temp runtime container!
            uwLiving.SimulateForVisualAudit(3.8f);
            RenderUnderworld5Zones(scene, absOut);
            var tmpLiving = uwLiving.transform.Find("UW_LivingEnv_Runtime");
            if (tmpLiving) UnityEngine.Object.DestroyImmediate(tmpLiving.gameObject);

            // Politely preserve Session C's Wukong V4 AAA Player swapper wiring on Act 1 if installed!
            try
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("Zaomeng.WukongV4Candidate.Editor.WukongV4CandidateImporterEditor");
                    var mi = t?.GetMethod("ToggleV4InCurrentScene", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (mi != null) { mi.Invoke(null, new object[] { true }); break; }
                }
            }
            catch (Exception ex) { Debug.LogWarning("[UW_URP] Preserve WukongV4 wiring skipped: " + ex.Message); }

            EditorSceneManager.SaveScene(scene, TargetScene);

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            Debug.Log("[UW_URP] === DONE! Candidate scene saved to " + TargetScene + " ===");
        }

        struct UnderworldPbrPack
        {
            public Texture2D slateAlb, slateNrm, slateAO, slateMS;
            public Texture2D wallAlb, wallNrm, wallAO, wallMS;
            public Texture2D cliffAlb, cliffNrm, cliffAO, cliffMS;
        }

        static string ClassifyUnderworldMatRole(Material src, string srcShader, string objName)
        {
            if (srcShader != "Standard" && !srcShader.StartsWith("Legacy") && !srcShader.Contains("Diffuse"))
                return "native";
            string lo = (src.name + " " + objName).ToLowerInvariant();
            if (lo.Contains("熔岩") || lo.Contains("lantern") || lo.Contains("lamp") || lo.Contains("灯") ||
                lo.Contains("薄雾") || lo.Contains("雾") || lo.Contains("veil") || lo.Contains("mist") ||
                lo.Contains("scroll") || lo.Contains("卷") || lo.Contains("书") || lo.Contains("纸") ||
                lo.Contains("金") || lo.Contains("铜") || lo.Contains("bronze") || lo.Contains("gold") ||
                lo.Contains("铁") || lo.Contains("iron") || lo.Contains("木") || lo.Contains("wood") ||
                lo.Contains("漆") || lo.Contains("瓦") || lo.Contains("roof") || lo.Contains("tile") ||
                lo.Contains("门板") || lo.Contains("窗") || lo.Contains("water") || lo.Contains("river") ||
                lo.Contains("mirror") || lo.Contains("镜") || lo.Contains("ice") || lo.Contains("冰") ||
                src.renderQueue >= 3000 || src.IsKeywordEnabled("_EMISSION") || src.IsKeywordEnabled("_ALPHATEST_ON"))
                return "standard";

            float metal = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            if (metal > 0.35f) return "standard";

            if (lo.Contains("岩") || lo.Contains("洞") || lo.Contains("崖") || lo.Contains("cliff") || lo.Contains("rock") || lo.Contains("cavern") || lo.Contains("山"))
                return "cavernrock";
            if (lo.Contains("floor") || lo.Contains("ground") || lo.Contains("stair") || lo.Contains("step") ||
                lo.Contains("阶") || lo.Contains("台") || lo.Contains("桥") || lo.Contains("廊") || lo.Contains("石面") || lo.Contains("路") || lo.Contains("地"))
                return "floorstone";
            if (lo.Contains("鬼门") || lo.Contains("牌楼") || lo.Contains("栏") || lo.Contains("碑") || lo.Contains("柱") ||
                lo.Contains("stone") || lo.Contains("石") || lo.Contains("座") || lo.Contains("基") || lo.Contains("墙") || lo.Contains("df-04"))
                return "archstone";
            return "standard";
        }

        static Material UpgradeSingleMaterial(
            Material src, string srcShader, string objName, string roleTag,
            Shader shRealist, Shader shIce, Shader shShaft, Shader shRiver, Shader shMirror,
            Shader shLit, Shader shUnlit, Shader shPartUnlit, Texture2D basaltNrm, UnderworldPbrPack pbr)
        {
            string loName = (src.name + " " + objName).ToLowerInvariant();

            // 1. YiXiYou/Carved Hall Realistic PBR -> Zaomeng/NineHeaven/RealistPBR_URP (V30 deepened dark Xuanwu basalt + crisp wet puddles!)
            if (srcShader == "YiXiYou/Carved Hall Realistic PBR")
            {
                var dst = new Material(shRealist) { name = src.name + "_URP" };
                Color tint = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
                bool isFloorOrStair = loName.Contains("floor") || loName.Contains("ground") || loName.Contains("stair") || loName.Contains("step")
                    || loName.Contains("阶") || loName.Contains("台") || loName.Contains("桥") || loName.Contains("廊") || loName.Contains("石面") || loName.Contains("路");
                bool isGhostGateOrArch = loName.Contains("鬼门") || loName.Contains("牌楼") || loName.Contains("栏") || loName.Contains("碑") || loName.Contains("gate") || loName.Contains("arch");

                // Deepen overly bright chalky grey stone into authentic dark blue-black Xuanwu Underworld stone!
                Color targetTint = isGhostGateOrArch
                    ? Color.Lerp(tint, new Color(0.42f, 0.48f, 0.56f, 1f), 0.62f)
                    : Color.Lerp(tint, new Color(0.68f, 0.74f, 0.80f, 1f), 0.36f);
                dst.SetColor("_Color", targetTint);

                Texture srcAlb = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                Texture srcNrm = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
                Texture srcMS  = src.HasProperty("_MSMap") ? src.GetTexture("_MSMap") : null;
                Texture srcAO  = src.HasProperty("_AOMap") ? src.GetTexture("_AOMap") : null;

                // Blend in certified 4K Poly Haven slate/stone maps if source texture is missing or generic
                if (isFloorOrStair && pbr.slateAlb && pbr.slateNrm)
                {
                    dst.SetTexture("_MainTex", pbr.slateAlb);
                    dst.SetTexture("_BumpMap", pbr.slateNrm); dst.EnableKeyword("_NORMALMAP");
                    if (pbr.slateMS) { dst.SetTexture("_MetallicGlossMap", pbr.slateMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    if (pbr.slateAO) dst.SetTexture("_OcclusionMap", pbr.slateAO);
                }
                else
                {
                    if (srcAlb) dst.SetTexture("_MainTex", srcAlb);
                    else if (pbr.wallAlb) dst.SetTexture("_MainTex", pbr.wallAlb);
                    if (srcNrm) { dst.SetTexture("_BumpMap", srcNrm); dst.EnableKeyword("_NORMALMAP"); }
                    else if (pbr.wallNrm) { dst.SetTexture("_BumpMap", pbr.wallNrm); dst.EnableKeyword("_NORMALMAP"); }
                    if (srcMS) { dst.SetTexture("_MetallicGlossMap", srcMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    else if (pbr.wallMS) { dst.SetTexture("_MetallicGlossMap", pbr.wallMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    if (srcAO) dst.SetTexture("_OcclusionMap", srcAO);
                    else if (pbr.wallAO) dst.SetTexture("_OcclusionMap", pbr.wallAO);
                }

                float tile = src.HasProperty("_Tiling") ? src.GetFloat("_Tiling") : 0.65f;
                float bump = src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 0.85f;
                float metal = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0.0f;
                float smoothBias = src.HasProperty("_SmoothnessBias") ? src.GetFloat("_SmoothnessBias") : 0.0f;
                float wet = src.HasProperty("_Wetness") ? src.GetFloat("_Wetness") : 0.25f;
                float moss = src.HasProperty("_MossStrength") ? src.GetFloat("_MossStrength") : 0.15f;

                dst.SetFloat("_TileScale", isFloorOrStair ? 0.56f : Mathf.Clamp(tile * 0.82f, 0.28f, 1.15f));
                dst.SetFloat("_AntiTileBlend", 0.34f);
                dst.SetFloat("_BumpScale", Mathf.Clamp(bump * 1.42f, 0.85f, 2.05f));
                dst.SetFloat("_DetailScale", 3.6f);
                dst.SetFloat("_DetailStrength", 0.28f);
                dst.SetFloat("_ParallaxStrength", 0.0f);
                dst.SetFloat("_GlossScale", Mathf.Clamp(0.64f + smoothBias * 0.9f, 0.25f, 1.15f));
                dst.SetFloat("_MetalBoost", metal);
                dst.SetFloat("_Wetness", Mathf.Max(wet, isFloorOrStair ? 0.54f : 0.38f));
                dst.SetFloat("_TopAmount", Mathf.Max(moss * 0.75f, isFloorOrStair ? 0.24f : 0.14f));
                dst.SetColor("_TopColor", new Color(0.06f, 0.14f, 0.09f, 1f));
                dst.SetFloat("_LichenAmount", 0.0f);
                dst.SetFloat("_CrackStrength", isFloorOrStair ? 0.18f : 0.14f);
                dst.SetFloat("_RunoffStrength", 0.26f);
                dst.SetFloat("_CreviceStrength", 0.48f);
                dst.SetFloat("_VerticalDarken", 0.16f);
                dst.SetFloat("_PuddleStrength", isFloorOrStair ? 0.28f : 0.0f);
                dst.SetFloat("_PuddleThresh", 0.62f);
                dst.SetFloat("_HeightMistDensity", 0.0f);
                dst.SetColor("_SkyReflTint", new Color(0.24f, 0.42f, 0.58f, 1f));
                dst.SetFloat("_AlbedoLift", isGhostGateOrArch ? 0.84f : 1.08f);
                dst.SetFloat("_Desaturate", 0.28f);
                return dst;
            }

            // 1B. V30 UPGRADE: Legacy Standard stone floors, Ghost Gate, balustrades & cavern rock walls -> 4K Poly Haven RealistPBR_URP!
            if (roleTag == "cavernrock" || roleTag == "floorstone" || roleTag == "archstone")
            {
                var dst = new Material(shRealist) { name = src.name + "_" + roleTag + "_URP" };
                Color tint = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
                if (roleTag == "cavernrock")
                {
                    if (pbr.cliffAlb) dst.SetTexture("_MainTex", pbr.cliffAlb);
                    if (pbr.cliffNrm) { dst.SetTexture("_BumpMap", pbr.cliffNrm); dst.EnableKeyword("_NORMALMAP"); }
                    if (pbr.cliffAO)  dst.SetTexture("_OcclusionMap", pbr.cliffAO);
                    if (pbr.cliffMS)  { dst.SetTexture("_MetallicGlossMap", pbr.cliffMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    dst.SetColor("_Color", new Color(0.26f, 0.34f, 0.42f, 1f));
                    dst.SetFloat("_TileScale", 0.24f);
                    dst.SetFloat("_AntiTileBlend", 0.36f);
                    dst.SetFloat("_BumpScale", 1.78f);
                    dst.SetFloat("_DetailScale", 3.6f);
                    dst.SetFloat("_DetailStrength", 0.28f);
                    dst.SetFloat("_GlossScale", 0.58f);
                    dst.SetFloat("_Wetness", 0.66f);
                    dst.SetFloat("_TopAmount", 0.16f);
                    dst.SetColor("_TopColor", new Color(0.05f, 0.13f, 0.09f, 1f));
                    dst.SetFloat("_CrackStrength", 0.15f);
                    dst.SetFloat("_RunoffStrength", 0.30f);
                    dst.SetFloat("_CreviceStrength", 0.50f);
                    dst.SetFloat("_VerticalDarken", 0.14f);
                    dst.SetFloat("_PuddleStrength", 0.0f);
                    dst.SetFloat("_AlbedoLift", 0.92f);
                    dst.SetFloat("_Desaturate", 0.68f);
                }
                else if (roleTag == "floorstone")
                {
                    if (pbr.slateAlb) dst.SetTexture("_MainTex", pbr.slateAlb);
                    if (pbr.slateNrm) { dst.SetTexture("_BumpMap", pbr.slateNrm); dst.EnableKeyword("_NORMALMAP"); }
                    if (pbr.slateAO)  dst.SetTexture("_OcclusionMap", pbr.slateAO);
                    if (pbr.slateMS)  { dst.SetTexture("_MetallicGlossMap", pbr.slateMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    dst.SetColor("_Color", Color.Lerp(tint, new Color(0.46f, 0.52f, 0.58f, 1f), 0.70f));
                    dst.SetFloat("_TileScale", 0.54f);
                    dst.SetFloat("_AntiTileBlend", 0.34f);
                    dst.SetFloat("_BumpScale", 1.50f);
                    dst.SetFloat("_DetailScale", 3.4f);
                    dst.SetFloat("_DetailStrength", 0.26f);
                    dst.SetFloat("_GlossScale", 0.68f);
                    dst.SetFloat("_Wetness", 0.56f);
                    dst.SetFloat("_TopAmount", 0.26f);
                    dst.SetColor("_TopColor", new Color(0.06f, 0.14f, 0.08f, 1f));
                    dst.SetFloat("_CrackStrength", 0.18f);
                    dst.SetFloat("_RunoffStrength", 0.24f);
                    dst.SetFloat("_CreviceStrength", 0.48f);
                    dst.SetFloat("_VerticalDarken", 0.14f);
                    dst.SetFloat("_PuddleStrength", 0.30f);
                    dst.SetFloat("_PuddleThresh", 0.60f);
                    dst.SetFloat("_AlbedoLift", 0.96f);
                    dst.SetFloat("_Desaturate", 0.38f);
                }
                else // archstone (Ghost Gate, carved balustrades, steles, pedestals -> dark weathered Xuanwu ancient stone!)
                {
                    if (pbr.wallAlb) dst.SetTexture("_MainTex", pbr.wallAlb);
                    if (pbr.wallNrm) { dst.SetTexture("_BumpMap", pbr.wallNrm); dst.EnableKeyword("_NORMALMAP"); }
                    if (pbr.wallAO)  dst.SetTexture("_OcclusionMap", pbr.wallAO);
                    if (pbr.wallMS)  { dst.SetTexture("_MetallicGlossMap", pbr.wallMS); dst.EnableKeyword("_METALLICGLOSSMAP"); }
                    // Prevent chalky pale white Ghost Gate! Give rich dark blue-slate chiseled temple stone
                    dst.SetColor("_Color", Color.Lerp(tint, new Color(0.38f, 0.45f, 0.54f, 1f), 0.72f));
                    dst.SetFloat("_TileScale", 0.52f);
                    dst.SetFloat("_AntiTileBlend", 0.30f);
                    dst.SetFloat("_BumpScale", 1.48f);
                    dst.SetFloat("_DetailScale", 3.6f);
                    dst.SetFloat("_DetailStrength", 0.28f);
                    dst.SetFloat("_GlossScale", 0.58f);
                    dst.SetFloat("_Wetness", 0.44f);
                    dst.SetFloat("_TopAmount", 0.18f);
                    dst.SetColor("_TopColor", new Color(0.07f, 0.15f, 0.10f, 1f));
                    dst.SetFloat("_CrackStrength", 0.16f);
                    dst.SetFloat("_RunoffStrength", 0.32f);
                    dst.SetFloat("_CreviceStrength", 0.54f);
                    dst.SetFloat("_VerticalDarken", 0.18f);
                    dst.SetFloat("_PuddleStrength", 0.0f);
                    dst.SetFloat("_AlbedoLift", 0.86f);
                    dst.SetFloat("_Desaturate", 0.42f);
                }
                dst.SetFloat("_LichenAmount", 0.0f);
                dst.SetFloat("_ParallaxStrength", 0.0f);
                dst.SetFloat("_HeightMistDensity", 0.0f);
                dst.SetColor("_SkyReflTint", new Color(0.24f, 0.42f, 0.60f, 1f));
                return dst;
            }

            // 2. YiXiYou/Dark Glacial Ice -> Zaomeng/NineHeaven/GlacialIce_URP (V30 Real Colorless-Frosted Refractive Wet Ice)
            if (srcShader == "YiXiYou/Dark Glacial Ice")
            {
                var dst = new Material(shIce) { name = src.name + "_URP" };
                dst.SetColor("_IceColor", new Color(0.72f, 0.82f, 0.88f, 1f));
                dst.SetColor("_FrostColor", new Color(0.88f, 0.92f, 0.95f, 1f));
                dst.SetColor("_RimColor", new Color(0.86f, 0.94f, 0.99f, 1f));
                if (basaltNrm) dst.SetTexture("_BumpMap", basaltNrm);
                dst.SetFloat("_BumpScale", 0.42f);
                dst.SetFloat("_TileScale", 0.55f);
                dst.SetFloat("_FrostAmount", 0.34f);
                dst.SetFloat("_Opacity", 0.40f);
                dst.SetFloat("_Smoothness", 0.96f);
                dst.SetFloat("_FresnelGlow", 0.65f);
                return dst;
            }

            // 3. YiXiYou/Obsidian Karma Mirror -> Zaomeng/Underworld/KarmaMirror_URP (V30 luminous cyan-jade vortex!)
            if (srcShader == "YiXiYou/Obsidian Karma Mirror")
            {
                var dst = new Material(shMirror) { name = src.name + "_URP" };
                dst.SetColor("_BaseColor", new Color(0.022f, 0.068f, 0.095f, 1f));
                dst.SetColor("_SwirlColor", new Color(0.22f, 0.80f, 0.94f, 1f));
                dst.SetColor("_RimColor", new Color(0.42f, 0.88f, 0.84f, 1f));
                if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap")) dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                if (src.HasProperty("_BumpScale")) dst.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
                dst.SetFloat("_SwirlStrength", 1.68f);
                return dst;
            }

            // 4. YiXiYou/Heaven Shaft -> Zaomeng/Underworld/HeavenShaft_URP
            if (srcShader == "YiXiYou/Heaven Shaft")
            {
                var dst = new Material(shShaft) { name = src.name + "_URP" };
                if (src.HasProperty("_Color")) dst.SetColor("_Color", src.GetColor("_Color"));
                if (src.HasProperty("_Veil")) dst.SetFloat("_Veil", src.GetFloat("_Veil"));
                if (src.HasProperty("_Power")) dst.SetFloat("_Power", src.GetFloat("_Power"));
                if (src.HasProperty("_EdgePower")) dst.SetFloat("_EdgePower", src.GetFloat("_EdgePower"));
                if (src.HasProperty("_NoiseScale")) dst.SetFloat("_NoiseScale", src.GetFloat("_NoiseScale"));
                return dst;
            }

            // 5. Nai River / UnderworldWater -> Zaomeng/Underworld/NaiRiver_URP
            if (srcShader == "Zaomeng/Nai River" || srcShader.Contains("UnderworldWater") || loName.Contains("black river") || loName.Contains("channel water"))
            {
                var dst = new Material(shRiver) { name = src.name + "_URP" };
                Color wc = src.HasProperty("_Color") ? src.GetColor("_Color") : new Color(0.028f, 0.068f, 0.082f, 1f);
                dst.SetColor("_Color", wc);
                if (src.HasProperty("_RiverCenter")) dst.SetFloat("_RiverCenter", src.GetFloat("_RiverCenter"));
                if (src.HasProperty("_HalfWidth")) dst.SetFloat("_HalfWidth", src.GetFloat("_HalfWidth"));
                return dst;
            }

            // 6. YiXiYou/Lantern Paper -> Native URP/Lit warm glowing paper
            if (srcShader == "YiXiYou/Lantern Paper")
            {
                var dst = new Material(shLit) { name = src.name + "_URP" };
                Color baseC = src.HasProperty("_Color") ? src.GetColor("_Color") : new Color(1f, 0.78f, 0.48f, 1f);
                Color emC = src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : baseC;
                float pwr = src.HasProperty("_Power") ? src.GetFloat("_Power") : 0.75f;
                dst.SetColor("_BaseColor", baseC);
                dst.SetFloat("_Metallic", 0f);
                dst.SetFloat("_Smoothness", 0.14f);
                dst.EnableKeyword("_EMISSION");
                dst.SetColor("_EmissionColor", emC * Mathf.Max(1.35f, pwr * 2.2f));
                return dst;
            }

            // 7. Additive / Particle / SoftSmoke / Beam shaders -> URP Particles/Unlit
            bool isAdditive = srcShader.Contains("Additive") || srcShader.Contains("Beam");
            bool isParticle = srcShader.Contains("Particle") || srcShader.Contains("Smoke") || srcShader.Contains("Cloud");
            if (isAdditive || isParticle)
            {
                var dst = new Material(shPartUnlit) { name = src.name + "_URP" };
                Color col = src.HasProperty("_TintColor") ? src.GetColor("_TintColor") :
                            (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex")) dst.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                dst.SetColor("_BaseColor", col);
                dst.SetFloat("_Surface", 1f);
                dst.SetFloat("_Blend", isAdditive ? 2f : 0f);
                dst.SetFloat("_SrcBlend", isAdditive ? (float)BlendMode.SrcAlpha : (float)BlendMode.SrcAlpha);
                dst.SetFloat("_DstBlend", isAdditive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                dst.SetFloat("_ZWrite", 0f);
                dst.SetFloat("_Cull", 0f);
                dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (isAdditive) dst.EnableKeyword("_BLENDMODE_ADD");
                dst.renderQueue = 3050;
                return dst;
            }

            // 8. Generic Standard / DoubleSided / Preview Surface / Emissive / Transparent -> URP/Lit
            var lit = new Material(shLit) { name = src.name + "_URP" };
            Texture mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            if (mainTex) lit.SetTexture("_BaseMap", mainTex);

            Color c = src.HasProperty("_Color") ? src.GetColor("_Color") :
                      (src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white);
            lit.SetColor("_BaseColor", c);

            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap"))
            {
                lit.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                lit.SetFloat("_BumpScale", src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 1.0f);
                lit.EnableKeyword("_NORMALMAP");
            }
            if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap"))
            {
                lit.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                lit.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (src.HasProperty("_OcclusionMap") && src.GetTexture("_OcclusionMap"))
                lit.SetTexture("_OcclusionMap", src.GetTexture("_OcclusionMap"));

            lit.SetFloat("_Metallic", src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f);
            float sm = src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") :
                       (src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.35f);
            lit.SetFloat("_Smoothness", sm);

            // Preserve emission (Lava cracks, Lantern glass, Gold plaques, Spectral glow, Paper scrolls)
            bool hasEm = src.IsKeywordEnabled("_EMISSION") || loName.Contains("熔岩") || loName.Contains("lantern") || loName.Contains("灯") || loName.Contains("lamp");
            if (src.HasProperty("_LampGlass") && src.GetFloat("_LampGlass") > 0.5f) hasEm = true;
            if (hasEm)
            {
                Color ec = src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") :
                           (loName.Contains("熔岩") ? new Color(2.4f, 0.55f, 0.08f) : c * 1.4f);
                if (ec.maxColorComponent > 0.01f)
                {
                    lit.EnableKeyword("_EMISSION");
                    lit.SetColor("_EmissionColor", ec);
                    if (src.HasProperty("_EmissionMap") && src.GetTexture("_EmissionMap"))
                        lit.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
                }
            }

            // Preserve Transparent / Mist / Fog / Veil materials
            bool isTrans = src.renderQueue >= 3000 || c.a < 0.96f || srcShader.Contains("Transparent") ||
                           loName.Contains("薄雾") || loName.Contains("淡金雾") || loName.Contains("veil") || loName.Contains("mist");
            if (isTrans)
            {
                lit.SetFloat("_Surface", 1f);
                lit.SetFloat("_Blend", 0f);
                lit.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lit.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                lit.SetFloat("_ZWrite", 0f);
                lit.SetFloat("_Cull", 0f);
                lit.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                lit.renderQueue = 3000;
            }
            else if (src.IsKeywordEnabled("_ALPHATEST_ON") || src.renderQueue == (int)RenderQueue.AlphaTest)
            {
                lit.SetFloat("_AlphaClip", 1f);
                lit.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.35f);
                lit.EnableKeyword("_ALPHATEST_ON");
                lit.SetFloat("_Cull", 0f);
            }

            if (srcShader.Contains("DoubleSided") || (src.HasProperty("_Cull") && src.GetFloat("_Cull") < 0.5f))
                lit.SetFloat("_Cull", 0f);

            return lit;
        }

        static void DressUnderworld3DCavernVolume(UnityEngine.SceneManagement.Scene scene, Transform parent, GameObject hallObj, Shader shRealist, Shader shIce, Shader shLit, UnderworldPbrPack pbr)
        {
            const string V6Models = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Models";
            const string V6Tex = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Textures";
            const string V18Models = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/Models";
            var pfBoulder = AssetDatabase.LoadAssetAtPath<GameObject>(V6Models + "/PolyHaven/PH_boulder_01.fbx");
            var pfRockFace = AssetDatabase.LoadAssetAtPath<GameObject>(V6Models + "/PolyHaven/PH_rock_face_01.fbx");
            var pfCliffA = AssetDatabase.LoadAssetAtPath<GameObject>(V6Models + "/V9_SolidCliffCore_A.fbx") ?? pfRockFace ?? pfBoulder;
            var pfCliffB = AssetDatabase.LoadAssetAtPath<GameObject>(V6Models + "/V9_SolidCliffCore_B.fbx") ?? pfBoulder;
            var pfCavernRib = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V26_3A_Underworld_CavernRibColumn.fbx");
            var pfCarvedDais = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V26_3A_Underworld_CarvedDaisTrim.fbx");
            // V30 Brand-New 3A Underworld Hero Assets!
            var pfSpiderLily = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_SpiderLilyCluster.fbx");
            var pfStalactite = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_StalactiteVaultCluster.fbx");
            var pfGlacialVault = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_GlacialIceVaultCluster.fbx");
            var pfFrozenMound = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_FrozenIceMound.fbx");
            var pfNetherBrazier = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_ChiseledNetherBrazier.fbx");
            var pfSoulBanner = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_SoulChainBannerPillar.fbx");
            var pfGhostTree = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/V30_3A_UW_GnarledGhostTree.fbx");
            var pfStoneLion = AssetDatabase.LoadAssetAtPath<GameObject>(V18Models + "/V24_T9_ImperialStoneLion.fbx");
            var pfIceCluster = AssetDatabase.LoadAssetAtPath<GameObject>(V18Models + "/V18_T5_IceCrystalCluster.fbx");
            if (!pfBoulder && !pfRockFace && !pfCliffA) return;

            Material SaveUwMat(Material mt, string fn)
            {
                mt.enableInstancing = true;
                string mp = MatsDir + "/" + fn + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(mp) != null) AssetDatabase.DeleteAsset(mp);
                AssetDatabase.CreateAsset(mt, mp);
                return AssetDatabase.LoadAssetAtPath<Material>(mp);
            }

            var basaltMat = new Material(shRealist) { name = "M_UW_URP_WetCavernBasalt" };
            var alb = pbr.cliffAlb ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_albedo.png");
            var nrm = pbr.cliffNrm ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_normal.png");
            var ao  = pbr.cliffAO  ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_ao.png");
            var ms  = pbr.cliffMS  ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_metallic_smoothness.png");
            if (alb) basaltMat.SetTexture("_MainTex", alb);
            if (nrm) { basaltMat.SetTexture("_BumpMap", nrm); basaltMat.EnableKeyword("_NORMALMAP"); }
            if (ao)  basaltMat.SetTexture("_OcclusionMap", ao);
            if (ms)  { basaltMat.SetTexture("_MetallicGlossMap", ms); basaltMat.EnableKeyword("_METALLICGLOSSMAP"); }
            basaltMat.SetColor("_Color", new Color(0.24f, 0.31f, 0.40f, 1f));
            basaltMat.SetFloat("_Desaturate", 0.72f);
            basaltMat.SetFloat("_AlbedoLift", 0.90f);
            basaltMat.SetFloat("_TileScale", 0.26f);
            basaltMat.SetFloat("_AntiTileBlend", 0.34f);
            basaltMat.SetFloat("_BumpScale", 1.75f);
            basaltMat.SetFloat("_DetailScale", 3.5f);
            basaltMat.SetFloat("_DetailStrength", 0.28f);
            basaltMat.SetFloat("_GlossScale", 0.58f);
            basaltMat.SetFloat("_Wetness", 0.65f);
            basaltMat.SetFloat("_CrackStrength", 0.14f);
            basaltMat.SetFloat("_CreviceStrength", 0.48f);
            basaltMat.SetFloat("_TopAmount", 0.12f);
            basaltMat.SetColor("_TopColor", new Color(0.05f, 0.13f, 0.08f, 1f));
            basaltMat.SetFloat("_LichenAmount", 0.0f);
            basaltMat.SetFloat("_PuddleStrength", 0.0f);
            basaltMat.SetFloat("_HeightMistDensity", 0.0f);
            basaltMat.SetColor("_SkyReflTint", new Color(0.26f, 0.44f, 0.64f, 1f));
            basaltMat = SaveUwMat(basaltMat, "M_UW_URP_WetCavernBasalt");

            // V30 Bespoke Underworld Hero Materials (Spider Lily scarlet petals/stamen/stems, Cast Bronze, Ember Glow, Tattered Soul Banner, Glacial Stalactite Ice, Xuanwu Lion Stone, Ghost Bark!)
            var matLilyPetal = new Material(shLit) { name = "M_UW_V30_SpiderLilyPetal" };
            matLilyPetal.SetColor("_BaseColor", new Color(0.76f, 0.04f, 0.03f, 1f));
            matLilyPetal.SetFloat("_Metallic", 0f);
            matLilyPetal.SetFloat("_Smoothness", 0.42f);
            matLilyPetal.SetFloat("_Cull", 0f);
            matLilyPetal.EnableKeyword("_EMISSION");
            matLilyPetal.SetColor("_EmissionColor", new Color(0.68f, 0.04f, 0.02f, 1f));
            matLilyPetal = SaveUwMat(matLilyPetal, "M_UW_V30_SpiderLilyPetal");

            var matLilyStamen = new Material(shLit) { name = "M_UW_V30_SpiderLilyStamen" };
            matLilyStamen.SetColor("_BaseColor", new Color(0.95f, 0.18f, 0.06f, 1f));
            matLilyStamen.SetFloat("_Smoothness", 0.35f);
            matLilyStamen.SetFloat("_Cull", 0f);
            matLilyStamen.EnableKeyword("_EMISSION");
            matLilyStamen.SetColor("_EmissionColor", new Color(1.15f, 0.16f, 0.05f, 1f));
            matLilyStamen = SaveUwMat(matLilyStamen, "M_UW_V30_SpiderLilyStamen");

            var matLilyStem = new Material(shLit) { name = "M_UW_V30_SpiderLilyStem" };
            matLilyStem.SetColor("_BaseColor", new Color(0.05f, 0.13f, 0.07f, 1f));
            matLilyStem.SetFloat("_Smoothness", 0.38f);
            matLilyStem.SetFloat("_Cull", 0f);
            matLilyStem = SaveUwMat(matLilyStem, "M_UW_V30_SpiderLilyStem");

            var matBronze = new Material(shLit) { name = "M_UW_V30_AncientBronze" };
            matBronze.SetColor("_BaseColor", new Color(0.32f, 0.26f, 0.16f, 1f));
            if (pbr.wallNrm) { matBronze.SetTexture("_BumpMap", pbr.wallNrm); matBronze.SetFloat("_BumpScale", 0.65f); matBronze.EnableKeyword("_NORMALMAP"); }
            matBronze.SetFloat("_Metallic", 0.84f);
            matBronze.SetFloat("_Smoothness", 0.54f);
            matBronze = SaveUwMat(matBronze, "M_UW_V30_AncientBronze");

            var matIron = new Material(shLit) { name = "M_UW_V30_ForgedIron" };
            matIron.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.19f, 1f));
            if (pbr.cliffNrm) { matIron.SetTexture("_BumpMap", pbr.cliffNrm); matIron.SetFloat("_BumpScale", 0.85f); matIron.EnableKeyword("_NORMALMAP"); }
            matIron.SetFloat("_Metallic", 0.88f);
            matIron.SetFloat("_Smoothness", 0.48f);
            matIron = SaveUwMat(matIron, "M_UW_V30_ForgedIron");

            var matEmber = new Material(shLit) { name = "M_UW_V30_NetherEmberCore" };
            matEmber.SetColor("_BaseColor", new Color(0.95f, 0.25f, 0.04f, 1f));
            matEmber.SetFloat("_Smoothness", 0.25f);
            matEmber.EnableKeyword("_EMISSION");
            matEmber.SetColor("_EmissionColor", new Color(4.2f, 1.05f, 0.18f, 1f));
            matEmber = SaveUwMat(matEmber, "M_UW_V30_NetherEmberCore");

            var matSoulBanner = new Material(shLit) { name = "M_UW_V30_TatteredSoulBanner" };
            matSoulBanner.SetColor("_BaseColor", new Color(0.16f, 0.03f, 0.04f, 1f));
            if (pbr.wallNrm) { matSoulBanner.SetTexture("_BumpMap", pbr.wallNrm); matSoulBanner.SetFloat("_BumpScale", 0.35f); matSoulBanner.EnableKeyword("_NORMALMAP"); }
            matSoulBanner.SetFloat("_Smoothness", 0.14f);
            matSoulBanner.SetFloat("_Cull", 0f);
            matSoulBanner = SaveUwMat(matSoulBanner, "M_UW_V30_TatteredSoulBanner");

            var matLanternGlow = new Material(shLit) { name = "M_UW_V30_SoulLanternGlow" };
            matLanternGlow.SetColor("_BaseColor", new Color(1.0f, 0.76f, 0.36f, 1f));
            matLanternGlow.EnableKeyword("_EMISSION");
            matLanternGlow.SetColor("_EmissionColor", new Color(3.2f, 1.85f, 0.58f, 1f));
            matLanternGlow = SaveUwMat(matLanternGlow, "M_UW_V30_SoulLanternGlow");

            var matGhostBark = new Material(shRealist) { name = "M_UW_V30_GhostTreeBark" };
            if (pbr.cliffAlb) matGhostBark.SetTexture("_MainTex", pbr.cliffAlb);
            if (pbr.cliffNrm) { matGhostBark.SetTexture("_BumpMap", pbr.cliffNrm); matGhostBark.EnableKeyword("_NORMALMAP"); }
            matGhostBark.SetColor("_Color", new Color(0.14f, 0.13f, 0.15f, 1f));
            matGhostBark.SetFloat("_TileScale", 0.85f);
            matGhostBark.SetFloat("_BumpScale", 1.85f);
            matGhostBark.SetFloat("_Wetness", 0.45f);
            matGhostBark.SetFloat("_CreviceStrength", 0.55f);
            matGhostBark.SetFloat("_AlbedoLift", 0.78f);
            matGhostBark.SetFloat("_Desaturate", 0.82f);
            matGhostBark = SaveUwMat(matGhostBark, "M_UW_V30_GhostTreeBark");

            var matXuanwuStone = new Material(shRealist) { name = "M_UW_V30_XuanwuGuardianStone" };
            if (pbr.cliffAlb) matXuanwuStone.SetTexture("_MainTex", pbr.cliffAlb);
            if (pbr.cliffNrm) { matXuanwuStone.SetTexture("_BumpMap", pbr.cliffNrm); matXuanwuStone.EnableKeyword("_NORMALMAP"); }
            if (pbr.cliffAO)  matXuanwuStone.SetTexture("_OcclusionMap", pbr.cliffAO);
            if (pbr.cliffMS)  { matXuanwuStone.SetTexture("_MetallicGlossMap", pbr.cliffMS); matXuanwuStone.EnableKeyword("_METALLICGLOSSMAP"); }
            matXuanwuStone.SetColor("_Color", new Color(0.24f, 0.30f, 0.36f, 1f));
            matXuanwuStone.SetFloat("_TileScale", 0.72f);
            matXuanwuStone.SetFloat("_BumpScale", 1.35f);
            matXuanwuStone.SetFloat("_Wetness", 0.56f);
            matXuanwuStone.SetFloat("_TopAmount", 0.18f);
            matXuanwuStone.SetColor("_TopColor", new Color(0.05f, 0.14f, 0.08f, 1f));
            matXuanwuStone.SetFloat("_CreviceStrength", 0.55f);
            matXuanwuStone.SetFloat("_AlbedoLift", 0.88f);
            matXuanwuStone.SetFloat("_Desaturate", 0.65f);
            matXuanwuStone = SaveUwMat(matXuanwuStone, "M_UW_V30_XuanwuGuardianStone");

            var matGlacialIce = new Material(shIce) { name = "M_UW_V30_GlacialStalactiteIce" };
            matGlacialIce.SetColor("_IceColor", new Color(0.72f, 0.82f, 0.88f, 1f));
            matGlacialIce.SetColor("_FrostColor", new Color(0.88f, 0.92f, 0.95f, 1f));
            matGlacialIce.SetColor("_RimColor", new Color(0.86f, 0.94f, 0.99f, 1f));
            if (pbr.cliffNrm) matGlacialIce.SetTexture("_BumpMap", pbr.cliffNrm);
            matGlacialIce.SetFloat("_BumpScale", 0.40f);
            matGlacialIce.SetFloat("_TileScale", 0.55f);
            matGlacialIce.SetFloat("_FrostAmount", 0.24f);
            matGlacialIce.SetFloat("_Opacity", 0.20f);
            matGlacialIce.SetFloat("_Smoothness", 0.97f);
            matGlacialIce.SetFloat("_FresnelGlow", 0.76f);
            matGlacialIce = SaveUwMat(matGlacialIce, "M_UW_V30_GlacialStalactiteIce");

            var dressRoot = new GameObject("UW_URP_3DBasaltGeology").transform;
            dressRoot.SetParent(parent, false);

            GameObject PlaceProp(GameObject pf, string nm, Vector3 worldPos, Vector3 euler, Vector3 scale, Material overrideMat = null, bool seatToGround = false, float seatOffsetY = 0f)
            {
                if (!pf) return null;
                var go = new GameObject(nm);
                go.transform.SetParent(dressRoot, false);
                go.transform.position = worldPos;
                go.transform.rotation = Quaternion.Euler(euler);
                go.transform.localScale = scale;
                PrefabUtility.InstantiatePrefab(pf, go.transform);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (overrideMat != null)
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++) arr[i] = overrideMat;
                        r.sharedMaterials = arr;
                    }
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (seatToGround)
                {
                    Physics.SyncTransforms();
                    if (Physics.Raycast(worldPos + Vector3.up * 3.5f, Vector3.down, out RaycastHit hit, 10.0f))
                    {
                        float minY = float.MaxValue;
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                        if (minY < float.MaxValue * 0.5f)
                            go.transform.position += Vector3.up * (hit.point.y - minY + seatOffsetY);
                    }
                }
                return go;
            }

            GameObject PlaceBasalt(GameObject pf, string nm, Vector3 worldPos, Vector3 euler, Vector3 scale)
                => PlaceProp(pf, nm, worldPos, euler, scale, basaltMat, false, 0f);

            GameObject PlaceSpiderLilies(string nm, Vector3 worldPos, float yaw, float sc, bool seatToGround = true)
            {
                var go = PlaceProp(pfSpiderLily, nm, worldPos, new Vector3(0f, yaw, 0f), Vector3.one * sc, null, seatToGround, -0.04f);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                        arr[i] = mn.Contains("stamen") ? matLilyStamen : (mn.Contains("stem") ? matLilyStem : matLilyPetal);
                    }
                    r.sharedMaterials = arr;
                }
                return go;
            }

            GameObject PlaceBrazier(string nm, Vector3 worldPos, float yaw, float sc, bool addWarmLight = true, float lightIntensity = 72f)
            {
                var go = PlaceProp(pfNetherBrazier, nm, worldPos, new Vector3(0f, yaw, 0f), Vector3.one * sc, null, true, -0.02f);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                        arr[i] = mn.Contains("ember") ? matEmber : (mn.Contains("bronze") ? matBronze : matXuanwuStone);
                    }
                    r.sharedMaterials = arr;
                }
                if (addWarmLight)
                {
                    var lg = new GameObject(nm + "_EmberLight").AddComponent<Light>();
                    lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = new Vector3(0f, 2.35f, 0f);
                    lg.type = LightType.Point;
                    lg.color = new Color(1.0f, 0.52f, 0.16f);
                    lg.intensity = lightIntensity;
                    lg.range = 16f;
                    lg.shadows = LightShadows.None;
                }
                return go;
            }

            GameObject PlaceSoulBanner(string nm, Vector3 worldPos, float yaw, float sc, bool seatToGround = true)
            {
                var go = PlaceProp(pfSoulBanner, nm, worldPos, new Vector3(0f, yaw, 0f), Vector3.one * sc, null, seatToGround, -0.03f);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                        arr[i] = mn.Contains("glow") || mn.Contains("lantern") ? matLanternGlow
                               : (mn.Contains("banner") ? matSoulBanner
                               : (mn.Contains("iron") ? matIron : matXuanwuStone));
                    }
                    r.sharedMaterials = arr;
                }
                return go;
            }

            GameObject PlaceGlacialVault(string nm, Vector3 worldPos, Vector3 euler, Vector3 scale)
            {
                var srcPf = pfGlacialVault ? pfGlacialVault : pfStalactite;
                var go = PlaceProp(srcPf, nm, worldPos, euler, scale, null, false);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                        arr[i] = mn.Contains("basalt") || mn.Contains("root") ? basaltMat : matGlacialIce;
                    }
                    r.sharedMaterials = arr;
                }
                return go;
            }

            GameObject PlaceFrozenMound(string nm, Vector3 worldPos, float yaw, float sc)
            {
                var srcPf = pfFrozenMound ? pfFrozenMound : pfIceCluster;
                var go = PlaceProp(srcPf, nm, worldPos, new Vector3(0f, yaw, 0f), Vector3.one * sc, null, true, -0.06f);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                        arr[i] = mn.Contains("basalt") || mn.Contains("root") ? basaltMat : matGlacialIce;
                    }
                    r.sharedMaterials = arr;
                }
                return go;
            }

            void AlignBasaltTopBelow(GameObject go, float maxY)
            {
                if (!go) return;
                float top = float.MinValue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.max.y > top) top = r.bounds.max.y;
                if (top > maxY && top > float.MinValue * 0.5f)
                    go.transform.position += Vector3.up * (maxY - top);
            }

            // 1. WheelHall & Naihe River (PM_01): Low waterline banks + Crimson Spider Lilies + Grounded Terrace Braziers & Guardian Stone Lions + Hanging Cavern Stalactite Vaults!
            if (hallObj)
            {
                Transform ht = hallObj.transform;
                // Measure EXACT Wheel Hall stone porch deck top Y (zero floating lions or braziers!)
                float whDeckY = ht.TransformPoint(new Vector3(11.5f, 1.55f, 0f)).y;
                Physics.SyncTransforms();
                if (Physics.Raycast(ht.TransformPoint(new Vector3(11.8f, 4.5f, 0f)), Vector3.down, out RaycastHit deckHit, 8.0f))
                    whDeckY = deckHit.point.y;
                Debug.Log($"[UW_URP] Measured WheelHall stone porch deck Y = {whDeckY:F2}");

                void SeatExactY(GameObject go, float targetY)
                {
                    if (!go) return;
                    float minY = float.MaxValue;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                    if (minY < float.MaxValue * 0.5f)
                        go.transform.position += Vector3.up * (targetY - minY - 0.02f);
                }

                PlaceBasalt(pfBoulder, "UW_WH_BankRock_L0", ht.TransformPoint(new Vector3(25.2f, -0.78f, -5.2f)), new Vector3(4f, 52f, -6f), new Vector3(1.15f, 0.58f, 1.15f));
                PlaceBasalt(pfBoulder, "UW_WH_BankRock_L1", ht.TransformPoint(new Vector3(21.2f, -1.20f, -6.8f)), new Vector3(4f, 28f, -6f), new Vector3(1.15f, 0.54f, 1.25f));
                PlaceBasalt(pfBoulder, "UW_WH_BankRock_L2", ht.TransformPoint(new Vector3(16.5f, -1.25f, -8.2f)), new Vector3(-6f, 115f, 6f), new Vector3(1.18f, 0.58f, 1.15f));
                PlaceBasalt(pfBoulder, "UW_WH_BankRock_R0", ht.TransformPoint(new Vector3(25.2f, -0.78f,  5.4f)), new Vector3(-4f, -58f, 6f), new Vector3(1.15f, 0.58f, 1.15f));
                PlaceBasalt(pfBoulder, "UW_WH_BankRock_R1", ht.TransformPoint(new Vector3(21.2f, -1.20f,  7.0f)), new Vector3(-5f, -42f, 6f), new Vector3(1.15f, 0.54f, 1.25f));
                PlaceBasalt(pfBoulder, "UW_WH_BankRock_R2", ht.TransformPoint(new Vector3(16.5f, -1.25f,  8.4f)), new Vector3(5f, -125f, -6f), new Vector3(1.18f, 0.58f, 1.15f));
                if (pfCavernRib)
                {
                    PlaceBasalt(pfCavernRib, "UW_WH_CavernRib_L1", ht.TransformPoint(new Vector3(-8.5f, -1.0f, -15.5f)), new Vector3(0f,  35f, 0f), new Vector3(1.15f, 1.15f, 1.15f));
                    PlaceBasalt(pfCavernRib, "UW_WH_CavernRib_R1", ht.TransformPoint(new Vector3(-8.5f, -1.0f,  15.5f)), new Vector3(0f, 145f, 0f), new Vector3(1.15f, 1.15f, 1.15f));
                    PlaceBasalt(pfCavernRib, "UW_WH_CavernRib_L2", ht.TransformPoint(new Vector3( 3.0f, -1.0f, -18.0f)), new Vector3(0f,  15f, 0f), new Vector3(1.05f, 1.10f, 1.05f));
                    PlaceBasalt(pfCavernRib, "UW_WH_CavernRib_R2", ht.TransformPoint(new Vector3( 3.0f, -1.0f,  18.0f)), new Vector3(0f, 165f, 0f), new Vector3(1.05f, 1.10f, 1.05f));
                }
                // V30 Wheel Hall Hero Dressing: Seated FLUSH on measured whDeckY porch deck!
                var whBrL = PlaceBrazier("UW_WH_NetherBrazier_L", ht.TransformPoint(new Vector3(12.2f, 1.6f, -4.4f)), 18f, 0.72f, true, 108f);
                var whBrR = PlaceBrazier("UW_WH_NetherBrazier_R", ht.TransformPoint(new Vector3(12.2f, 1.6f,  4.4f)), -18f, 0.72f, true, 108f);
                SeatExactY(whBrL, whDeckY);
                SeatExactY(whBrR, whDeckY);
                var whLnL = PlaceProp(pfStoneLion, "UW_WH_GuardianLion_L", ht.TransformPoint(new Vector3(12.5f, 1.6f, -8.8f)), new Vector3(0f, 76f, 0f), Vector3.one * 0.96f, matXuanwuStone, false);
                var whLnR = PlaceProp(pfStoneLion, "UW_WH_GuardianLion_R", ht.TransformPoint(new Vector3(12.5f, 1.6f,  8.8f)), new Vector3(0f, 104f, 0f), Vector3.one * 0.96f, matXuanwuStone, false);
                SeatExactY(whLnL, whDeckY);
                SeatExactY(whLnR, whDeckY);
                // Crimson Spider Lilies blooming along the misty foreground Naihe River banks!
                PlaceSpiderLilies("UW_WH_SpiderLily_L1", ht.TransformPoint(new Vector3(23.2f, -0.15f, -4.9f)), 25f, 1.15f, false);
                PlaceSpiderLilies("UW_WH_SpiderLily_L2", ht.TransformPoint(new Vector3(20.6f, -0.50f, -6.2f)), 110f, 1.25f, false);
                PlaceSpiderLilies("UW_WH_SpiderLily_L3", ht.TransformPoint(new Vector3(16.8f, -0.50f, -7.4f)), 215f, 1.15f, false);
                PlaceSpiderLilies("UW_WH_SpiderLily_R1", ht.TransformPoint(new Vector3(23.2f, -0.15f,  5.1f)), -35f, 1.15f, false);
                PlaceSpiderLilies("UW_WH_SpiderLily_R2", ht.TransformPoint(new Vector3(20.6f, -0.50f,  6.4f)), -125f, 1.25f, false);
                PlaceSpiderLilies("UW_WH_SpiderLily_R3", ht.TransformPoint(new Vector3(16.8f, -0.50f,  7.6f)), -200f, 1.15f, false);
                PlaceProp(pfGhostTree, "UW_WH_GhostTree_L", ht.TransformPoint(new Vector3(15.2f, -0.6f, -12.6f)), new Vector3(0f, 45f, 0f), Vector3.one * 1.25f, matGhostBark, false);
                PlaceProp(pfGhostTree, "UW_WH_GhostTree_R", ht.TransformPoint(new Vector3(15.2f, -0.6f,  12.6f)), new Vector3(0f, -135f, 0f), Vector3.one * 1.25f, matGhostBark, false);
                PlaceBasalt(pfStalactite, "UW_WH_StalactiteVault_L", ht.TransformPoint(new Vector3(-6.0f, 19.5f, -10.5f)), new Vector3(0f, 22f, 0f), new Vector3(1.55f, 1.45f, 1.55f));
                PlaceBasalt(pfStalactite, "UW_WH_StalactiteVault_R", ht.TransformPoint(new Vector3(-6.0f, 19.5f,  10.5f)), new Vector3(0f, 148f, 0f), new Vector3(1.55f, 1.45f, 1.55f));
            }

            // 2. S1 Lantern Stairs & Book Shrine (PM_02): Clean hanging shards + 4K Basalt Cavern + Crimson Spider Lilies + Bronze Brazier + Gnarled Ghost Tree + Hanging Stalactite Ceiling!
            var f2 = Foot(2); int d2 = Dir(2);
            int cleanedShards = 0;
            foreach (var rgo in scene.GetRootGameObjects())
            {
                if (!rgo.activeInHierarchy) continue;
                foreach (var t in rgo.GetComponentsInChildren<Transform>(true))
                {
                    if (!t || !t.name.Contains("UH05")) continue;
                    if (Vector3.Distance(t.position, f2) < 24.0f)
                    {
                        t.position += Vector3.up * 4.8f;
                        cleanedShards++;
                    }
                }
            }
            PlaceBasalt(pfRockFace ?? pfBoulder, "UW_S1_CavernCrag_BackL", f2 + new Vector3(-d2 * 5.8f, -1.2f, -8.2f), new Vector3(0f, 38f, 0f), new Vector3(1.85f, 2.35f, 1.45f));
            PlaceBasalt(pfRockFace ?? pfBoulder, "UW_S1_CavernCrag_BackC", f2 + new Vector3( d2 * 0.6f, -1.0f, -9.2f), new Vector3(0f, -12f, 0f), new Vector3(1.95f, 2.40f, 1.45f));
            PlaceBasalt(pfRockFace ?? pfBoulder, "UW_S1_CavernCrag_BackR", f2 + new Vector3(-d2 * 8.2f,  0.2f, -3.2f), new Vector3(0f, 82f, 0f), new Vector3(1.75f, 2.25f, 1.45f));
            if (pfCavernRib)
            {
                PlaceBasalt(pfCavernRib, "UW_S1_CavernRib_L", f2 + new Vector3(-d2 * 7.8f, -4.5f, -9.8f), new Vector3(0f,  25f, 0f), new Vector3(0.95f, 1.05f, 0.95f));
                PlaceBasalt(pfCavernRib, "UW_S1_CavernRib_C", f2 + new Vector3( d2 * 2.8f, -4.5f, -10.8f), new Vector3(0f, -18f, 0f), new Vector3(1.05f, 1.12f, 1.00f));
                PlaceBasalt(pfCavernRib, "UW_S1_CavernRib_R", f2 + new Vector3(-d2 * 9.8f, -4.0f, -1.4f), new Vector3(0f,  78f, 0f), new Vector3(0.92f, 1.08f, 0.92f));
            }
            // V30 S1 Hero Dressing: strictly grounded ON solid S1 terrace slab inside the parapet wall (ZERO floating over abyss!)
            PlaceSpiderLilies("UW_S1_SpiderLily_Curb1", f2 + new Vector3(-d2 * 0.45f, 0.5f, -3.10f), 25f, 0.72f, true);
            PlaceSpiderLilies("UW_S1_SpiderLily_Curb2", f2 + new Vector3( d2 * 1.25f, 0.5f, -3.05f), -65f, 0.70f, true);
            PlaceBrazier("UW_S1_NetherBrazier_Side",    f2 + new Vector3( d2 * 1.95f, 0.5f, -2.95f), 32f, 0.58f, true, 64f);
            PlaceProp(pfGhostTree, "UW_S1_CavernGhostTree", f2 + new Vector3(-d2 * 0.2f, -2.2f, -9.2f), new Vector3(0f, 138f, 0f), Vector3.one * 1.05f, matGhostBark, false);
            PlaceBasalt(pfStalactite, "UW_S1_StalactiteVault_L", f2 + new Vector3(-d2 * 3.8f, 8.8f, -6.4f), new Vector3(0f, 35f, 0f), new Vector3(1.15f, 1.05f, 1.15f));
            PlaceBasalt(pfStalactite, "UW_S1_StalactiteVault_R", f2 + new Vector3( d2 * 1.2f, 9.2f, -6.8f), new Vector3(0f, -72f, 0f), new Vector3(1.15f, 1.05f, 1.15f));

            // 3. S3 Ice Mirror Abyss (PM_03): Basalt cavern ribs + Chiseled dais + GLACIAL ICE STALACTITES + Ice Crystal Clusters + Frost-Edge Crimson Spider Lilies!
            var f11 = Foot(11); int d11 = Dir(11);
            PlaceBasalt(pfCliffA, "UW_S3_CavernCrag_L", f11 + new Vector3(-d11 * 9.2f, -3.5f, -7.8f), new Vector3(0f, 48f, 0f), new Vector3(0.95f, 1.35f, 0.95f));
            PlaceBasalt(pfCliffB, "UW_S3_CavernCrag_R", f11 + new Vector3(-d11 * 10.2f, -2.5f, 1.6f), new Vector3(0f, -35f, 0f), new Vector3(0.95f, 1.30f, 0.90f));
            if (pfCavernRib)
            {
                PlaceBasalt(pfCavernRib, "UW_S3_CavernRib_BackL", f11 + new Vector3(-d11 * 7.4f, -4.2f, -8.2f), new Vector3(0f,  42f, 0f), new Vector3(0.92f, 1.05f, 0.92f));
                PlaceBasalt(pfCavernRib, "UW_S3_CavernRib_BackC", f11 + new Vector3(-d11 * 2.4f, -4.2f, -9.8f), new Vector3(0f, -15f, 0f), new Vector3(1.02f, 1.10f, 0.95f));
                PlaceBasalt(pfCavernRib, "UW_S3_CavernRib_BackR", f11 + new Vector3(-d11 * 8.4f, -4.0f,  1.8f), new Vector3(0f, -52f, 0f), new Vector3(0.92f, 1.05f, 0.92f));
            }
            // V30 Real Photographic Melt-Freeze Icicle Curtains overhead + rugged Poly Haven dark wet basalt crags behind the dais (zero smooth white domes or fake RPG quartz crystals!)
            PlaceGlacialVault("UW_S3_GlacialStalactite_L", f11 + new Vector3(-d11 * 4.9f, 7.0f, -5.4f), new Vector3(0f, 22f, 0f), new Vector3(1.06f, 1.12f, 1.06f));
            PlaceGlacialVault("UW_S3_GlacialStalactite_R", f11 + new Vector3(-d11 * 4.6f, 7.2f,  0.5f), new Vector3(0f, -82f, 0f), new Vector3(1.04f, 1.12f, 1.04f));
            if (pfBoulder)
            {
                PlaceBasalt(pfBoulder, "UW_S3_WetFrostCrag_BackL", f11 + new Vector3(-d11 * 4.6f, 0.35f, -5.1f), new Vector3(12f, 38f, -8f), new Vector3(1.05f, 0.95f, 1.00f));
                PlaceBasalt(pfBoulder, "UW_S3_WetFrostCrag_BackR", f11 + new Vector3(-d11 * 4.4f, 0.30f,  0.6f), new Vector3(-8f, -46f, 10f), new Vector3(0.95f, 0.88f, 0.92f));
            }
            PlaceSpiderLilies("UW_S3_SpiderLily_FrostL", f11 + new Vector3(-d11 * 1.15f, 0.5f, -4.45f), 42f, 0.96f, true);
            PlaceSpiderLilies("UW_S3_SpiderLily_FrostR", f11 + new Vector3(-d11 * 1.05f, 0.5f, -0.45f), -110f, 0.92f, true);

            if (pfCarvedDais)
            {
                foreach (var rgo in scene.GetRootGameObjects())
                {
                    if (!rgo.activeInHierarchy) continue;
                    foreach (var t in rgo.GetComponentsInChildren<Transform>(true))
                    {
                        if (!t) continue;
                        if (t.name.Contains("UH10") && Vector3.Distance(t.position, f11) < 10f)
                        {
                            var dais = new GameObject("UW_S3_KarmaMirror_ChiseledDais");
                            dais.transform.SetParent(dressRoot, false);
                            dais.transform.position = new Vector3(t.position.x, f11.y - 0.04f, t.position.z);
                            dais.transform.rotation = t.rotation;
                            dais.transform.localScale = new Vector3(1.08f, 0.98f, 1.08f);
                            PrefabUtility.InstantiatePrefab(pfCarvedDais, dais.transform);
                            foreach (var c in dais.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                            foreach (var r in dais.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = basaltMat; r.shadowCastingMode = ShadowCastingMode.Off; }
                        }
                        else if (t.name.Contains("UH18") && Vector3.Distance(t.position, f11) < 10f)
                        {
                            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                if (r.bounds.size.y < 0.06f && (r.bounds.size.x > 1.6f || r.bounds.size.z > 1.6f))
                                    r.enabled = false;
                            }
                        }
                    }
                }
            }

            // 4. S4 Ghost Gate (PM_04): Massive basalt support piers + Monumental Bronze Nether Braziers + Soul-Chain Banner Pillars + Crimson Spider Lilies + Gnarled Ghost Tree + Hanging Stalactite Skylight Frame!
            var f16 = Foot(16); int d16 = Dir(16);
            int supportedSlabs = 0;
            foreach (var rgo in scene.GetRootGameObjects())
            {
                if (!rgo.activeInHierarchy) continue;
                foreach (var t in rgo.GetComponentsInChildren<Transform>(true))
                {
                    if (!t || (t.name != "折返石台17" && t.name != "还阳石廊" && t.name != "折返石台16")) continue;
                    var col = t.GetComponent<BoxCollider>();
                    if (!col) continue;
                    Bounds b = col.bounds;
                    if (t.name == "折返石台17" || t.name == "还阳石廊")
                    {
                        float underY = b.min.y - 0.18f;
                        AlignBasaltTopBelow(PlaceBasalt(pfBoulder, $"UW_S4_WalkSupportBldA_{supportedSlabs}", new Vector3(b.center.x - 1.8f, underY, b.center.z - 0.8f), new Vector3(6f, 24f, -4f), new Vector3(2.35f, 1.75f, 2.35f)), underY);
                        AlignBasaltTopBelow(PlaceBasalt(pfBoulder, $"UW_S4_WalkSupportBldB_{supportedSlabs}", new Vector3(b.center.x + 2.4f, underY, b.center.z + 1.0f), new Vector3(-5f, 132f, 5f), new Vector3(2.45f, 1.80f, 2.25f)), underY);
                        AlignBasaltTopBelow(PlaceBasalt(pfCliffA,  $"UW_S4_WalkSupportCliff_{supportedSlabs}", new Vector3(b.center.x, underY, b.center.z), new Vector3(0f, 45f + supportedSlabs * 50f, 0f), new Vector3(1.12f, 1.15f, 1.12f)), underY - 0.10f);
                        supportedSlabs++;
                    }
                }
            }
            Vector3 s4UpperSpan = new Vector3(f16.x + d16 * 1.5f, f16.y + 3.4f, f16.z + 5.8f);
            AlignBasaltTopBelow(PlaceBasalt(pfBoulder, "UW_S4_UpperLeftSpanPier_1", s4UpperSpan + new Vector3(-2.6f, -1.55f, 0.2f), new Vector3(4f, 42f, -6f), new Vector3(2.45f, 1.95f, 2.25f)), s4UpperSpan.y - 0.45f);
            AlignBasaltTopBelow(PlaceBasalt(pfBoulder, "UW_S4_UpperLeftSpanPier_2", s4UpperSpan + new Vector3(-6.2f, -1.65f, 1.2f), new Vector3(-6f, 118f, 5f), new Vector3(2.55f, 2.05f, 2.35f)), s4UpperSpan.y - 0.45f);
            AlignBasaltTopBelow(PlaceBasalt(pfCliffB,  "UW_S4_UpperLeftAbyssMassif", s4UpperSpan + new Vector3(-4.2f, -9.2f, 1.4f), new Vector3(0f, 28f, 0f), new Vector3(1.25f, 1.35f, 1.15f)), s4UpperSpan.y - 0.65f);
            PlaceBasalt(pfCliffA, "UW_S4_GhostGateBackdrop_L", f16 + new Vector3(d16 * 15.5f, -4.5f,  9.5f), new Vector3(0f, -65f, 0f), new Vector3(1.18f, 1.55f, 1.10f));
            PlaceBasalt(pfCliffB, "UW_S4_GhostGateBackdrop_R", f16 + new Vector3(d16 * 13.5f, -4.0f, -7.5f), new Vector3(0f, -125f, 0f), new Vector3(1.20f, 1.60f, 1.12f));
            if (pfCavernRib)
            {
                PlaceBasalt(pfCavernRib, "UW_S4_CavernRib_BackL", f16 + new Vector3(d16 * 14.5f, -5.5f, 11.2f), new Vector3(0f, -72f, 0f), new Vector3(1.08f, 1.22f, 1.08f));
                PlaceBasalt(pfCavernRib, "UW_S4_CavernRib_BackR", f16 + new Vector3(d16 * 13.2f, -5.2f, -7.2f), new Vector3(0f, -118f, 0f), new Vector3(1.08f, 1.22f, 1.08f));
            }
            // V30 S4 Ghost Gate Dramatic Mythic Dressing (cleanly clear of PM_04 camera & Ghost Gate archway!)
            PlaceBrazier("UW_S4_GhostGateBrazier_L", f16 + new Vector3(d16 * 0.55f, 0.5f,  2.35f), 20f, 0.68f, true, 88f);
            PlaceBrazier("UW_S4_GhostGateBrazier_R", f16 + new Vector3(d16 * 0.55f, 0.5f, -4.35f), -20f, 0.68f, true, 88f);
            PlaceSoulBanner("UW_S4_SoulBanner_UpperL", f16 + new Vector3(d16 * 5.2f, 0.5f,  2.85f), -125f, 0.88f, true);
            PlaceSoulBanner("UW_S4_SoulBanner_FarR",   f16 + new Vector3(d16 * 5.2f, 0.5f, -4.25f),  115f, 0.88f, true);
            PlaceSpiderLilies("UW_S4_SpiderLily_StairEdge", f16 + new Vector3(-d16 * 0.65f, 0.5f, 2.55f), 32f, 0.78f, true);
            PlaceSpiderLilies("UW_S4_SpiderLily_GateL",     f16 + new Vector3( d16 * 1.65f, 0.5f, 2.45f), 145f, 0.76f, true);
            PlaceSpiderLilies("UW_S4_SpiderLily_GateR",     f16 + new Vector3(-d16 * 0.35f, 0.5f, -3.55f), -55f, 0.78f, true);
            PlaceProp(pfGhostTree, "UW_S4_AbyssGhostTree_L", f16 + new Vector3(d16 * 7.8f, -1.6f, 6.2f), new Vector3(0f, -125f, 0f), Vector3.one * 1.20f, matGhostBark, false);
            PlaceBasalt(pfStalactite, "UW_S4_SkylightStalactite_L", f16 + new Vector3(d16 * 2.5f, 12.2f,  6.5f), new Vector3(0f, 45f, 0f), new Vector3(1.35f, 1.25f, 1.35f));
            PlaceBasalt(pfStalactite, "UW_S4_SkylightStalactite_R", f16 + new Vector3(d16 * 4.2f, 12.5f, -5.8f), new Vector3(0f, -65f, 0f), new Vector3(1.35f, 1.25f, 1.35f));

            Debug.Log($"[UW_URP] V30 3A Underworld Overhaul dressed cleanly (CleanedS1Shards={cleanedShards}, SupportedUpperSlabs={supportedSlabs}).");
        }

        static void SetupUnderworldURPVolume(Transform parent)
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null)
                AssetDatabase.DeleteAsset(ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.34f);
            bloom.scatter.Override(0.70f);
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(6.0f);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.45f);
            ca.contrast.Override(14f);
            ca.saturation.Override(10f);

            var lgg = profile.Add<LiftGammaGain>(true);
            // V25 3A Filmic Underworld shadows: deep atmospheric darkness with readable stone/chain/ice detail (ZERO crushed ink-black!)
            lgg.lift.Override(new Vector4(0.995f, 1.005f, 1.02f, 0.012f));
            lgg.gamma.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.014f));
            lgg.gain.Override(new Vector4(1.01f, 1.00f, 0.99f, 0.020f));

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.52f);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.02f);
            grain.response.Override(0.80f);

            // V25 FIX: Serialize every VolumeComponent sub-asset cleanly to disk (fixes 525B empty {fileID: 0} PostProfile bug!)
            SetupNineHeavenURP_V9.PersistVolumeProfileSubAssets(profile);

            var go = new GameObject("Underworld_URP_GlobalVolume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 20f;
            vol.sharedProfile = profile;
        }

        static void RenderUnderworld5Zones(UnityEngine.SceneManagement.Scene scene, string absOut)
        {
            var camGO = new GameObject("UW_URP_QACam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 320f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true;
            uacd.requiresDepthOption = CameraOverrideOption.On;
            uacd.requiresColorOption = CameraOverrideOption.On;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            uacd.antialiasingQuality = AntialiasingQuality.High;
            uacd.renderShadows = true;
            uacd.dithering = true;

            cam.allowMSAA = true;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            // Ensure alpine mist stays suppressed during all captures
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;

            // Zone 0: Wheel Hall & Naihe Bridge
            var hall = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
            if (hall)
            {
                SetFog(cam, new Color(0.032f, 0.040f, 0.052f), 0.019f);
                cam.fieldOfView = 42f;
                Shot(cam, rt, hall.transform.TransformPoint(new Vector3(30f, 6.0f, 0.5f)),
                     hall.transform.TransformPoint(new Vector3(0f, 5.0f, 0f)), Path.Combine(absOut, "UW_01_WheelHall_Bridge.png"));
            }

            // Zone 1: S1 Dark Lantern Stairs + Life-and-Death Book Scroll Altar (EXACT 区域 1 concept framing!)
            cam.fieldOfView = 58f;
            SetFog(cam, new Color(0.036f, 0.048f, 0.064f), 0.016f);
            Shot(cam, rt, Foot(2) + new Vector3(Dir(2) * 3.4f, 2.20f, 0.65f),
                 Foot(2) + new Vector3(-Dir(2) * 2.2f, 1.90f, -3.10f), Path.Combine(absOut, "UW_02_S1_LanternStairs.png"));

            // Zone 2: S2 Molten Cliff & Golden Taotie Winch
            cam.fieldOfView = 62f;
            SetFog(cam, new Color(0.068f, 0.030f, 0.022f), 0.016f);
            Shot(cam, rt, Foot(6) + new Vector3(-Dir(6) * 4.5f, 2.15f, 2.2f),
                 Foot(6) + new Vector3(Dir(6) * 8f, 3.2f, -2.2f), Path.Combine(absOut, "UW_03_S2_MoltenCliff.png"));
            Shot(cam, rt, Foot(6) + new Vector3(Dir(6) * 0.2f, 2.05f, -0.2f),
                 Foot(6) + new Vector3(Dir(6) * 2.70f, 1.55f, -3.30f), Path.Combine(absOut, "UW_06_S2_WinchCloseup.png"));

            // Zone 3: S3 Obsidian Karma Mirror + Flanking Dark Glacial Ice Curtains (EXACT 区域 3 concept framing!)
            cam.fieldOfView = 56f;
            var fm3c = Foot(11); int dm3c = Dir(11);
            SetFog(cam, new Color(0.028f, 0.056f, 0.080f), 0.015f);
            Shot(cam, rt, fm3c + new Vector3(dm3c * 3.4f, 2.25f, -1.55f),
                 fm3c + new Vector3(-dm3c * 2.55f, 2.35f, -2.50f), Path.Combine(absOut, "UW_04_S3_IceMirrorAbyss.png"));

            // Zone 4: S4 Ghost Gate Skylight & Centered Archway (EXACT 区域 4 concept framing!)
            cam.fieldOfView = 58f;
            SetFog(cam, new Color(0.062f, 0.068f, 0.078f), 0.012f);
            Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 4.4f, 2.45f, 3.2f),
                 Foot(16) + new Vector3(Dir(16) * 7f, 3.1f, -1.4f), Path.Combine(absOut, "UW_05_S4_GhostGateSkylight.png"));
            Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 4.4f, 2.15f, 2.3f),
                 Foot(16) + new Vector3(-0.3f, 2.75f, -0.3f), Path.Combine(absOut, "UW_07_S4_GhostGateArch.png"));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGO);
        }

        static void SetFog(Camera cam, Color c, float density)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = c;
            RenderSettings.fogDensity = density;
            cam.backgroundColor = c;
        }

        static void Shot(Camera cam, RenderTexture rt, Vector3 eye, Vector3 at, string outPath)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(at);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[UW_URP] Rendered " + Path.GetFileName(outPath));
        }

        static string SanitizeFileName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' || (c >= 0x4E00 && c <= 0x9FFF) ? c : '_');
            string r = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(r) ? "Mat" : (r.Length > 48 ? r.Substring(0, 48) : r);
        }
    }
}
