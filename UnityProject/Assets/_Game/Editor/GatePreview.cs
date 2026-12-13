using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

namespace Zaomeng.EditorTools
{
    /// <summary>逐重拍天门的近距离预览，用于验收尺寸/朝向/是否悬空。</summary>
    public static class GatePreview
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string OutDir = "./_concept/sky";
        const int W = 640, H = 400;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();
            Directory.CreateDirectory(OutDir);

            var cam = Camera.main;
            if (cam == null) { Debug.LogError("[GatePreview] 无相机"); return; }

            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            var oldTarget = cam.targetTexture;
            int oldMask = cam.cullingMask;

            for (int i = 0; i < LevelLayout.TierCount; i++)
            {
                float gz = LevelLayout.TierStart(i) + 5f;
                float gy = LevelLayout.Y(gz);

                // 必须沿坡面法线方向后退，否则相机落在坡下，画面全是台阶
                float rad = LevelLayout.SlopeDeg * Mathf.Deg2Rad;
                float back = 24f;
                cam.transform.position = new Vector3(
                    0f, gy + 5.0f - back * Mathf.Sin(rad), gz - back * Mathf.Cos(rad));
                cam.transform.LookAt(new Vector3(0f, gy + 4.5f, gz));
                cam.cullingMask = ~0;
                cam.clearFlags = CameraClearFlags.Skybox;

                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                shot.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, "gate_" + (i + 1).ToString("00") + ".png"),
                                   shot.EncodeToPNG());

                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(shot);

                var gate = GameObject.Find("TierGate_" + (i + 1) + "_" + LevelLayout.TierNames[i]);
                if (gate != null)
                {
                    var b = new Bounds(gate.transform.position, Vector3.zero);
                    foreach (var r in gate.GetComponentsInChildren<Renderer>())
                        b.Encapsulate(r.bounds);
                    Debug.Log("[GatePreview] 第" + (i + 1) + "重 " + LevelLayout.TierNames[i] +
                              " pos=" + gate.transform.position.ToString("F1") +
                              " 尺寸=(" + b.size.x.ToString("F1") + "," + b.size.y.ToString("F1") +
                              "," + b.size.z.ToString("F1") + ")" +
                              " 底y=" + b.min.y.ToString("F2") + " 地面y=" + gy.ToString("F2"));
                }
                else Debug.LogWarning("[GatePreview] 第" + (i + 1) + "重 找不到天门对象");
            }

            cam.targetTexture = oldTarget;
            cam.cullingMask = oldMask;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            Debug.Log("[GatePreview] 完成");
        }
    }
}
