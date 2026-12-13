using UnityEditor;
using UnityEngine;

namespace Zaomeng.Editor
{
    /// <summary>
    /// 自动将 Assets/_Game/Resources/UI/B2/ 下的 UI 贴图设为无压缩、关闭 Mipmap、非二次幂不缩放的高清透明贴图。
    /// </summary>
    public class UIThemeImporter : AssetPostprocessor
    {
        const string TargetFolder = "Assets/_Game/Resources/UI/B2/";

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(TargetFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.GUI;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
        }
    }
}
