using UnityEngine;
using UnityEditor;

namespace Zaomeng.EditorTools
{
    /// <summary>A2：九重天全景贴图导入设置。关 mipmap 避免 UV 接缝处导数跳变选错层级。</summary>
    public static class SkyImportSettings
    {
        [MenuItem("Tools/造梦西游/⑦ 应用天空贴图导入设置", false, 7)]
        public static void ApplyMenu() { Apply(); }

        public static int Apply()
        {
            int n = 0;
            foreach (var name in RealmSky.Names)
            {
                string path = "Assets/_Game/Resources/Sky/" + name + ".png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) { Debug.LogWarning("[SkyImport] 找不到 " + path); continue; }

                bool changed = false;
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                if (ti.textureType != TextureImporterType.Default)
                {
                    ti.textureType = TextureImporterType.Default;
                    changed = true;
                }
                if (changed) ti.SaveAndReimport();
                n++;
                Debug.Log("[SkyImport] " + name + " wrap=Repeat mipmap=Off " + (changed ? "(已重新导入)" : "(已是目标设置)"));
            }
            Debug.Log("[SkyImport] 共处理 " + n + " 张");
            return n;
        }
    }
}
