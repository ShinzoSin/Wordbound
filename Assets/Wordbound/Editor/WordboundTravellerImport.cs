using UnityEditor;
using UnityEngine;

internal sealed class WordboundTravellerImport : AssetPostprocessor
{
    private const string Folder = "Assets/Wordbound/Resources/Traveller3D/";

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal))
            return;

        var importer = (ModelImporter)assetImporter;
        if (importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther)
            return;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
    }

    private void OnPostprocessMaterial(Material material)
    {
        if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal))
            return;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || material.shader == shader)
            return;

        var texture = material.mainTexture;
        var colour = material.color;
        material.shader = shader;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Smoothness", .25f);
    }
}
