using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates crisp, high-contrast SIFU-inspired architectural UI surfaces (zero blurry Perlin smudges):
/// 1) Assets/UI/Art/UI_Inventory_InkBrushBg.png (1920x1080): Solid matte architectural panel surface
///    with crisp 2px structural edge definition and ultra-subtle fine matte paper micro-grain.
/// 2) Assets/UI/Art/UI_Inventory_InkCard.png (256x256 9-slice): Crisp solid rectilinear card backing
///    with clean 2px hairline edge definition and zero blurred/feathered bleed.
/// </summary>
public static class InventoryInkBgGenerator
{
    public const string BgAssetPath = "Assets/UI/Art/UI_Inventory_InkBrushBg.png";
    public const string CardAssetPath = "Assets/UI/Art/UI_Inventory_InkCard.png";

    private const int BgWidth = 1920;
    private const int BgHeight = 1080;
    private const int CardSize = 256;

    [MenuItem("Zenith/Generate Inventory Ink Brush Background")]
    public static Sprite GenerateMenu()
    {
        return Generate();
    }

    public static Sprite Generate()
    {
        Sprite bg = GenerateContainedInkBg();
        GenerateDeckledInkCard();
        return bg;
    }

    public static Sprite GenerateContainedInkBg()
    {
        var tex = new Texture2D(BgWidth, BgHeight, TextureFormat.RGBA32, false);
        var pixels = new Color32[BgWidth * BgHeight];

        for (int py = 0; py < BgHeight; py++)
        {
            float v = (py + 0.5f) / BgHeight;
            for (int px = 0; px < BgWidth; px++)
            {
                float u = (px + 0.5f) / BgWidth;

                // Subtle, razor-clean matte architectural texture (96%..100% solid white so Image.color tints crisply)
                float grain = Hash2D(px, py) * 0.025f;
                float subtleGrad = Mathf.Lerp(0.95f, 1.00f, v);
                bool isRim = px < 2 || px >= BgWidth - 2 || py < 2 || py >= BgHeight - 2;
                float shade = isRim ? 1.00f : Mathf.Clamp01(subtleGrad + grain);
                byte rgb = (byte)Mathf.RoundToInt(shade * 255f);
                pixels[py * BgWidth + px] = new Color32(rgb, rgb, rgb, 255);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        SaveAndImportSprite(tex, BgAssetPath, Vector4.zero, maxSize: 2048);
        Object.DestroyImmediate(tex);
        return AssetDatabase.LoadAssetAtPath<Sprite>(BgAssetPath);
    }

    public static Sprite GenerateDeckledInkCard()
    {
        var tex = new Texture2D(CardSize, CardSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[CardSize * CardSize];

        for (int py = 0; py < CardSize; py++)
        {
            for (int px = 0; px < CardSize; px++)
            {
                // Crisp solid rectilinear surface (zero blurry outer fade!) with subtle 1px architectural top/rim definition
                int edge = Mathf.Min(Mathf.Min(px, CardSize - 1 - px), Mathf.Min(py, CardSize - 1 - py));
                float grain = Hash2D(px, py) * 0.02f;
                float shade = edge == 0 ? 1.00f : (edge == 1 ? 0.98f : Mathf.Clamp01(0.95f + grain));
                byte rgb = (byte)Mathf.RoundToInt(shade * 255f);
                pixels[py * CardSize + px] = new Color32(rgb, rgb, rgb, 255);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        SaveAndImportSprite(tex, CardAssetPath, new Vector4(16f, 16f, 16f, 16f), maxSize: 256);
        Object.DestroyImmediate(tex);
        return AssetDatabase.LoadAssetAtPath<Sprite>(CardAssetPath);
    }

    private static void SaveAndImportSprite(Texture2D tex, string assetPath, Vector4 spriteBorder, int maxSize)
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        string dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = spriteBorder;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

    private static float Hash2D(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0x7fffffff) / 2147483647f;
    }
}
