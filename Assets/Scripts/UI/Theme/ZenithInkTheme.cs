using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Shared Ink &amp; Ember UI design tokens, runtime font resolvers (BeVietnamPro + CormorantGaramond),
/// and ink-splash 9-slice sprite utilities. Self-contained without Assets/Resources/ assets.
/// </summary>
public static class ZenithInkTheme
{
    // Ink & Ember Palette (Zero ForgedGold borders)
    public static readonly Color ObsidianPanel = new Color(8f / 255f, 8f / 255f, 10f / 255f, 0.86f);
    public static readonly Color ObsidianSurface = new Color(12f / 255f, 12f / 255f, 16f / 255f, 0.84f);
    public static readonly Color ObsidianSlot = new Color(11f / 255f, 11f / 255f, 14f / 255f, 0.90f);
    public static readonly Color ObsidianSelected = new Color(30f / 255f, 20f / 255f, 22f / 255f, 0.94f);
    public static readonly Color ObsidianRow = new Color(10f / 255f, 10f / 255f, 13f / 255f, 0.82f);
    public static readonly Color InkBackdrop = new Color(6f / 255f, 6f / 255f, 8f / 255f, 0.78f);
    public static readonly Color InkRimSubtle = new Color(234f / 255f, 228f / 255f, 215f / 255f, 0.20f);
    public static readonly Color InkRimActive = new Color(214f / 255f, 56f / 255f, 36f / 255f, 0.88f);
    public static readonly Color InkEdge = new Color(0.02f, 0.02f, 0.025f, 0.92f);
    public static readonly Color InkBorderSubtle = new Color(1f, 1f, 1f, 0.14f);

    public static readonly Color BoneIvory = new Color(234f / 255f, 228f / 255f, 215f / 255f, 1f);
    public static readonly Color SoftBone = new Color(0.76f, 0.73f, 0.69f, 1f);
    public static readonly Color AshMuted = new Color(0.557f, 0.533f, 0.494f, 1f);
    public static readonly Color DimBone = new Color(0.45f, 0.43f, 0.40f, 1f);
    public static readonly Color Vermilion = new Color(214f / 255f, 56f / 255f, 36f / 255f, 1f);
    public static readonly Color Crimson = new Color(0.80f, 0.17f, 0.13f, 1f);
    public static readonly Color CinderWhite = new Color(1f, 0.969f, 0.918f, 1f);
    public static readonly Color Jade = new Color(0.32f, 0.84f, 0.56f, 1f);
    public static readonly Color CyanQi = new Color(0.34f, 0.88f, 0.98f, 1f);

    public const string HexBone = "#EAE4D7";
    public const string HexVermilion = "#D63824";
    public const string HexAsh = "#8E887E";
    public const string HexJade = "#66CC94";
    public const string HexCinder = "#FFF7EA";

    private static TMP_FontAsset cachedHeaderFont;
    private static TMP_FontAsset cachedBodyFont;
    private static Sprite cachedSolidSprite;
    private static Sprite cachedProceduralInkCardSprite;
    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(16);

#if UNITY_EDITOR
    private static bool registeredPlayModeCleanup;
    private static TMP_FontAsset addedFallbackInSession;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches()
    {
        cachedHeaderFont = null;
        cachedBodyFont = null;
        SpriteCache.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterRuntimeFontFallbacks()
    {
        if (!Application.isPlaying) return;

        TMP_FontAsset header = null;
        TMP_FontAsset body = null;
        ResolveFonts(ref header, ref body);

        if (body != null && TMP_Settings.instance != null)
        {
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null)
            {
                fallbacks = new List<TMP_FontAsset>();
                TMP_Settings.fallbackFontAssets = fallbacks;
            }
            if (!fallbacks.Contains(body))
            {
                fallbacks.Add(body);
#if UNITY_EDITOR
                addedFallbackInSession = body;
                if (!registeredPlayModeCleanup)
                {
                    registeredPlayModeCleanup = true;
                    EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
                }
#endif
            }
        }
    }

#if UNITY_EDITOR
    private static void HandlePlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingPlayMode && addedFallbackInSession != null)
        {
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null && fallbacks.Contains(addedFallbackInSession))
            {
                fallbacks.Remove(addedFallbackInSession);
            }
            addedFallbackInSession = null;
        }
    }
#endif

    public static TMP_FontAsset HeaderFont
    {
        get
        {
            TMP_FontAsset h = null;
            TMP_FontAsset b = null;
            ResolveFonts(ref h, ref b);
            return h;
        }
    }

    public static TMP_FontAsset BodyFont
    {
        get
        {
            TMP_FontAsset h = null;
            TMP_FontAsset b = null;
            ResolveFonts(ref h, ref b);
            return b;
        }
    }

    public static void ResolveFonts(ref TMP_FontAsset headerFont, ref TMP_FontAsset bodyFont)
    {
        if (cachedHeaderFont == null || cachedBodyFont == null)
        {
            var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                var f = loaded[i];
                if (f == null) continue;
                if (cachedHeaderFont == null && f.name.Contains("CormorantGaramond"))
                {
                    cachedHeaderFont = f;
                }
                if (cachedBodyFont == null && f.name.Contains("BeVietnamPro"))
                {
                    cachedBodyFont = f;
                }
            }
        }

#if UNITY_EDITOR
        if (cachedBodyFont == null)
        {
            cachedBodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset");
        }
        if (cachedHeaderFont == null)
        {
            cachedHeaderFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/CormorantGaramond-Bold SDF.asset");
        }
