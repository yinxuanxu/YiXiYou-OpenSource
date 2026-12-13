using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Player;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 《忆西游》第四夜终极全游六线合龙 · Windows 64位满血三幕 Release 独立包 (.exe) 构建器
    /// 输出路径：Builds/YiXiYou_V4_Full/YiXiYou.exe（严禁触碰 BuildStandaloneGame.cs 与 Builds/忆西游_v2！）
    /// </summary>
    public static class BuildYiXiYouV4FullStandalone
    {
        public const string Scene0_Act1Underworld = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        public const string Scene1_Act2NineHeavenT1T2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        public const string Scene2_Act3NineHeavenT3T9 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string ReportDir = @".\_experiments\colab\antigravity\v25_overnight_3a\v32_build";

        // Strictly EXCLUDE "Standard", "Universal Render Pipeline/Lit", and ANY PBR shader with transitive
        // FallBack "Universal Render Pipeline/Lit" from AlwaysIncludedShaders (prevents 18,874,368-variant explosion!).
        // All 3D scene PBR, WukongV4, and NineHeavenV4 character shaders are ALREADY directly referenced by
        // serialized Materials inside our 3 URP build scenes & Resources/ prefabs, so Unity strips & bundles
        // ONLY their exact used variants cleanly in seconds!
        static readonly string[] ForbiddenHeavyAlwaysInclude =
        {
            "Standard",
            "Standard (Specular setup)",
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Complex Lit",
            "Zaomeng/WukongV4/SkinArmor_URP",
            "Zaomeng/WukongV4/BlackGoldFur_URP",
            "Zaomeng/WukongV4/LiveEye_URP",
            "Zaomeng/WukongV4/HairCards_URP",
            "Zaomeng/WukongV4/TatteredCape_URP",
            "Zaomeng/NineHeaven/CharAAA_URP",
            "Zaomeng/NineHeaven/CharClothWind_URP",
            "Zaomeng/NineHeaven/HairCardsAAA_URP",
            "Zaomeng/NineHeaven/RealistPBR_URP",
            "Zaomeng/NineHeaven/GlacialIce_URP",
            "Zaomeng/NineHeaven/LivingFoliage_URP"
        };

        // Strictly zero-fallback runtime-only Shader.Find() shaders (guaranteed zero transitive URP/Lit variants!)
        static readonly string[] RequiredCustomRuntimeShaders =
        {
            // [Session B: UI3A URP 14 Shaders - 4]
            "Zaomeng/UI3A/KintsugiMindscape",
            "Zaomeng/UI3A/GoldFoilFlow",
            "Zaomeng/UI3A/InkWashDissolve",
            "Zaomeng/UI3A/FrostedPaperPanel",

            // [Session B: VFX3A URP 14 Shaders - 8]
            "Custom/VFX3A/RockSolidOverlay",
            "Custom/VFX3A/ScorchGroundRing",
            "Custom/VFX3A/HoudiniFluidFlipbook",
            "Custom/VFX3A/CalligraphySeal",
            "Custom/VFX3A/SculptedGourdPBR",
            "Zaomeng/VFX3A/DistortionShockwave",
            "Zaomeng/VFX3A/FlowDissolveMesh",
            "Zaomeng/VFX3A/FlipbookFluid",

            // [Session B & Main: Core Runtime Particle / Transition / Title / Atmosphere Shaders - 8]
            "Zaomeng/SoftAdditiveParticle",
            "Zaomeng/SoftSmokeParticle",
            "Zaomeng/SoftAdditiveBeam",
            "Zaomeng/InkCloudTransition",
            "Zaomeng/TitleLiveBackdrop",
            "Zaomeng/RealmSkyBlend",
            "Hidden/YiXiYou/CinematicGrading",
            "Hidden/Zaomeng/NineHeaven/URPAtmosphere",

            // [Zero-Fallback Scene Sky / Water / VFX Shaders - 14]
            "Zaomeng/NineHeaven/EyeAAA_URP",
            "Zaomeng/NineHeaven/GroundCrackAAA",
            "Zaomeng/NineHeaven/SlashAAA",
            "Zaomeng/NineHeaven/VfxParticleAAA",
            "Zaomeng/NineHeaven/BossEnergy3A_URP",
            "Zaomeng/NineHeaven/GodRay_URP",
            "Zaomeng/NineHeaven/WaterfallCascade_URP",
            "Zaomeng/NineHeaven/VolumetricCloudWisp_URP",
            "Zaomeng/NineHeaven/SoftCloudSea_URP",
            "Zaomeng/NineHeaven/PanoramaSky_URP",
            "Zaomeng/NineHeaven/BeaconFlame_URP",
            "Zaomeng/Underworld/HeavenShaft_URP",
            "Zaomeng/Underworld/KarmaMirror_URP",
            "Zaomeng/Underworld/NaiRiver_URP",
            "Zaomeng/Underworld/BossFlipbookFire_URP",
            "Zaomeng/WukongV4/InkGoldTrail_URP",
            "Zaomeng/WukongV4/ShockwaveCloudRing_URP",
            "Zaomeng/WukongV4/SoftParticle_URP",
            "Hidden/Zaomeng/NineHeaven/CinematicPostFX",

            // [Lightweight Built-in / URP Unlit Runtime Fallbacks - 3]
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Particles/Unlit",
            "Sprites/Default"
        };

        [MenuItem("Tools/忆西游/V32 Build YiXiYou V4 Full Standalone (.exe)")]
        public static void BuildFromMenu()
        {
            BuildFullReleaseExe(exitOnFinish: false);
        }

        public static void RunBatchBuild()
        {
            bool ok = BuildFullReleaseExe(exitOnFinish: true);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool BuildFullReleaseExe(bool exitOnFinish = false)
        {
            Directory.CreateDirectory(ReportDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== 《忆西游》第四夜满血三幕 Release Standalone (.exe) 构建报告 ===");
            sb.AppendLine($"StartTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // 1. Ensure URP 14 Pipeline Asset is active across GraphicsSettings & ALL QualitySettings levels!
                var urp = SetupNineHeavenURP_V9.EnsureURPPipelineActive();
                if (urp != null)
                {
                    urp.msaaSampleCount = 2;
                    var urpSo = new SerializedObject(urp);
                    var mainShadowProp = urpSo.FindProperty("m_MainLightShadowmapResolution");
                    if (mainShadowProp != null)
                    {
                        mainShadowProp.intValue = 2048;
                        urpSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    urp.renderScale = 1.0f;
                    urp.upscalingFilter = UpscalingFilterSelection.Auto;
                    EditorUtility.SetDirty(urp);
                    GraphicsSettings.defaultRenderPipeline = urp;
                    QualitySettings.renderPipeline = urp;
                    int qCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
                    int origQ = QualitySettings.GetQualityLevel();
                    for (int qi = 0; qi < qCount; qi++)
                    {
                        QualitySettings.SetQualityLevel(qi, false);
                        QualitySettings.renderPipeline = urp;
                    }
                    QualitySettings.SetQualityLevel(origQ, false);
                    sb.AppendLine($"[URP] Locked {urp.name} across GraphicsSettings & {qCount} Quality levels (MSAA={urp.msaaSampleCount}x, Scale={urp.renderScale:F2}, MainShadow={urp.mainLightShadowmapResolution}).");
                }

                // 2. Sync latest Session C Wukong V4 Hero across ALL 3 URP Acts (3/3!)
                InvokeEnableV4InAllThreeActs(sb);

                // 3. Prepare Scene 0 (Underworld_URP_Candidate): Restore MainMenu enabled (Cold Open -> Title -> Act 1),
                //    keep legacy UnderworldPreview disabled, ensure Phase 2 UnderworldOpeningEncounterDirector enabled!
                PrepareScene0ForRelease(sb);

                // 4. Verify all 3 URP scenes exist & have Wukong V4 wired cleanly (3/3!)
                string[] campaignScenes = { Scene0_Act1Underworld, Scene1_Act2NineHeavenT1T2, Scene2_Act3NineHeavenT3T9 };
                int v4Wired = 0;
                foreach (var scPath in campaignScenes)
                {
                    if (!File.Exists(Path.Combine(Application.dataPath, "../" + scPath)))
                        throw new FileNotFoundException("Missing campaign URP scene: " + scPath);
                    var sc = EditorSceneManager.OpenScene(scPath, OpenSceneMode.Single);
                    var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                    var swapper = player ? player.GetComponent<WukongV4PlayerVisualSwapper>() : null;
                    bool okV4 = swapper != null && swapper.useWukongV4Hero && (swapper.v4HeroPrefab != null || swapper.ActiveV4Instance != null);
                    if (okV4) v4Wired++;
                    sb.AppendLine($"[SCENE VERIFY] {Path.GetFileName(scPath),-36} | Player={(player ? "OK" : "MISSING")} | useV4={swapper?.useWukongV4Hero} | Prefab={(swapper?.v4HeroPrefab ? swapper.v4HeroPrefab.name : "null")} | Inst={(swapper?.ActiveV4Instance ? "OK" : "null")} -> {(okV4 ? "PASS" : "FAIL")}");
                }
                sb.AppendLine($"[V4 HERO PRE-BUILD GATE] {v4Wired}/3 Acts Wired -> {(v4Wired == 3 ? "PASS" : "FAIL")}");
                if (v4Wired != 3)
                    throw new InvalidOperationException($"Aborted build: Wukong V4 only wired in {v4Wired}/3 acts!");

                // 5. Sanitize AlwaysIncludedShaders (strip Standard/URP-Lit bloat + register all 47 custom runtime shaders!)
                SanitizeAndRegisterAlwaysIncludedShaders(sb);

                // 6. Configure PlayerSettings for Windows 64-bit Mono2x Release
                PlayerSettings.productName = "YiXiYou";
                PlayerSettings.companyName = "Zaomeng";
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.defaultIsNativeResolution = true;
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = false;
                PlayerSettings.usePlayerLog = true;
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                AssetDatabase.SaveAssets();

                // 7. Execute StandaloneWindows64 Release Build -> Builds/YiXiYou_V4_Full/YiXiYou.exe
                string outExe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "YiXiYou_V4_Full", "YiXiYou.exe"));
                string outDir = Path.GetDirectoryName(outExe);
                Directory.CreateDirectory(outDir);

                var opts = new BuildPlayerOptions
                {
                    scenes = campaignScenes,
                    locationPathName = outExe,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                sb.AppendLine($"\n[BUILD START] Target={opts.target} | Backend=Mono2x | Output={outExe}");
                BuildReport report = BuildPipeline.BuildPlayer(opts);
                BuildSummary summary = report.summary;

                sb.AppendLine($"[BUILD RESULT] Result={summary.result} | Errors={summary.totalErrors} | Warnings={summary.totalWarnings} | Size={summary.totalSize / (1024.0 * 1024.0):F1} MB | Time={summary.totalTime.TotalSeconds:F1}s");
                if (report.steps != null)
                {
                    foreach (var step in report.steps)
                        if (step.duration.TotalSeconds >= 1.0)
                            sb.AppendLine($"  Step: {step.name,-44} {step.duration.TotalSeconds,6:F1}s");
                }
                if (summary.result != BuildResult.Succeeded)
                {
                    foreach (var step in report.steps)
                        foreach (var msg in step.messages)
                            if (msg.type == LogType.Error || msg.type == LogType.Exception)
                                sb.AppendLine($"  [BUILD_ERR] {msg.content}");
                }

                // Verify StreamingAssets/Cinematics copied into YiXiYou_Data/StreamingAssets/Cinematics
                string saCine = Path.Combine(outDir, "YiXiYou_Data", "StreamingAssets", "Cinematics");
                int mp4Count = Directory.Exists(saCine) ? Directory.GetFiles(saCine, "*.mp4").Length : 0;
                sb.AppendLine($"[POST-BUILD VERIFY] ExeExists={File.Exists(outExe)} | StreamingAssets_MP4s={mp4Count}");

                string rptPath = Path.Combine(ReportDir, "v32_standalone_build_report.txt");
                File.WriteAllText(rptPath, sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());
                return summary.result == BuildResult.Succeeded;
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[FATAL BUILD EXCEPTION] {ex}");
                File.WriteAllText(Path.Combine(ReportDir, "v32_standalone_build_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.LogError(sb.ToString());
                return false;
            }
        }

        static void InvokeEnableV4InAllThreeActs(StringBuilder sb)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("Zaomeng.WukongV4Candidate.Editor.WukongV4CandidateImporterEditor");
                var mi = t?.GetMethod("EnableV4InAllThreeActs", BindingFlags.Public | BindingFlags.Static);
                if (mi != null)
                {
                    mi.Invoke(null, null);
                    sb.AppendLine("[V4 SYNC] Invoked WukongV4CandidateImporterEditor.EnableV4InAllThreeActs() OK.");
                    return;
                }
            }
            sb.AppendLine("[V4 SYNC WARN] WukongV4CandidateImporterEditor.EnableV4InAllThreeActs not found via reflection.");
        }

        static void PrepareScene0ForRelease(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(Scene0_Act1Underworld, OpenSceneMode.Single);
            bool menuRestored = false;
            bool previewDisabled = false;
            foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!mb) continue;
                string tn = mb.GetType().Name;
                if (tn == "MainMenu")
                {
                    mb.enabled = true;
                    EditorUtility.SetDirty(mb);
                    menuRestored = true;
                }
                else if (tn == "UnderworldPreview")
                {
                    mb.enabled = false;
                    EditorUtility.SetDirty(mb);
                    previewDisabled = true;
                }
            }

            var rig = GameObject.Find("Underworld_URP_AtmosphereRig");
            if (rig)
            {
                var openDir = rig.GetComponent<UnderworldOpeningEncounterDirector>() ?? rig.AddComponent<UnderworldOpeningEncounterDirector>();
                openDir.spawnEncountersOnStart = true;
                EditorUtility.SetDirty(openDir);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, Scene0_Act1Underworld);
            sb.AppendLine($"[SCENE 0 PREP] MainMenuRestored={menuRestored} | LegacyUnderworldPreviewDisabled={previewDisabled}");
        }

        static void SanitizeAndRegisterAlwaysIncludedShaders(StringBuilder sb)
        {
            var gsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gsAsset == null)
            {
                sb.AppendLine("[SHADERS WARN] GraphicsSettings.asset not found!");
                return;
            }

            var so = new SerializedObject(gsAsset);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null || !prop.isArray) return;

            // Step A: Strip forbidden heavy multi-variant shaders (Standard / URP Lit) + any null slots!
            int stripped = 0;
            for (int i = prop.arraySize - 1; i >= 0; i--)
            {
                var obj = prop.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (obj == null || ForbiddenHeavyAlwaysInclude.Contains(obj.name))
                {
                    if (obj != null) sb.AppendLine($"  [STRIP HEAVY SHADER] Removed '{obj.name}' from AlwaysIncludedShaders (prevents variant explosion!)");
                    prop.DeleteArrayElementAtIndex(i);
                    stripped++;
                }
            }

            // Step B: Add all required custom runtime shaders (deduped!)
            var existing = new HashSet<Shader>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                var sh = prop.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) existing.Add(sh);
            }

            int added = 0, missing = 0;
            foreach (string shName in RequiredCustomRuntimeShaders)
            {
                var sh = Shader.Find(shName);
                if (sh == null)
                {
                    sb.AppendLine($"  [SHADER MISSING] '{shName}'");
                    missing++;
                    continue;
                }
                if (existing.Add(sh))
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    added++;
                }
            }

            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            sb.AppendLine($"[ALWAYS INCLUDED SHADERS] Total={prop.arraySize} | Added={added} | StrippedHeavy={stripped} | Missing={missing}");
        }
    }
}
