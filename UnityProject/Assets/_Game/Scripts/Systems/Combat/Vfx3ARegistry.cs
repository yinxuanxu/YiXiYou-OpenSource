using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》3A 特效（URP VFX Graph + Shader Graph + EmberGen Flipbook）零侵入热插拔注册表：
    /// - 约定目录：Assets/_Game/Resources/VFX3A/<Key>.prefab
    /// - 优先级：Inspector 手动拖入的 customPrefab > Resources/VFX3A/<Key>.prefab > 内置回退表现。
    /// - 主会话或美术产出任何 3A VFX Prefab 放入约定目录后，实机自动无缝替换旧粒子，零场景修改、零代码返工。
    /// </summary>
    public static class Vfx3ARegistry
    {
        public const string ResourcesRoot = "VFX3A/";

        // 约定 Prefab 资源名（去 .prefab 扩展名）
        public const string KeyIronBodyParry = "VFX_IronBody_Parry";
        public const string KeySafeCircleSanctuary = "VFX_SafeCircle_Sanctuary";
        public const string KeyImmobilizeSeal = "VFX_Immobilize_Seal";
        public const string KeyTalismanGourd = "VFX_Talisman_Gourd";
        public const string KeyTalismanThunderBell = "VFX_Talisman_ThunderBell";
        public const string KeyTalismanUmbrella = "VFX_Talisman_Umbrella";
        public const string KeyCloudNimbus = "VFX_Cloud_Nimbus";
        public const string KeyCloudSlam = "VFX_Cloud_Slam";
        public const string KeyStaffHeavyImpact = "VFX_Staff_HeavyImpact";

        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            cache.Clear();
        }

        /// <summary>按优先级解析 3A 特效 Prefab（显式覆盖优先，其次自动读取 Resources/VFX3A/<key>）。</summary>
        public static GameObject Resolve(GameObject inspectorOverride, string conventionKey)
        {
            if (inspectorOverride != null) return inspectorOverride;
            if (string.IsNullOrEmpty(conventionKey)) return null;
            if (cache.TryGetValue(conventionKey, out var cached)) return cached;

            var loaded = Resources.Load<GameObject>(ResourcesRoot + conventionKey);
            cache[conventionKey] = loaded; // 缓存 null 避免重复打磁盘
            return loaded;
        }

        public static GameObject TrySpawnOneShot(GameObject inspectorOverride, string conventionKey, Vector3 pos, Quaternion rot, float autoDestroySec = 6f)
        {
            var prefab = Resolve(inspectorOverride, conventionKey);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, pos, rot);
            if (autoDestroySec > 0.1f)
                Object.Destroy(go, autoDestroySec);
            return go;
        }
    }
}
