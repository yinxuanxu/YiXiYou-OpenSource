using UnityEngine;

namespace Zaomeng.Systems.Combat
{
    /// <summary>独立单文件 MonoBehaviour（防止打包 MonoScript offset=-1 漏注册），销毁水墨残影临时材质。</summary>
    public sealed class InkPhantomFade : MonoBehaviour
    {
        public Material matToDestroy;

        void OnDestroy()
        {
            if (matToDestroy != null)
                Destroy(matToDestroy);
        }
    }
}
