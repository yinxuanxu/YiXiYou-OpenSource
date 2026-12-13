using UnityEngine;

namespace Zaomeng
{
    /// <summary>销毁时释放运行时创建的网格，避免泄漏。</summary>
    public class MeshCleanup : MonoBehaviour
    {
        public Mesh mesh;
        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
