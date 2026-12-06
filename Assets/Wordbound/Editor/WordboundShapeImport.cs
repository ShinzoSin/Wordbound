using System;
using UnityEditor;

internal sealed class WordboundShapeImport : AssetPostprocessor
{
    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Wordbound/Resources/Shapes3D/", StringComparison.Ordinal)
            && !assetPath.StartsWith("Assets/Wordbound/Resources/Plants3D/", StringComparison.Ordinal))
            return;

        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.isReadable = true;
    }
}
