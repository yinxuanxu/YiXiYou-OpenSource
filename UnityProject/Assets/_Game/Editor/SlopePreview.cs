using UnityEngine;
using UnityEditor;
using System.IO;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 坡度对比：依次用 13/20/25/30° 重建同一条天阶，各拍一张纯侧视图。
    /// 注意：BuildTravelScene.Build 会 NewScene + Refresh，跨轮复用 RenderTexture/Texture2D
    /// 会失效，所以每轮都新建、用完即销毁。跑完必须再跑一次 BuildAndQuit 恢复正式场景。
    /// </summary>
    public static class SlopePreview
    {
        const string OutDir = "./_concept/sky";
        static readonly float[] Angles = { 13f, 20f, 25f, 30f };
        const int W = 960, H = 540;

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);

            foreach (float a in Angles)
            {
                LevelLayout.TargetSlopeDeg = a;
                BuildTravelScene.Build(false);      // 按新坡度生成几何 / 碰撞 / 圆盘 / 相机

                // Build 里的 NewScene + AssetDatabase.Refresh 会让上一轮的临时资源失效，全部重建
                var sh = Shader.Find("Zaomeng/RealmSkyBlend");
                var bg = Resources.Load<Texture2D>("Sky/01-云海浮岛");
                var skyMat = new Material(sh);
                skyMat.SetTexture("_TexA", bg != null ? bg : Texture2D.whiteTexture);
                skyMat.SetTexture("_TexB", bg != null ? bg : Texture2D.whiteTexture);
                skyMat.SetFloat("_Blend", 0f);
                skyMat.SetFloat("_Exposure", 1f);
                RenderSettings.skybox = skyMat;
                RenderSettings.fog = false;         // 关雾，剪影更清楚

                var cam = Camera.main;
                if (cam == null) { Debug.LogError("[SlopePreview] 相机缺失 @" + a); continue; }

                float topY = LevelLayout.TopY;
                float mid = (LevelLayout.MeshStartZ + LevelLayout.StairEndZ) * 0.5f;
                // 纯侧视：画面里天阶斜率 = 真实坡度，方便横向比较
                cam.transform.position = new Vector3(440f, topY * 0.55f, mid);
                cam.transform.LookAt(new Vector3(0f, topY * 0.5f, mid));
                cam.cullingMask = ~0;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 1500f;

                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                shot.Apply();
                string file = Path.Combine(OutDir, "slope_" + a.ToString("00") + ".png");
                File.WriteAllBytes(file, shot.EncodeToPNG());

                Debug.Log("[SlopePreview] " + a.ToString("F0") + "°  顶部 y=" + topY.ToString("F1") +
                          "m  Y缩放=" + LevelLayout.MeshScaleY.ToString("F2") +
                          "x  台阶视觉高度 ×" + LevelLayout.MeshScaleY.ToString("F2") +
                          "  -> " + file);

                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(shot);
                Object.DestroyImmediate(skyMat);
            }

            Debug.Log("[SlopePreview] 完成（场景文件被临时覆盖，需再跑 BuildAndQuit 恢复）");
        }
    }
}
