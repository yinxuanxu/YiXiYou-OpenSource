using UnityEditor;
using UnityEngine;
using System.Linq;
using System.Text;
using System.IO;

public static class FinishWheelHall
{
    const string Prefab = "Assets/_Game/Models/Realms/WheelHallLit.prefab";
    const string Folder = "Assets/_Game/Models/Realms/WheelHallSurfaces";
    const string LogPath = "./output/转轮殿/_check/unity/finish_log.txt";

    [MenuItem("Tools/Finish Wheel Hall Lamps")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("UNITY " + Application.unityVersion);

        var shader = Shader.Find("YiXiYou/Lantern Paper");
        sb.AppendLine("[SHADER] found=" + (shader != null));
        if (shader == null) { Flush(sb); return; }

        var matPath = Folder + "/Lantern Paper.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) throw new FileNotFoundException(matPath);
        sb.AppendLine("[MAT] " + matPath + " shader=" + mat.shader.name);

        var contents = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            int lamps = 0;
            foreach (var r in contents.GetComponentsInChildren<MeshRenderer>(true))
            {
                var cur = r.sharedMaterial;
                var nm = cur ? cur.name.ToLower() : "";
                if (!nm.Contains("lamp")) continue;
                sb.AppendLine($"[LAMP] {r.name} 旧材质={cur.name} shader={(cur && cur.shader ? cur.shader.name : "NULL")} " +
                              $"emission={(cur && cur.HasProperty("_EmissionColor") ? cur.GetColor("_EmissionColor").ToString() : "-")} " +
                              $"kw={(cur && cur.IsKeywordEnabled("_EMISSION") ? "ON" : "OFF")}");
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].name.ToLower().Contains("lamp")) mats[i] = mat;
                r.sharedMaterials = mats;
                lamps++;
            }
            sb.AppendLine("[LAMP] replaced=" + lamps);

            // 井内弱暖光：位于轮顶(z=7.57)之上、井顶(8.37)之下
            var old = contents.transform.Find("藻井补光");
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("藻井补光");
            go.transform.SetParent(contents.transform, false);
            go.transform.localPosition = new Vector3(0f, 8.06f, 0f);
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1f, 0.84f, 0.62f);
            lt.intensity = 1.6f;
            lt.range = 6.5f;
            lt.shadows = LightShadows.None;
            sb.AppendLine("[LIGHT] 藻井补光 @ (0,8.06,0) point intensity=1.6 range=6.5");

            PrefabUtility.SaveAsPrefabAsset(contents, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Flush(sb);
        Debug.Log(sb.ToString());
    }

    [MenuItem("Tools/Finish And Verify")]
    public static void RunAll() { Run(); VerifyWheelHall.Run(); }

    static void Flush(StringBuilder sb)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
        File.WriteAllText(LogPath, sb.ToString());
    }
}
