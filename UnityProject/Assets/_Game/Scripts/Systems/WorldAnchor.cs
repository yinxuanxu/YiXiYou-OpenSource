using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 极轻量场景定位锚点：
    /// 主脑在场景关键位置挂载并填入 anchorId（如 T1_A02_LionForecourt），
    /// 任务追踪、NPC、交互物、地图标记与传送点全部通过 anchorId 动态寻址，不写死世界坐标。
    /// </summary>
    public sealed class WorldAnchor : MonoBehaviour
    {
        [Tooltip("唯一语义锚点 ID，对齐 Resources/Data/NineHeaven/*.json 中的 anchorId")]
        public string anchorId = "";

        [Tooltip("可选：所属区域 zoneId（如 NH_Z1_PineGate）")]
        public string zoneId = "";

        [Tooltip("可选：策划/场景备注")]
        public string note = "";

        void OnEnable()
        {
            WorldAnchorRegistry.Register(this);
        }

        void OnDisable()
        {
            WorldAnchorRegistry.Unregister(this);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.48f, 0.78f, 0.74f, 0.85f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.6f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2.2f);
        }
    }

    /// <summary>
    /// 全局锚点注册表：支持零硬编码坐标动态查询。
    /// </summary>
    public static class WorldAnchorRegistry
    {
        static readonly Dictionary<string, WorldAnchor> byId = new Dictionary<string, WorldAnchor>();
        static readonly List<WorldAnchor> all = new List<WorldAnchor>();

        public static IReadOnlyList<WorldAnchor> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            byId.Clear();
            all.Clear();
        }

        public static void Register(WorldAnchor anchor)
        {
            if (anchor == null) return;
            if (!all.Contains(anchor)) all.Add(anchor);
            if (!string.IsNullOrEmpty(anchor.anchorId))
                byId[anchor.anchorId] = anchor;
        }

        public static void Unregister(WorldAnchor anchor)
        {
            if (anchor == null) return;
            all.Remove(anchor);
            if (!string.IsNullOrEmpty(anchor.anchorId)
                && byId.TryGetValue(anchor.anchorId, out var current)
                && current == anchor)
            {
                byId.Remove(anchor.anchorId);
            }
        }

        public static bool TryGet(string anchorId, out WorldAnchor anchor)
        {
            anchor = null;
            if (string.IsNullOrEmpty(anchorId)) return false;
            if (byId.TryGetValue(anchorId, out var found) && found != null)
            {
                anchor = found;
                return true;
            }
            return false;
        }

        public static bool TryGetPosition(string anchorId, out Vector3 position)
        {
            if (TryGet(anchorId, out var a))
            {
                position = a.transform.position;
                return true;
            }
            position = Vector3.zero;
            return false;
        }

        public static void GetByZone(string zoneId, List<WorldAnchor> results)
        {
            results.Clear();
            if (string.IsNullOrEmpty(zoneId)) return;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var a = all[i];
                if (a == null) { all.RemoveAt(i); continue; }
                if (a.zoneId == zoneId) results.Add(a);
            }
        }
    }
}
