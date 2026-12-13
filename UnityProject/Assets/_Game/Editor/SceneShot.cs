using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 离屏渲染截图：不需要打开编辑器 GUI，用 batchmode 直接出四张不同机位的画面。
    /// 菜单：Tools/造梦西游/④ 渲染场景预览图
    /// </summary>
    public static class SceneShot
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_TP.unity";
        const string OutDir = "Assets/_Game/Screenshots";
        const int W = 1280;
        const int H = 720;

        [MenuItem("Tools/造梦西游/④ 渲染场景预览图", false, 4)]
        public static void CaptureMenu()
        {
            Capture();
        }

        public static void CaptureFromCommandLine()
        {
            Capture();
            EditorApplication.Exit(0);
        }

        static void Capture()
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[截图] 场景不存在：" + ScenePath);
                return;
            }

            EditorSceneManager.OpenScene(ScenePath);
            GameObject player = GameObject.Find("Player");
            Camera cam = Object.FindObjectOfType<Camera>();

            if (cam == null)
            {
                Debug.LogError("[截图] 场景里没有相机");
                return;
            }

            Directory.CreateDirectory(OutDir);

            Vector3 p = player != null ? player.transform.position : new Vector3(0f, 0.2f, -12f);

            // 1. 越肩视角：肩后 4 米，略微俯视
            Shot(cam, "01_over_shoulder", p + new Vector3(0.9f, 2.1f, -4.2f), (p + new Vector3(0f, 1.2f, 6f)) - (p + new Vector3(0.9f, 2.1f, -4.2f)));

            // 2. 低机位仰视：压到膝盖高度抬头看，考验"压迫感"
            Shot(cam, "02_low_angle", p + new Vector3(-1.6f, 0.5f, -3.2f), (p + new Vector3(1.2f, 5.5f, 10f)) - (p + new Vector3(-1.6f, 0.5f, -3.2f)));

            // 3. 天兵对峙：站到天兵甲面前
            Vector3 enemy = new Vector3(-6f, 0.2f, -2f);
            Shot(cam, "03_encounter", enemy + new Vector3(2.4f, 2.2f, -4.4f), (enemy + new Vector3(0f, 1.1f, 0f)) - (enemy + new Vector3(2.4f, 2.2f, -4.4f)));

            // 4. 全景：高空俯瞰整条轴线
            Shot(cam, "04_overview", new Vector3(0f, 26f, -26f), (new Vector3(0f, 4f, 12f) - new Vector3(0f, 26f, -26f)));

            AssetDatabase.Refresh();
            Debug.Log("[截图] 完成，输出目录：" + OutDir);
        }

        static void Shot(Camera cam, string name, Vector3 pos, Vector3 forward)
        {
            cam.aspect = (float)W / H;
            cam.transform.position = pos;
            if (forward.sqrMagnitude > 0.0001f)
                cam.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            string path = OutDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);

            Debug.Log("[截图] " + path);
        }
    }
}
