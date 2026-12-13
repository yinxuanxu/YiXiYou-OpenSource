using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

namespace Zaomeng.EditorTools
{
    /// <summary>诊断 NineHeavenMesh 里被 Y 缩放拉长的细长装饰，供定点隐藏。</summary>
    public static class MeshAudit
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var root = GameObject.Find("NineHeavenMesh");
            if (root == null) { Debug.LogError("[Audit] 无 NineHeavenMesh"); return; }

            var mfs = root.GetComponentsInChildren<MeshFilter>(true);
            int total = mfs.Length, active = 0;
            var tall = new List<string>();
            var byPrefix = new Dictionary<string, int>();

            foreach (var mf in mfs)
            {
                if (mf.gameObject.activeInHierarchy) active++;
                var r = mf.GetComponent<Renderer>();
                if (r == null) continue;
                var b = r.bounds;
                float horiz = Mathf.Max(b.size.x, b.size.z);
                float ratio = horiz > 0.01f ? b.size.y / horiz : 0f;

                string p = mf.name.Split(new[] { '_', '-' })[0];
                if (!byPrefix.ContainsKey(p)) byPrefix[p] = 0;
                byPrefix[p]++;

                if (ratio > 3.5f)
                    tall.Add(mf.name + " | h=" + b.size.y.ToString("F1") +
                             " w=" + horiz.ToString("F1") + " ratio=" + ratio.ToString("F1") +
                             " active=" + mf.gameObject.activeInHierarchy +
                             " pos=" + mf.transform.position.ToString("F0"));
            }

            Debug.Log("[Audit] MeshFilter 总数 " + total + "，激活 " + active);
            Debug.Log("[Audit] 前缀统计：" + string.Join(", ",
                System.Linq.Enumerable.Select(
                    System.Linq.Enumerable.OrderByDescending(byPrefix, kv => kv.Value),
                    kv => kv.Key + "=" + kv.Value)));
            Debug.Log("[Audit] 细长物 (h/w>3.5) 共 " + tall.Count + " 个，样例：");
            for (int i = 0; i < System.Math.Min(40, tall.Count); i++)
                Debug.Log("[Audit]   " + tall[i]);
        }
    }
}
