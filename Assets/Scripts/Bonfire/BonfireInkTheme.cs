using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Ink & Ember visual palette, 3-tier TMP font resolver (CormorantGaramond / BeVietnamPro),
/// and 3-tier Ink Splash sprite resolver (scene cache -> Editor AssetDatabase -> procedural ink splash).
/// Strictly avoids gold/orange UI borders.
/// </summary>
public static class BonfireInkTheme
{
    public static readonly Color InkBackdrop = new Color(0.028f, 0.030f, 0.036f, 0.94f);
    public static readonly Color InkCard = new Color(0.066f, 0.070f, 0.080f, 0.99f);
    public static readonly Color InkCardHover = new Color(0.115f, 0.118f, 0.132f, 1.00f);
    public static readonly Color InkCardSelected = new Color(0.165f, 0.095f, 0.098f, 1.00f);
    public static readonly Color InkBorderSubtle = new Color(0.95f, 0.93f, 0.89f, 0.16f);
    public static readonly Color Vermilion = new Color(0.839f, 0.169f, 0.133f, 1.00f);
    public static readonly Color CrimsonWash = new Color(0.62f, 0.12f, 0.10f, 0.96f);
    public static readonly Color BoneIvory = new Color(0.949f, 0.929f, 0.894f, 1.00f);
    public static readonly Color AshMuted = new Color(0.60f, 0.58f, 0.54f, 1.00f);
    public static readonly Color JadeActive = new Color(0.32f, 0.84f, 0.56f, 1.00f);

    private static TMP_FontAsset cachedHeaderFont;
    private static TMP_FontAsset cachedBodyFont;
    private static readonly Dictionary<string, Sprite> CachedSprites = new Dictionary<string, Sprite>();
    private static Sprite proceduralInkSplashBg;
    private static Sprite proceduralInkCard;
    private static Sprite proceduralBrushDivider;
    private static Sprite proceduralSealSprite;

    public static TMP_FontAsset GetHeaderFont()
    {
        if (cachedHeaderFont != null && !cachedHeaderFont.name.Contains("CormorantGaramond")) return cachedHeaderFont;
        cachedHeaderFont = ResolveFont("BarlowCondensed-ExtraBold SDF", "BarlowCondensed",
            "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset");
        if (cachedHeaderFont == null) cachedHeaderFont = GetBodyFont();
        return cachedHeaderFont;
    }

    public static TMP_FontAsset GetBodyFont()
    {
        if (cachedBodyFont != null) return cachedBodyFont;
        cachedBodyFont = ResolveFont("BeVietnamPro-SemiBold SDF", "BeVietnamPro",
            "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset");
        if (cachedBodyFont == null) cachedBodyFont = TMP_Settings.defaultFontAsset;
        return cachedBodyFont;
    }

    public static Sprite GetInkBrushBackdropSprite() =>
        ResolveSprite("UI_Inventory_InkBrushBg", "Assets/UI/Art/UI_Inventory_InkBrushBg.png") ?? EnsureProceduralInkBackdrop();

    public static Sprite GetInkCardSprite() =>
        ResolveSprite("UI_Inventory_InkCard", "Assets/UI/Art/UI_Inventory_InkCard.png") ?? EnsureProceduralInkCard();

    public static Sprite GetBrushHoverSprite() =>
        ResolveSprite("UI_Brush_Hover", "Assets/UI/Art/UI_Brush_Hover.png") ?? EnsureProceduralBrushDivider();

    public static Sprite GetBrushDividerSprite() =>
        ResolveSprite("UI_Brush_Divider", "Assets/UI/Art/UI_Brush_Divider.png") ?? EnsureProceduralBrushDivider();

    public static Sprite GetVermilionSealSprite() =>
        ResolveSprite("UI_Seal_Vermilion", "Assets/UI/Art/UI_Seal_Vermilion.png") ?? EnsureProceduralSeal();

    public static Sprite GetKeycapSprite() =>
        ResolveSprite("UI_Keycap_Frame", "Assets/UI/Art/UI_Keycap_Frame.png") ?? EnsureProceduralInkCard();

