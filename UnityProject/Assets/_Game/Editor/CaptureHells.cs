using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Linq;

/// <summary>十八狱 Phase 1 验收截图：四段 + 鬼门关/生死簿细节，玩家视角高度。</summary>
public static class CaptureHells
{
    const string OutDir = "./output/十八狱/Phase1";

    static Vector3 Foot(int i)
    {
        int dir = i % 2 == 0 ? 1 : -1;
        return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
    }
    static int Dir(int i) => i % 2 == 0 ? 1 : -1;

    [MenuItem("Tools/Capture Eighteen Hells")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Underworld_Travel.unity", OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var cam = new GameObject("HellCaptureCam").AddComponent<Camera>();
        var rt = new RenderTexture(1440, 810, 24);
        cam.targetTexture = rt;
        cam.nearClipPlane = .08f; cam.farClipPlane = 320f; cam.fieldOfView = 62f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.045f, .050f, .060f);

        // 段一 · 第 16 狱（i=2）：站在台前，沿行进方向看
        Shot(cam, rt, Foot(2) + new Vector3(-Dir(2) * 3.0f, 1.75f, .9f), Foot(2) + new Vector3(Dir(2) * 9f, 1.95f, -1.4f), "S1_段一_幽冥灯阶");
        // 段二 · 第 12 狱（i=6）：看裂谷与铁索桥
        Shot(cam, rt, Foot(6) + new Vector3(-Dir(6) * 4.5f, 1.80f, 1.6f), Foot(6) + new Vector3(Dir(6) * 8f, 3.4f, -2.2f), "S2_段二_熔火断崖");
        // 段三 · 第 7 狱（i=11）：孽镜台
        Shot(cam, rt, Foot(11) + new Vector3(-Dir(11) * 4.0f, 1.80f, 1.7f), Foot(11) + new Vector3(Dir(11) * 6f, 2.4f, -2.6f), "S3_段三_寒冰镜渊");
        // 段四 · 第 2 狱（i=16）：鬼门关
        // 站在第 3 狱（i=15）回望第 2 狱的鬼门关
        Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 4.2f, 2.35f, 3.0f), Foot(16) + new Vector3(Dir(16) * 7f, 3.0f, -1.4f), "S4_段四_破暗天光道");
        // 细节：鬼门关牌坊近景
        Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 5.0f, 2.15f, 1.9f), Foot(16) + new Vector3(0f, 2.8f, -0.3f), "D1_鬼门关牌坊");
        // 细节：生死簿古卷（段一 i=2 的供台）
        Shot(cam, rt, Foot(2) + new Vector3(Dir(2) * 1.1f, 1.35f, -1.4f), Foot(2) + new Vector3(-Dir(2) * 1.05f, 1.15f, -3.15f), "D2_生死簿古卷");

        // 段二裂谷：抬头看挑空
        Shot(cam, rt, Foot(6) + new Vector3(-Dir(6) * 1.5f, 1.8f, 2.2f), Foot(6) + new Vector3(Dir(6) * 1f, 10.5f, -2.3f), "S2b_段二_挑空裂谷");
        Object.DestroyImmediate(cam.gameObject);
        rt.Release();
        Debug.Log("CAPTURE_DONE");
    }

    static void Shot(Camera cam, RenderTexture rt, Vector3 eye, Vector3 at, string name)
    {
        cam.transform.position = eye;
        cam.transform.LookAt(at);
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Debug.Log("[SHOT] " + name);
    }

    [MenuItem("Tools/Assemble And Capture Hells")]
    public static void RunAll() { AssembleEighteenHells.Run(); Run(); }
}
