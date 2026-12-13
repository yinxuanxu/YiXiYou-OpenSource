using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildStandaloneGame
{
    static readonly string[] RequiredRuntimeShaders =
    {
        "Zaomeng/TitleLiveBackdrop",
        "Zaomeng/InkCloudTransition",
        "Zaomeng/SoftSmokeParticle",
        "Zaomeng/SoftAdditiveParticle",
        "Zaomeng/RealmSkyBlend",
        "Hidden/YiXiYou/CinematicGrading",
        "Legacy Shaders/Particles/Alpha Blended",
        "Legacy Shaders/Particles/Additive",
        "Sprites/Default",
        "Standard"
    };

    [MenuItem("Zaomeng/Build Windows Game (.exe)")]
    public static void BuildFromMenu()
    {
        string outExe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "YiXiYou", "YiXiYou.exe"));
        BuildTo(outExe);
    }

    public static void RunBatch()
    {
        string outDir = Path.Combine(Path.GetTempPath(), "YiXiYouBuild");
        string outExe = Path.Combine(outDir, "YiXiYou.exe");
        bool ok = BuildTo(outExe);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool BuildTo(string exePath)
    {
        EnsureAlwaysIncludedShaders();

        PlayerSettings.productName = "YiXiYou";
        PlayerSettings.companyName = "Zaomeng";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        string dir = Path.GetDirectoryName(exePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Game/Scenes/Underworld_Travel.unity" },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log("[BuildGame] Building Windows64 standalone player -> " + exePath);
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        Debug.Log($"[BuildGame] Result={summary.result} Errors={summary.totalErrors} Warnings={summary.totalWarnings} Size={summary.totalSize / (1024f * 1024f):F1}MB Time={summary.totalTime.TotalSeconds:F1}s");
        return summary.result == BuildResult.Succeeded;
    }

    static void EnsureAlwaysIncludedShaders()
    {
        var gsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gsAsset == null) return;

        var so = new SerializedObject(gsAsset);
        var prop = so.FindProperty("m_AlwaysIncludedShaders");
        if (prop == null || !prop.isArray) return;

        int added = 0;
        foreach (string shName in RequiredRuntimeShaders)
        {
            var sh = Shader.Find(shName);
            if (sh == null)
            {
                Debug.LogWarning("[BuildGame] Runtime shader not found: " + shName);
                continue;
            }
            bool exists = false;
            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                int idx = prop.arraySize;
                prop.InsertArrayElementAtIndex(idx);
                prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                added++;
            }
        }
        if (added > 0)
        {
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildGame] Added {added} runtime shaders to AlwaysIncludedShaders.");
        }
    }
}
