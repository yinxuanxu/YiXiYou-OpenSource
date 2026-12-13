using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;

namespace Zaomeng.EditorTools
{
    /// <summary>列出场景内所有天门相关对象，排查重复实例与缩放异常。</summary>
    public static class GateDump
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();

            var roots = Object.FindObjectsOfType<Transform>()
                .Where(t => t.name.Contains("TierGate"))
                .ToArray();

            Debug.Log("[Dump] 名字含 TierGate 的 Transform 共 " + roots.Length + " 个");
            foreach (var t in roots.OrderBy(t => t.position.z))
            {
                if (t.parent != null && t.parent.name.Contains("TierGate")) continue; // 只看根
                var rs = t.GetComponentsInChildren<Renderer>(true);
                var b = new Bounds(t.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log("[Dump] " + t.name +
                          " | pos=" + t.position.ToString("F1") +
                          " | scale=" + t.localScale.x.ToString("F3") +
                          " | rot=" + t.eulerAngles.y.ToString("F0") +
                          " | renderers=" + rs.Length +
                          " | bounds=(" + b.size.x.ToString("F1") + "," +
                          b.size.y.ToString("F1") + "," + b.size.z.ToString("F1") + ")" +
                          " | minY=" + b.min.y.ToString("F2"));
            }

            // 再按层级看看每个门的子对象里有没有"嵌套的天门"
            foreach (var t in roots.OrderBy(t => t.position.z))
            {
                if (t.parent != null && t.parent.name.Contains("TierGate")) continue;
                var nested = t.GetComponentsInChildren<Transform>(true)
                    .Where(c => c != t && c.name.Contains("TierGate"))
                    .ToArray();
                if (nested.Length > 0)
                    Debug.LogWarning("[Dump] " + t.name + " 内部嵌套了 " + nested.Length +
                                     " 个名字含 TierGate 的子对象，首个=" + nested[0].name);
            }
        }
    }
}
