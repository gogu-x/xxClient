using System;
using UnityEditor;
using UnityEngine;

namespace XiuXian.EditorTools
{
    /// <summary>Keep Resources textures GPU-compressed in the mobile WebGL player.</summary>
    public sealed class WebGLTextureImportProcessor : AssetPostprocessor
    {
        // Run after art importers that use uncompressed desktop textures.
        public override int GetPostprocessOrder() => 1000;

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (!AppliesTo(assetPath, importer)) return;
            var settings = importer.GetPlatformTextureSettings("WebGL");
            settings.overridden = true;
            // Preserve atlas dimensions and sprite coordinates; only the GPU format changes.
            settings.maxTextureSize = importer.maxTextureSize;
            settings.format = importer.spriteImportMode == SpriteImportMode.Multiple ||
                              importer.textureType == TextureImporterType.NormalMap
                ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            settings.textureCompression = TextureImporterCompression.Compressed;
            settings.compressionQuality = 50;
            settings.crunchedCompression = false;
            importer.SetPlatformTextureSettings(settings);
        }

        internal static bool AppliesTo(string path, TextureImporter importer)
        {
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                   path.Contains("/Resources/") && !path.Contains("/Fonts/") &&
                   importer.textureShape == TextureImporterShape.Texture2D &&
                   (importer.textureType == TextureImporterType.Default ||
                    importer.textureType == TextureImporterType.Sprite ||
                    importer.textureType == TextureImporterType.NormalMap);
        }
    }
}
