using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.Linq;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// A 阶段一次性构建 + 自检。质量优先：只做能自动核验的部分，输出数值报告。
    /// 命令行：-executeMethod Zaomeng.EditorTools.BatchBuild.RunA
    /// </summary>
    public static class BatchBuild
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string ModelDir = "Assets/_Game/Models/Realms";

        public static void RunA()
        {
            Debug.Log("[BatchA] === 开始 A 阶段构建与自检 ===");
            AssetDatabase.Refresh();   // 确保新生成的 FBX 已导入

            // 1) 确认 FBX 导入材质（否则 sharedMaterials 全是 Default-Material，配色会丢）
            int fixedImporters = EnsureFbxMaterials();
            Debug.Log("[BatchA] FBX 材质导入设置修正 " + fixedImporters + " 个");

            // 1.5) 修复 AI 图生 3D 模型的材质（FBX 导入会丢 BaseColor）
            int aiMats = AIMaterialFixer.Fix();
            Debug.Log("[BatchA] AI 材质修复 " + aiMats + " 套");

            // 2) 天空贴图：关 mipmap、Repeat（A2）
            int skies = SkyImportSettings.Apply();
            Debug.Log("[BatchA] 天空贴图设置 " + skies + " 张");

            // 3) 重建完整场景（内部调用 RealmAssetPlacer.PlaceAll）
            BuildTravelBattle.BuildScene();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Physics.SyncTransforms();
            Debug.Log("[BatchA] 场景已保存 -> " + ScenePath);

            // 4) 逐项自检
            VerifyAssets();
            VerifySky();
            VerifyGround();

            // B1：状态系统冒烟测试（纯代码，不需要试玩）
            bool smoke = StatusSmokeTest.Run();
            Debug.Log("[BatchA] B1 状态系统冒烟测试: " + (smoke ? "PASS" : "FAIL"));

            Debug.Log("[BatchA] === A 阶段完成 ===");
        }

        static int EnsureFbxMaterials()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".fbx")) continue;
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    imp.SaveAndReimport();
                    n++;
                }
            }
            return n;
        }

        static void VerifyAssets()
        {
            var all = Object.FindObjectsOfType<Transform>()
                .Where(t => t.name.StartsWith("TierGate_") ||
                            t.name.StartsWith("TierLandmark_") ||
                            t.name.StartsWith("Hazard_"))
                .ToArray();

            int gates = all.Count(t => t.name.StartsWith("TierGate_"));
            int lms = all.Count(t => t.name.StartsWith("TierLandmark_"));
            int hzs = all.Count(t => t.name.StartsWith("Hazard_"));
            Debug.Log("[Verify] 对象数：天门 " + gates + " / 地标 " + lms + " / 机关 " + hzs +
                      "  （期望 9 / 9 / 5）");

            int badGround = 0, badMat = 0, checkedObjs = 0;
            float maxErr = 0f;
            var materialSet = new HashSet<string>();

            foreach (var t in all)
            {
                var renderers = t.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                checkedObjs++;

                var b = new Bounds(t.position, Vector3.zero);
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float ground = LevelLayout.Y(t.position.z);
                float err = Mathf.Abs(b.min.y - ground);
                maxErr = Mathf.Max(maxErr, err);
                if (err > 0.08f) badGround++;

                foreach (var r in renderers)
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) { badMat++; continue; }
                        materialSet.Add(m.name);
                        if (m.name.Contains("Default") || m.name.StartsWith("Default-"))
                            badMat++;
                    }
                }

                if (t.name.StartsWith("Hazard_"))
                {
                    var hv = t.GetComponent<HazardVolume>();
                    var col = t.GetComponent<BoxCollider>();
                    if (hv == null || col == null || !col.isTrigger)
                        Debug.LogWarning("[Verify] 机关组件缺失: " + t.name);
                    else
                        Debug.Log("[Verify] 机关 " + t.name + " tier=" + hv.tier +
                                  " 半径=" + hv.radius.ToString("F2") + " 触发器=OK");
                }
            }

            Debug.Log("[Verify] 贴地检查 " + checkedObjs + " 个对象，超差(>0.08m) " + badGround +
                      " 个，最大误差 " + maxErr.ToString("F3") + "m");
            Debug.Log("[Verify] 材质槽总数 " + materialSet.Count + " 种，异常(Default/空) " + badMat + " 个");

            // 天门颜色差异：任意两座主色不同
            var gateMains = new List<Color>();
            foreach (var t in all.Where(t => t.name.StartsWith("TierGate_")))
            {
                var r = t.GetComponentInChildren<Renderer>();
                if (r != null && r.sharedMaterial != null)
                    gateMains.Add(r.sharedMaterial.GetColor("_Color"));
            }
            Debug.Log("[Verify] 天门主色采样 " + gateMains.Count + " 个，去重 " +
                      gateMains.Select(c => c.ToString("F2")).Distinct().Count() + " 种");
        }

        static void VerifySky()
        {
            int mipOn = 0, wrongWrap = 0;
            foreach (var n in RealmSky.Names)
            {
                string p = "Assets/_Game/Resources/Sky/" + n + ".png";
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) { Debug.LogWarning("[Verify] 贴图导入器缺失 " + p); continue; }
                if (ti.mipmapEnabled) mipOn++;
                if (ti.wrapMode != TextureWrapMode.Repeat) wrongWrap++;
            }
            Debug.Log("[Verify] 天空贴图 mipmap 仍开启 " + mipOn + " 张 / wrap 非 Repeat " + wrongWrap + " 张（期望 0 / 0）");
        }

        static void VerifyGround()
        {
            int holes = 0, samples = 0;
            float maxGap = 0f;
            for (float z = LevelLayout.MeshStartZ + 6f; z <= LevelLayout.StairEndZ - 2f; z += 10f)
            {
                float expect = LevelLayout.Y(z);
                samples++;
                if (!Physics.Raycast(new Vector3(0f, expect + 25f, z), Vector3.down,
                                     out RaycastHit hit, 70f, ~0, QueryTriggerInteraction.Ignore))
                {
                    holes++;
                    Debug.LogWarning("[Verify] 地面空洞 z=" + z.ToString("F1"));
                }
                else
                {
                    maxGap = Mathf.Max(maxGap, Mathf.Abs(hit.point.y - expect));
                }
            }
            Debug.Log("[Verify] 地面采样 " + samples + " 点，空洞 " + holes +
                      " 处，最大偏差 " + maxGap.ToString("F2") + "m");
        }
    }
}
