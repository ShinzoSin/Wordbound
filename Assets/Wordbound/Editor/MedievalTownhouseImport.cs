using System;
using UnityEditor;

internal sealed class MedievalTownhouseImport : AssetPostprocessor
{
    private const string Folder = "Assets/Wordbound/Resources/MedievalTownhouse/";

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        foreach (string path in importedAssets)
        {
            if (!path.StartsWith("Assets/Wordbound/MedievalLane/MeshyMarketKit/",
                    StringComparison.Ordinal))
                continue;

            Wordbound.MedievalLaneBuilder.QueueLaneRefresh();
            return;
        }
    }

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder, StringComparison.Ordinal))
            return;

        var importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 2048;
        if (assetPath.EndsWith("/Normal.png", StringComparison.Ordinal))
            importer.textureType = TextureImporterType.NormalMap;
        else if (assetPath.EndsWith("/MetallicSmoothness.png", StringComparison.Ordinal))
            importer.sRGBTexture = false;
    }
}
