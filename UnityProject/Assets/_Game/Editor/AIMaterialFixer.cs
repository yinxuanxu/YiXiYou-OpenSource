using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// AI 图生 3D 的 FBX 导入后，Unity 的材质映射常常丢掉 BaseColor（表现是"有纹理但没颜色"）。
    /// 这里把 FBX 内嵌贴图按名字分类，重新组一个 Standard 材质资产。
    /// </summary>
    public static class AIMaterialFixer
    {
        const string ModelDir = "Assets/_Game/Models/Realms";
        const string MatDir = "Assets/_Game/Generated/AIMats";
        const string TexDir = "Assets/_Game/Generated/AITex";

        [MenuItem("Tools/造梦西游/⑩ 修复 AI 模型材质", false, 10)]
        public static void FixMenu() { Fix(); }

        public static int Fix(bool dumpOnly = false)
        {
            System.IO.Directory.CreateDirectory(MatDir);
            int made = 0;
            for (int i = 1; i <= LevelLayout.TierCount; i++)
            {
                string fbx = ModelDir + "/AIGate_" + i + ".fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(fbx) == null) continue;

                // 从 Blender 导出的独立贴图目录读取（Unity 读不到 FBX 内嵌贴图）
                Texture2D albedo = null, normal = null;
                string prefix = "/T" + i + "_";
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
                {
                    string tp = AssetDatabase.GUIDToAssetPath(g);
                    if (!tp.Contains(prefix)) continue;
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                    if (t == null) continue;
                    string n = tp.ToLowerInvariant();
                    if (n.Contains("normal")) normal = t;
                    else if (n.Contains("metallic") || n.Contains("roughness")) { }
                    else albedo = t;
                }
                Debug.Log("[AIMat] AIGate_" + i + " albedo=" + (albedo != null ? albedo.name : "无") +
                          " normal=" + (normal != null ? normal.name : "无"));
                if (albedo == null) { Debug.LogWarning("[AIMat] AIGate_" + i + " 找不到 albedo，跳过"); continue; }

                string mp = MatDir + "/AIGateMat_" + i + ".mat";
                var sh = Shader.Find("Zaomeng/DoubleSidedStandard");
                if (sh == null) sh = Shader.Find("Standard");
                if (sh == null) { Debug.LogError("[AIMat] 找不到可用 shader"); return made; }
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (mat == null)
                {
                    mat = new Material(sh) { name = "AIGateMat_" + i };
                    AssetDatabase.CreateAsset(mat, mp);
                }
                else
                {
                    mat.shader = sh;
                }
                mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_Color", Color.white);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Glossiness", 0.42f);
                mat.SetFloat("_Metallic", 0.05f);
                EditorUtility.SetDirty(mat);

                Debug.Log("[AIMat] AIGateMat_" + i + " 已生成");
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AIMat] 完成 " + made + " 套材质 -> " + MatDir);
            return made;
        }
    }
}