#endif

        if (bodyFont == null)
        {
            bodyFont = cachedBodyFont != null ? cachedBodyFont : TMP_Settings.defaultFontAsset;
        }
        if (headerFont == null)
        {
            headerFont = cachedHeaderFont != null ? cachedHeaderFont : bodyFont;
        }
    }

    public static void ApplyFont(TMP_Text tmp, bool heading = false)
    {
        if (tmp == null) return;
        TMP_FontAsset h = null;
        TMP_FontAsset b = null;
        ResolveFonts(ref h, ref b);
        TMP_FontAsset target = heading ? h : b;
        if (target != null)
        {
            tmp.font = target;
        }
    }

    public static Sprite GetSolidSprite()
    {
        if (cachedSolidSprite != null) return cachedSolidSprite;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var white = new Color32(255, 255, 255, 255);
        tex.SetPixels32(new[] { white, white, white, white });
        tex.Apply(false, true);
        cachedSolidSprite = Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
        cachedSolidSprite.name = "ZenithSolidWhite";
        return cachedSolidSprite;
    }

    public static Sprite GetInkCardSprite()
    {
        Sprite found = ResolveArtSprite("UI_Inventory_InkCard");
        if (found != null) return found;
        return GetProceduralInkCardSprite();
    }

    public static Sprite GetInkBrushBgSprite()
    {
        Sprite found = ResolveArtSprite("UI_Inventory_InkBrushBg");
        return found != null ? found : GetInkCardSprite();
    }

    public static Sprite GetBrushHoverSprite() => ResolveArtSprite("UI_Brush_Hover");
    public static Sprite GetBrushDividerSprite() => ResolveArtSprite("UI_Brush_Divider");
    public static Sprite GetVignetteSprite() => ResolveArtSprite("UI_Vignette_Ink");
    public static Sprite GetPanelBevelSprite() => ResolveArtSprite("UI_Panel_BevelFrame");
    public static Sprite GetSkewFrameSprite() => ResolveArtSprite("UI_Button_SkewFrame");
    public static Sprite GetSkewMaskSprite() => ResolveArtSprite("UI_Button_SkewMask");
    public static Sprite GetKeycapSprite() => ResolveArtSprite("UI_Keycap_Frame");
    public static Sprite GetSealVermilionSprite() => ResolveArtSprite("UI_Seal_Vermilion");
    public static Sprite GetSealMaskSprite() => ResolveArtSprite("UI_Seal_Mask");
    public static Sprite GetSunCoinSprite() => ResolveArtSprite("Icon_SunCoin");
    public static Sprite GetEmberGlowSprite() => ResolveArtSprite("FX_Ember_SoftDot");

    public static Sprite ResolveArtSprite(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return null;
        if (SpriteCache.TryGetValue(spriteName, out Sprite cached) && cached != null)
        {
            return cached;
        }

        var loaded = Resources.FindObjectsOfTypeAll<Sprite>();
        for (int i = 0; i < loaded.Length; i++)
        {
            var s = loaded[i];
            if (s != null && s.name == spriteName)
            {
                SpriteCache[spriteName] = s;
                return s;
            }
        }

#if UNITY_EDITOR
        var editorSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/UI/Art/{spriteName}.png");
        if (editorSprite != null)
        {
            SpriteCache[spriteName] = editorSprite;
            return editorSprite;
        }
#endif
        return null;
    }

    public static void ApplyInkCard(Image img, Color tint, bool sliced = true)
    {
        if (img == null) return;
        Sprite sp = GetInkCardSprite();
        img.sprite = sp;
        img.color = tint;
        img.type = (sliced && sp != null && sp.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
    }

    public static Image AddInkSplashAccent(RectTransform parent, Color accentColor, float width = 3f)
    {
        if (parent == null) return null;
        Transform existing = parent.Find("InkSplashAccent");
        Image accent;
        if (existing != null)
        {
            accent = existing.GetComponent<Image>() ?? existing.gameObject.AddComponent<Image>();
        }
        else
        {
            var go = new GameObject("InkSplashAccent", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            accent = go.GetComponent<Image>();
        }

        accent.color = accentColor;
        accent.sprite = GetSolidSprite();
        accent.raycastTarget = false;
        var rt = accent.rectTransform;
        rt.anchorMin = new Vector2(0f, 0.10f);
        rt.anchorMax = new Vector2(0f, 0.90f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(2f, 0f);
        rt.sizeDelta = new Vector2(width, 0f);
        return accent;
    }

    private static Sprite GetProceduralInkCardSprite()
    {
        if (cachedProceduralInkCardSprite != null) return cachedProceduralInkCardSprite;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                float n = Mathf.PerlinNoise(x * 0.14f + 11.3f, y * 0.14f + 7.7f);
                float n2 = Mathf.PerlinNoise(x * 0.31f + 3.1f, y * 0.31f + 19.4f);
                float deckle = (n * 0.65f + n2 * 0.35f - 0.5f) * 6.5f;
                float mask = Mathf.Clamp01((edge - 4.0f + deckle) / 3.0f);
                float paperGrain = 0.90f + 0.10f * n;
                byte lum = (byte)Mathf.Clamp(Mathf.RoundToInt(245f * paperGrain), 200, 255);
                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(mask * 255f), 0, 255);
                px[y * size + x] = new Color32(lum, lum, lum, alpha);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);
        cachedProceduralInkCardSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(16f, 16f, 16f, 16f));
        cachedProceduralInkCardSprite.name = "UI_Inventory_InkCard_Procedural";
        return cachedProceduralInkCardSprite;
    }
}
