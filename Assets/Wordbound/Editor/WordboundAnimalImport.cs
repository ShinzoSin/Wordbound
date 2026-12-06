using System;
using UnityEditor;
using UnityEngine;

internal sealed class WordboundAnimalImport : AssetPostprocessor
{
    public override uint GetVersion() => 4;

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Wordbound/Resources/Animals3D/", StringComparison.Ordinal))
            return;

        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.isReadable = true;
    }

    private void OnPostprocessMaterial(Material material)
    {
        if (!assetPath.StartsWith("Assets/Wordbound/Resources/Animals3D/", StringComparison.Ordinal))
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
