using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Linq;
using System.Text;

public static class VerifyWheelHall
{
    const string Fbx = "Assets/_Game/Models/Realms/WheelHall.fbx";
    const string Prefab = "Assets/_Game/Models/Realms/WheelHallLit.prefab";
    const string Scene = "Assets/_Game/Scenes/Underworld_Travel.unity";
    const string OutDir = "./output/转轮殿/_check/unity";

    [MenuItem("Tools/Verify Wheel Hall")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("UNITY " + Application.unityVersion);

        // 验收前先保证灯笼材质与藻井补光就位（幂等）
        FinishWheelHall.Run();

        // 1) 强制重导 FBX
        AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        sb.AppendLine("[FBX] reimported");

        // 2) 预制体内容检查（不保存）
        var contents = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var mrs = contents.GetComponentsInChildren<MeshRenderer>(true);
            sb.AppendLine($"[PREFAB] renderers={mrs.Length}");

            var rivers = mrs.Where(r => r.name.ToLower().Contains("river")).ToArray();
            foreach (var r in rivers)
            {
                var mf = r.GetComponent<MeshFilter>();
                var col = r.GetComponent<Collider>();
                var mat = r.sharedMaterial;
                sb.AppendLine($"[RIVER] go={r.name} verts={(mf && mf.sharedMesh ? mf.sharedMesh.vertexCount : -1)} " +
                              $"mat={(mat ? mat.name : "NULL")} shader={(mat && mat.shader ? mat.shader.name : "NULL")} " +
                              $"collider={(col ? col.GetType().Name : "none")} enabled={(col ? col.enabled.ToString() : "-")} " +
                              $"rendererEnabled={r.enabled}");
            }

            foreach (var nm in new[] { "Bracket arm.042", "Ridge bronze", "Graphite tile", "Glazed tile rolls" })
            {
                var r = mrs.FirstOrDefault(x => x.name == nm);
                if (r == null) { sb.AppendLine($"[MESH] {nm} MISSING"); continue; }
                var mf = r.GetComponent<MeshFilter>();
                sb.AppendLine($"[MESH] {nm} verts={(mf && mf.sharedMesh ? mf.sharedMesh.vertexCount : -1)} " +
                              $"mat={(r.sharedMaterial ? r.sharedMaterial.name : "NULL")} " +
                              $"shader={(r.sharedMaterial && r.sharedMaterial.shader ? r.sharedMaterial.shader.name : "NULL")}");
            }

            var totalVerts = mrs.Where(r => r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
                                .Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount);
            sb.AppendLine($"[PREFAB] totalVerts={totalVerts}");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }

        // 3) 打开场景（不保存），截取验收视角
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var hall = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
        if (hall == null) { sb.AppendLine("[SCENE] WheelHallLit NOT FOUND"); Debug.Log(sb.ToString()); return; }

        Directory.CreateDirectory(Path.GetFullPath(OutDir));
        var cam = new GameObject("VerifyCam").AddComponent<Camera>();
        var rt = new RenderTexture(1440, 900, 24);
        cam.targetTexture = rt;
        cam.nearClipPlane = 0.08f; cam.farClipPlane = 160; cam.fieldOfView = 55;

        // 本轮验收视角：灯笼近景 / 桥头远看 / 藻井仰视 / 殿内平视
        Shoot(cam, rt, hall.transform, new Vector3(11.8f, 4.35f, 6.35f), new Vector3(8.65f, 5.35f, 3.45f), "L1_廊下近看灯笼", 42);
        Shoot(cam, rt, hall.transform, new Vector3(9.60f, 3.20f, 7.60f), new Vector3(8.65f, 5.30f, 3.60f), "L2_廊下另一盏", 40);
        Shoot(cam, rt, hall.transform, new Vector3(30f, 6.0f, 0.5f), new Vector3(0f, 5.0f, 0f), "V2_桥头看殿", 42);
        Shoot(cam, rt, hall.transform, new Vector3(1.9f, 2.20f, 5.6f), new Vector3(0f, 8.05f, 0.2f), "W_殿内仰视藻井", 46);
        Shoot(cam, rt, hall.transform, new Vector3(4.2f, 2.20f, -6.8f), new Vector3(-0.6f, 7.6f, 1.2f), "W2_殿内斜仰藻井", 50);

        // 4) 通路回归：全程在 hall 局部坐标下判断
        int gaps = 0, blocked = 0, low = 0; var detail = new StringBuilder();
        for (float x = -14f; x <= 15f; x += 0.5f)
        {
            var origin = hall.transform.TransformPoint(new Vector3(x, 4.0f, 0f));
            var down = hall.transform.TransformDirection(Vector3.down);
            if (!Physics.Raycast(origin, down, out var hit, 8f)) { gaps++; detail.Append($"GAP@{x} "); continue; }
            var localHit = hall.transform.InverseTransformPoint(hit.point);
            if (localHit.y < 0.9f || localHit.y > 1.7f) { low++; detail.Append($"LOW@{x}({localHit.y:F2}) "); continue; }
            if (Physics.CheckCapsule(hit.point + Vector3.up * 0.55f, hit.point + Vector3.up * 1.5f, 0.26f, ~0, QueryTriggerInteraction.Ignore))
            { blocked++; detail.Append($"BLOCK@{x} "); }
        }
        sb.AppendLine($"[PATH] gaps={gaps} low={low} blocked={blocked} {detail}");

        Object.DestroyImmediate(cam.gameObject);
        rt.Release();
        File.WriteAllText(Path.GetFullPath(OutDir + "/verify_log.txt"), sb.ToString());
        Debug.Log(sb.ToString());
        Debug.Log("VERIFY_DONE");
    }

    static void Shoot(Camera cam, RenderTexture rt, Transform origin, Vector3 eye, Vector3 at, string name, float fov = 55)
    {
        cam.fieldOfView = fov;
        cam.transform.position = origin.TransformPoint(eye);
        cam.transform.LookAt(origin.TransformPoint(at));
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.GetFullPath(OutDir + "/" + name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Debug.Log("[SHOT] " + name);
    }
}
