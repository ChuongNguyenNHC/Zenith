using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates two borderless sumi-e / Sekiro-inspired UI textures:
/// 1) Assets/UI/Art/UI_Inventory_InkBrushBg.png (1920x1080): Contained ink-wash enclosing frame
///    with deckled organic edges and subtle perimeter brush fibers that stay cleanly inside screen margins.
/// 2) Assets/UI/Art/UI_Inventory_InkCard.png (512x512 9-slice): Deckled smoky-charcoal card backing
///    with organic torn washi edges and cloudy ink mottling (zero crisp borders).
/// </summary>
public static class InventoryInkBgGenerator
{
    public const string BgAssetPath = "Assets/UI/Art/UI_Inventory_InkBrushBg.png";
    public const string CardAssetPath = "Assets/UI/Art/UI_Inventory_InkCard.png";

    private const int BgWidth = 1920;
    private const int BgHeight = 1080;
    private const int CardSize = 512;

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

        // Contained enclosing box ~1750x950 inside 1920x1080 with generous breathing room on all 4 margins
        const float minU = 0.044f;
        const float maxU = 0.956f;
        const float minV = 0.056f;
        const float maxV = 0.944f;

        for (int py = 0; py < BgHeight; py++)
        {
            float v = (py + 0.5f) / BgHeight;
            float fiberFine = Fbm1D(v * 145f + 7.1f);
            float fiberMed = Fbm1D(v * 42f + 19.3f);

            for (int px = 0; px < BgWidth; px++)
            {
                float u = (px + 0.5f) / BgWidth;

                // Strict outer margin cutoff so the background NEVER touches or spills past screen edges
                if (u < 0.022f || u > 0.978f || v < 0.030f || v > 0.970f)
                {
                    pixels[py * BgWidth + px] = new Color32(255, 255, 255, 0);
                    continue;
                }

                // Organic multi-octave edge undulation along all 4 sides (hand-brushed / deckled ink frame)
                float edgeWaveU = (Fbm2D(u * 18f + 3.1f, v * 18f + 9.7f) - 0.5f) * 0.014f
                                + (Fbm1D(v * 26f + 1.4f) - 0.5f) * 0.008f;
                float edgeWaveV = (Fbm2D(u * 14f + 12.2f, v * 14f + 4.5f) - 0.5f) * 0.016f
                                + (Fbm1D(u * 22f + 6.8f) - 0.5f) * 0.009f;

                // Subtle dry-brush feathering confined tightly within the outer ~18px rim
                float brushToothL = (fiberFine * 0.55f + fiberMed * 0.45f - 0.5f) * 0.011f;
                float brushToothR = (fiberFine * 0.55f + fiberMed * 0.45f - 0.5f) * 0.013f;
                float rimGrainH = (Fbm2D(u * 6.5f + 2.3f, v * 88f + 5.1f) - 0.5f) * 0.012f;

                float dLeft = (u - minU) + edgeWaveU + brushToothL;
                float dRight = (maxU - u) - edgeWaveU + brushToothR;
                float dBot = (v - minV) + edgeWaveV + rimGrainH;
                float dTop = (maxV - v) - edgeWaveV + rimGrainH;

                // Multiplicative edge fade eliminates 45-degree corner creases completely
                float aL = SmoothStep(-0.004f, 0.015f, dLeft);
                float aR = SmoothStep(-0.004f, 0.015f, dRight);
                float aB = SmoothStep(-0.004f, 0.015f, dBot);
                float aT = SmoothStep(-0.004f, 0.015f, dTop);
                float alpha = aL * aR * aB * aT;

                // Ensure safe core (inside 1680x900) stays smooth and rich
                float coreU = SmoothStep(0.056f, 0.072f, u) * SmoothStep(0.944f, 0.928f, u);
                float coreV = SmoothStep(0.074f, 0.095f, v) * SmoothStep(0.926f, 0.905f, v);
                alpha = Mathf.Max(alpha, coreU * coreV);

                // Smoky cloudy ink-wash mottling inside RGB (stays neutral bright grey-white so Image.color tints cleanly)
                float cloud = Fbm2D(u * 4.8f + 1.1f, v * 3.6f + 4.4f);
                float fineGrain = Fbm2D(u * 24f + 8.3f, v * 20f + 2.7f);
                float edgeDarken = SmoothStep(0.0f, 0.045f, dLeft) * SmoothStep(0.0f, 0.045f, dRight)
                                 * SmoothStep(0.0f, 0.045f, dBot) * SmoothStep(0.0f, 0.045f, dTop);
                float shade = Mathf.Lerp(0.80f, 1.00f, cloud * 0.62f + fineGrain * 0.24f + edgeDarken * 0.14f);

                byte rgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                byte aByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                pixels[py * BgWidth + px] = new Color32(rgb, rgb, rgb, aByte);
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

        // Margins matching 9-slice border (48px on 512x512). Edge sits around 10px inward with organic deckled variation.
        const float edgeMargin = 10f / CardSize; // ~0.0195

        for (int py = 0; py < CardSize; py++)
        {
            float v = (py + 0.5f) / CardSize;
            for (int px = 0; px < CardSize; px++)
            {
                float u = (px + 0.5f) / CardSize;

                // Deckled hand-torn washi-ink displacement (visible organic texture with zero harsh corner/line)
                float deckleFine = (Fbm2D(u * 38f + 2.1f, v * 38f + 7.4f) - 0.5f) * 0.0085f;
                float deckleCoarse = (Fbm2D(u * 13f + 11.7f, v * 13f + 3.2f) - 0.5f) * 0.0065f;
                float d = deckleFine + deckleCoarse;

                float dL = (u - edgeMargin) + d;
                float dR = ((1f - edgeMargin) - u) - d;
                float dB = (v - edgeMargin) + d;
                float dT = ((1f - edgeMargin) - v) - d;

                // Multiplicative feathered edge (zero corner creases)
                float aL = SmoothStep(-0.005f, 0.013f, dL);
                float aR = SmoothStep(-0.005f, 0.013f, dR);
                float aB = SmoothStep(-0.005f, 0.013f, dB);
                float aT = SmoothStep(-0.005f, 0.013f, dT);
                float alpha = aL * aR * aB * aT;

                // Cloudy charcoal paper grain + subtle natural ink pooling near outer rim
                float cloud = Fbm2D(u * 5.5f + 4.0f, v * 5.5f + 9.0f);
                float grain = Fbm2D(u * 26f + 1.5f, v * 26f + 6.2f);
                float rimPool = SmoothStep(0.0f, 0.045f, dL) * SmoothStep(0.0f, 0.045f, dR)
                              * SmoothStep(0.0f, 0.045f, dB) * SmoothStep(0.0f, 0.045f, dT);
                float rimShadow = Mathf.Lerp(0.82f, 1.0f, rimPool);
                float shade = (0.82f + 0.18f * (cloud * 0.65f + grain * 0.35f)) * rimShadow;

                byte rgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                byte aByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                pixels[py * CardSize + px] = new Color32(rgb, rgb, rgb, aByte);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        SaveAndImportSprite(tex, CardAssetPath, new Vector4(48f, 48f, 48f, 48f), maxSize: 512);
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
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Hash1D(int n)
    {
        n = (n << 13) ^ n;
        int m = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
        return 1f - m / 1073741824f;
    }

    private static float Noise2D(float x, float y)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx);
        float uy = fy * fy * (3f - 2f * fy);

        float n00 = Hash1D(ix + iy * 57) * 0.5f + 0.5f;
        float n10 = Hash1D(ix + 1 + iy * 57) * 0.5f + 0.5f;
        float n01 = Hash1D(ix + (iy + 1) * 57) * 0.5f + 0.5f;
        float n11 = Hash1D(ix + 1 + (iy + 1) * 57) * 0.5f + 0.5f;

        return Mathf.Lerp(Mathf.Lerp(n00, n10, ux), Mathf.Lerp(n01, n11, ux), uy);
    }

    private static float Fbm1D(float x)
    {
        float sum = 0f;
        float amp = 0.55f;
        float freq = 1f;
        for (int o = 0; o < 4; o++)
        {
            sum += amp * Noise2D(x * freq, 0.37f);
            freq *= 2.07f;
            amp *= 0.5f;
        }
        return Mathf.Clamp01(sum / 1.03125f);
    }

    private static float Fbm2D(float x, float y)
    {
        float sum = 0f;
        float amp = 0.55f;
        float freq = 1f;
        for (int o = 0; o < 3; o++)
        {
            sum += amp * Noise2D(x * freq, y * freq);
            freq *= 2.13f;
            amp *= 0.5f;
        }
        return Mathf.Clamp01(sum / 0.9625f);
    }
}
