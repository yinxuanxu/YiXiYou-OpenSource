using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using Zaomeng.EditorTools;

public static class BuildStandalone
{
    public static void Run()
    {
        string[] scenes = { "Assets/_Game/Scenes/Underworld_Travel.unity" };
        string outDir = "./Builds/TravelPlayer";
        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir + "/TravelPlayer.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[Build] result={report.summary.result} errors={report.summary.totalErrors}");
        EditorApplication.Exit(report.summary.totalErrors == 0 ? 0 : 1);
    }
}
