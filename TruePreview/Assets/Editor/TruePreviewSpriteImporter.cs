using System;
using UnityEditor;
using UnityEngine;

namespace RealisticLiquidTransfer.TruePreview.Editor
{

internal sealed class TruePreviewSpriteImporter : AssetPostprocessor
{
    private const string PreviewSpritePath = "Assets/Resources/PreviewContainers/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(PreviewSpritePath, StringComparison.Ordinal))
        {
            return;
        }

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 1f;
        importer.alphaIsTransparency = true;
        importer.isReadable = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
    }
}
}
