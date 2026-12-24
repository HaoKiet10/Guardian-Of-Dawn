using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the cure item pictures (Assets/Art/CureItems, one full-screen picture per campaign map plus the
/// finished serum, and the cut-out items and vial that move over them; Tools/ArtGen/build_cure_items.py) that
/// CureItemScreen and CampaignEnding show. Compressed (every side is a multiple of 4, as BC7 needs); only the
/// cut-outs have alpha, and mipmaps, since the ending shows them much smaller.
/// </summary>
public class CureItemImporter : AssetPostprocessor
{
    const string Root = "Assets/Art/CureItems/";

    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(Root) || !path.EndsWith(".png")) return;

        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        bool cutOut = path.EndsWith("_item.png") || path.Contains("/Vial");
        ti.mipmapEnabled = cutOut;
        ti.alphaSource = cutOut ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = cutOut;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 2048;
        ti.npotScale = TextureImporterNPOTScale.None;
    }
}
