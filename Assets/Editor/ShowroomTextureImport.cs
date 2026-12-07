using System;
using UnityEditor;
using UnityEngine;

public sealed class ShowroomTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        const string Root = "Assets/Resources/Showroom/Look/";
        if (!assetPath.StartsWith(Root,StringComparison.Ordinal)) return;
        if (!(assetImporter is TextureImporter texture)) return;
        bool bump = assetPath.EndsWith("Normal.jpg",StringComparison.Ordinal);
        bool surface = assetPath.EndsWith("Surface.png",StringComparison.Ordinal);
        bool sky = assetPath.EndsWith("Sky.jpg",StringComparison.Ordinal);
        texture.textureType=bump ? TextureImporterType.NormalMap : TextureImporterType.Default;
        texture.sRGBTexture=!bump && !surface;
        texture.alphaSource=surface ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        texture.mipmapEnabled=true;
        texture.npotScale=TextureImporterNPOTScale.None;
        texture.wrapModeU=TextureWrapMode.Repeat;
        texture.wrapModeV=sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        texture.filterMode=FilterMode.Trilinear;
        texture.anisoLevel=sky ? 1 : 4;
        texture.isReadable=false;
        texture.maxTextureSize=1024;
        texture.textureCompression=TextureImporterCompression.CompressedHQ;
    }
}