    private static TMP_FontAsset ResolveFont(string exactName, string partialName, string editorPath)
    {
        var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null && (loaded[i].name == exactName || loaded[i].name.Contains(partialName)))
            {
                return loaded[i];
            }
        }

#if UNITY_EDITOR
        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(editorPath);
        if (asset != null) return asset;
#endif
        return null;
    }

    private static Sprite ResolveSprite(string spriteName, string editorPath)
    {
        if (CachedSprites.TryGetValue(spriteName, out Sprite cached) && cached != null)
        {
            return cached;
        }

        var loaded = Resources.FindObjectsOfTypeAll<Sprite>();
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null && loaded[i].name == spriteName)
            {
                CachedSprites[spriteName] = loaded[i];
                return loaded[i];
            }
        }

#if UNITY_EDITOR
        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(editorPath);
        if (asset != null)
        {
            CachedSprites[spriteName] = asset;
            return asset;
        }
#endif
        return null;
    }

    private static Sprite EnsureProceduralInkBackdrop()
    {
        if (proceduralInkSplashBg != null) return proceduralInkSplashBg;
        const int w = 256;
        const int h = 144;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "Bonfire_ProceduralInkSplashBg";
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float ny = (y + 0.5f) / h * 2f - 1f;
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f;
                float boxDist = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                float n = Mathf.PerlinNoise(nx * 5.2f + 11.4f, ny * 4.8f + 7.1f);
                float deckle = Mathf.Clamp01((0.96f - boxDist) * 7.5f + (n - 0.45f) * 1.1f);
                byte a = (byte)Mathf.RoundToInt(deckle * 255f);
                pixels[y * w + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        proceduralInkSplashBg = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f));
        proceduralInkSplashBg.name = "Bonfire_ProceduralInkSplashBg";
        return proceduralInkSplashBg;
    }

    private static Sprite EnsureProceduralInkCard()
    {
        if (proceduralInkCard != null) return proceduralInkCard;
        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.name = "Bonfire_ProceduralInkCard";
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[s * s];
        for (int y = 0; y < s; y++)
        {
            float ny = (y + 0.5f) / s * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = (x + 0.5f) / s * 2f - 1f;
                float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                float grain = Mathf.PerlinNoise(nx * 6.5f + 3.1f, ny * 6.5f + 8.7f);
                float alpha = Mathf.Clamp01((0.98f - edge) * 9.0f + (grain - 0.5f) * 0.6f);
                pixels[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        proceduralInkCard = Sprite.Create(tex, new Rect(0f, 0f, s, s), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
        proceduralInkCard.name = "Bonfire_ProceduralInkCard";
        return proceduralInkCard;
    }

    private static Sprite EnsureProceduralBrushDivider()
    {
        if (proceduralBrushDivider != null) return proceduralBrushDivider;
        const int w = 256;
        const int h = 16;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "Bonfire_ProceduralBrushDivider";
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float ny = (y + 0.5f) / h * 2f - 1f;
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f;
                float taperX = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(nx), 1.6f));
                float n = Mathf.PerlinNoise(nx * 9f + 2.3f, ny * 4f + 5.9f);
                float stroke = Mathf.Clamp01((taperX - Mathf.Abs(ny) * 0.85f) * (0.65f + n * 0.7f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(stroke * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        proceduralBrushDivider = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f));
        proceduralBrushDivider.name = "Bonfire_ProceduralBrushDivider";
        return proceduralBrushDivider;
    }

    private static Sprite EnsureProceduralSeal()
    {
        if (proceduralSealSprite != null) return proceduralSealSprite;
        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.name = "Bonfire_ProceduralSeal";
        var pixels = new Color32[s * s];
        for (int y = 0; y < s; y++)
        {
            float ny = (y + 0.5f) / s * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float nx = (x + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float n = Mathf.PerlinNoise(nx * 5f + 1.2f, ny * 5f + 9.4f);
                float alpha = Mathf.Clamp01((0.9f - r) * 6f + (n - 0.5f) * 0.45f);
                pixels[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        proceduralSealSprite = Sprite.Create(tex, new Rect(0f, 0f, s, s), new Vector2(0.5f, 0.5f));
        proceduralSealSprite.name = "Bonfire_ProceduralSeal";
        return proceduralSealSprite;
    }
}
