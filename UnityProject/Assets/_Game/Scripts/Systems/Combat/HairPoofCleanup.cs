using UnityEngine;

namespace Zaomeng.Systems.Combat
{
    /// <summary>独立单文件 MonoBehaviour（确保打包 MonoScript 100% 注册），自动回收分身/饮酒临时粒子材质。</summary>
    public sealed class HairPoofCleanup : MonoBehaviour
    {
        public Material matToDestroy;

        void OnDestroy()
        {
            if (matToDestroy != null)
                Destroy(matToDestroy);
        }
    }
}
