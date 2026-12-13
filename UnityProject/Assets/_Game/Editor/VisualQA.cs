using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

namespace Zaomeng.EditorTools
{
    /// <summary>A 阶段视觉核验：天门正面、九重地标、天空接缝四方向。</summary>
    public static class VisualQA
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
            if (cam == null) { Debug.LogError("[QA] 无相机"); return; }

            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            int oldMask = cam.cullingMask;
            var oldTarget = cam.targetTexture;

            float rad = LevelLayout.SlopeDeg * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad), cos = Mathf.Cos(rad);

            for (int i = 0; i < LevelLayout.TierCount; i++)
            {
                float z0 = LevelLayout.TierStart(i);

                // 天门：沿坡面后退 24m，正面朝玩家
                float gz = z0 + 5f;
                float gy = LevelLayout.Y(gz);
                // 相机高度按「相机所在位置」的坡面算，否则第 1 重（平台段）会钻到地下
                float cz = gz - 24f * cos;
                float camY = Mathf.Max(LevelLayout.Y(cz), gy - 24f * sin) + 6.5f;
                Shot(cam,
                     new Vector3(0f, camY, cz),
                     new Vector3(0f, gy + 6.5f, gz),
                     "qa_gate_" + (i + 1).ToString("00") + ".png", ~0);

                // 玩家真实视角：站在门前 8 米、眼睛高度 1.7 米，抬头看门
                float nz = gz - 8f;
                Shot(cam,
                     new Vector3(0f, LevelLayout.Y(nz) + 1.7f, nz),
                     new Vector3(0f, gy + 4.8f, gz),
                     "qa_gate_near_" + (i + 1).ToString("00") + ".png", ~0);

                // 地标：从路中央侧看
                float side = (i % 2 == 0) ? -1f : 1f;
                float lz = z0 + 26f;
                float lx = side * 9.5f;
                float ly = LevelLayout.Y(lz);
                Shot(cam,
                     new Vector3(0f, LevelLayout.Y(lz - 20f) + 6f, lz - 20f),
                     new Vector3(lx, ly + 6.5f, lz),
                     "qa_landmark_" + (i + 1).ToString("00") + ".png", ~0);
            }

            // 天空接缝：只画天空盒，四个方位各一张
            cam.transform.position = new Vector3(0f, 60f, 0f);
            int[] yaws = { 0, 90, 180, 270 };
            foreach (int yaw in yaws)
            {
                cam.transform.rotation = Quaternion.Euler(18f, yaw, 0f);
                Shot(cam, cam.transform.position,
                     cam.transform.position + cam.transform.forward * 10f,
                     "qa_sky_" + yaw.ToString("000") + ".png", 0, false);
            }

            cam.targetTexture = oldTarget;
            cam.cullingMask = oldMask;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            Debug.Log("[QA] 完成，输出 " + OutDir);
        }

        static void Shot(Camera cam, Vector3 pos, Vector3 look, string file, int mask, bool aim = true)
        {
            if (aim)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(look);
            }
            cam.cullingMask = mask;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 1500f;

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());

            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
