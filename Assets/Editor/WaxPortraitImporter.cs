using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the new-wax card's portraits (Assets/_Game/UI/WaxIntro, made by
/// Tools/ArtGen/build_wax_portraits.py): one strip of square idle frames per wax, 2304 x 384, which
/// HudWaxIntro cuts into sprites. Kept whole (max size 4096), uncompressed, with mipmaps so the
/// 384 px frames stay smooth at the card's smaller size.
/// </summary>
public class WaxPortraitImporter : AssetPostprocessor
{
    const string Root = "Assets/_Game/UI/WaxIntro/";

    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(Root) || !path.EndsWith(".png")) return;

        var ti = (TextureImporter)assetImporter;
        // Six square frames side by side is a cubemap's layout: keep it a plain 2D texture.
        ti.textureShape = TextureImporterShape.Texture2D;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = true;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 4096;
        ti.npotScale = TextureImporterNPOTScale.None;
    }
}
