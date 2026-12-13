using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Zaomeng.EditorTools
{
    public static class PlayCapture
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string OutPath = "./_concept/unity_travel.png";
        static int frames = 0;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.update += OnUpdate;
            EditorApplication.EnterPlaymode();
        }

        static void OnUpdate()
        {
            frames++;
            // 给物理与动画一些帧
            if (frames == 180)
            {
                // 模拟前进（按住 W 用脚本注入较难，这里只做相机静帧）
                ScreenCapture.CaptureScreenshot(OutPath);
                Debug.Log("[PlayCapture] captured");
            }
            if (frames >= 200)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(0);
            }
        }
    }
}
