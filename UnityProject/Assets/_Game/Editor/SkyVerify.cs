using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Reflection;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 九重天背景自检：不进 Play，直接驱动 RealmSky 组件逐重渲染，
    /// 输出纯天空 / 带场景两组截图 + 日志，用于确认贴图、shader、切换逻辑是否正常。
    /// </summary>
    public static class SkyVerify
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string OutDir = "./_concept/sky";
        const int W = 640, H = 360;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Directory.CreateDirectory(OutDir);

            var sh = Shader.Find("Zaomeng/RealmSkyBlend");
            Debug.Log("[SkyVerify] Shader.Find = " + (sh != null ? sh.name : "NULL"));

            int loaded = 0;
            for (int i = 0; i < RealmSky.Names.Length; i++)
            {
                var t = Resources.Load<Texture2D>("Sky/" + RealmSky.Names[i]);
                if (t != null) loaded++;
                Debug.Log("[SkyVerify] tex " + (i + 1) + " " + RealmSky.Names[i] + " = " +
                          (t != null ? t.width + "x" + t.height : "NULL"));
            }
            Debug.Log("[SkyVerify] 贴图加载 " + loaded + "/" + RealmSky.Names.Length);

            var sky = Object.FindObjectOfType<RealmSky>();
            Debug.Log("[SkyVerify] RealmSky 组件 = " + (sky != null ? "OK" : "NULL"));
            if (sky == null || sh == null) { Debug.LogError("[SkyVerify] 缺少组件或 shader，终止"); return; }

            var apply = typeof(RealmSky).GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic);
            if (apply == null) { Debug.LogError("[SkyVerify] 找不到 Apply 方法"); return; }

            var cam = Camera.main;
            if (cam == null)
                foreach (var c in Object.FindObjectsOfType<Camera>()) { cam = c; break; }
            if (cam == null) { Debug.LogError("[SkyVerify] 找不到相机"); return; }

            // 备份
            int oldMask = cam.cullingMask;
            var oldTarget = cam.targetTexture;
            var oldFlags = cam.clearFlags;
            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            var oldSky = RenderSettings.skybox;
            int oldPreview = sky.previewTier;

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
            var prevActive = RenderTexture.active;

            Debug.Log("[SkyVerify] z → 重数换算表（每重 " + LevelLayout.TierLength.ToString("F1") +
                      "m，天阶终点 z=" + LevelLayout.StairEndZ.ToString("F1") + "）");
            for (int step = 0; step <= 9; step++)
            {
                float z = LevelLayout.MeshStartZ + step * LevelLayout.TierLength;
                float t = LevelLayout.TierProgress(z);
                int a = Mathf.Clamp(Mathf.FloorToInt(t), 0, 8);
                int b = Mathf.Min(a + 1, 8);
                float frac = t - a;
                float zone = Mathf.Clamp(sky.blendZone, 0.05f, 0.5f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - (1f - zone)) / zone));
                Debug.Log("[SkyVerify]   z=" + z.ToString("F1") + "  第" + (a + 1) + "重  图" + (a + 1) + "→" + (b + 1) + "  k=" + k.ToString("F2"));
            }

            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;

            // ---- 第一组：纯天空（不画任何几何体）----
            cam.cullingMask = 0;
            cam.transform.position = new Vector3(0f, 8f, 0f);
            cam.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
            for (int i = 0; i < 9; i++) Capture(i, "verify_", sky, apply, cam, rt, shot);

            // ---- 第二组：带关卡几何（相机原始位姿）----
            cam.cullingMask = oldMask;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            for (int i = 0; i < 9; i++) Capture(i, "scene_", sky, apply, cam, rt, shot);

            // 还原
            RenderTexture.active = prevActive;
            cam.targetTexture = oldTarget;
            cam.cullingMask = oldMask;
            cam.clearFlags = oldFlags;
            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            sky.previewTier = oldPreview;
            RenderSettings.skybox = oldSky;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(shot);

            Debug.Log("[SkyVerify] 完成，输出目录 " + OutDir);
        }

        static void Capture(int tier, string prefix, RealmSky sky, MethodInfo apply,
                            Camera cam, RenderTexture rt, Texture2D shot)
        {
            sky.previewTier = tier;
            apply.Invoke(sky, null);

            var m = RenderSettings.skybox;
            var ta = m != null ? m.GetTexture("_TexA") : null;
            var tb = m != null ? m.GetTexture("_TexB") : null;
            float blend = m != null ? m.GetFloat("_Blend") : -1f;
            Debug.Log("[SkyVerify] " + prefix + (tier + 1).ToString("00") +
                      " 第" + sky.CurrentTier + "重  A=" + (ta != null ? ta.name : "NULL") +
                      "  B=" + (tb != null ? tb.name : "NULL") + "  blend=" + blend.ToString("F2"));

            cam.Render();
            RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            shot.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, prefix + (tier + 1).ToString("00") + ".png"), shot.EncodeToPNG());
        }
    }
}
