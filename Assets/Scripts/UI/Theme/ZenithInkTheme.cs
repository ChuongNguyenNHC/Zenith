using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Shared SIFU-inspired stark martial-arts UI design tokens, crisp solid architectural card sprites,
/// and runtime TMP font resolvers (BarlowCondensed-ExtraBold display + BeVietnamPro-SemiBold body).
/// Eliminates blurry translucent ink smears and spindly fantasy serif fonts.
/// </summary>
public static class ZenithInkTheme
{
    public const string DisplayFontName = "BarlowCondensed-ExtraBold SDF";
    public const string DisplayFontAssetPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    public const string BodyFontName = "BeVietnamPro-SemiBold SDF";
    public const string BodyFontAssetPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";

    // High-contrast matte architectural palette (opaque, sharp, zero blurry bleed-through)
    public static readonly Color ObsidianPanel = new Color(17f / 255f, 18f / 255f, 21f / 255f, 0.99f);
    public static readonly Color ObsidianSurface = new Color(26f / 255f, 28f / 255f, 33f / 255f, 0.99f);
    public static readonly Color ObsidianSlot = new Color(21f / 255f, 22f / 255f, 26f / 255f, 0.99f);
    public static readonly Color ObsidianSelected = new Color(44f / 255f, 25f / 255f, 27f / 255f, 1.00f);
    public static readonly Color ObsidianRow = new Color(23f / 255f, 24f / 255f, 29f / 255f, 0.98f);
    public static readonly Color InkBackdrop = new Color(8f / 255f, 9f / 255f, 11f / 255f, 0.94f);
    public static readonly Color InkRimSubtle = new Color(242f / 255f, 237f / 255f, 228f / 255f, 0.16f);
    public static readonly Color InkRimActive = new Color(214f / 255f, 43f / 255f, 34f / 255f, 0.96f);
    public static readonly Color InkEdge = new Color(0.03f, 0.032f, 0.04f, 0.98f);
    public static readonly Color InkBorderSubtle = new Color(242f / 255f, 237f / 255f, 228f / 255f, 0.16f);

    public static readonly Color BoneIvory = new Color(242f / 255f, 237f / 255f, 228f / 255f, 1f);
    public static readonly Color SoftBone = new Color(0.80f, 0.78f, 0.74f, 1f);
    public static readonly Color AshMuted = new Color(0.60f, 0.58f, 0.54f, 1f);
    public static readonly Color DimBone = new Color(0.46f, 0.44f, 0.41f, 1f);
    public static readonly Color Vermilion = new Color(214f / 255f, 43f / 255f, 34f / 255f, 1f);
    public static readonly Color Crimson = new Color(0.80f, 0.16f, 0.13f, 1f);
    public static readonly Color CinderWhite = new Color(1f, 0.98f, 0.94f, 1f);
    public static readonly Color Jade = new Color(0.32f, 0.84f, 0.56f, 1f);
    public static readonly Color CyanQi = new Color(0.34f, 0.88f, 0.98f, 1f);

    public const string HexBone = "#F2EDE4";
    public const string HexVermilion = "#D62B22";
    public const string HexAsh = "#99948A";
    public const string HexJade = "#52D68F";
    public const string HexCinder = "#FFFAF0";

    private static TMP_FontAsset cachedHeaderFont;
    private static TMP_FontAsset cachedBodyFont;
    private static Sprite cachedSolidSprite;
    private static Sprite cachedProceduralInkCardSprite;
    private static Sprite cachedTornPaperCardSprite;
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
                if (cachedHeaderFont == null && f.name.Contains("BarlowCondensed"))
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
            cachedBodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontAssetPath);
        }
        if (cachedHeaderFont == null)
        {
            cachedHeaderFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DisplayFontAssetPath);
        }
#endif

        if (bodyFont == null)
        {
            bodyFont = cachedBodyFont != null ? cachedBodyFont : TMP_Settings.defaultFontAsset;
        }

        // Automatically upgrade any legacy serialized CormorantGaramond reference to BarlowCondensed-ExtraBold!
        if (headerFont == null || headerFont.name.Contains("CormorantGaramond"))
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

    private static float TornEdgeNoise1D(float p, float seed)
    {
        float n1 = Mathf.PerlinNoise(p * 0.22f + seed, seed * 0.37f);
        float n2 = Mathf.PerlinNoise(p * 0.58f + seed * 1.9f, seed * 0.73f);
        float n3 = Mathf.PerlinNoise(p * 1.35f + seed * 3.1f, seed * 1.13f);
        return n1 * 0.50f + n2 * 0.32f + n3 * 0.18f;
    }

    public static Sprite GetTornPaperCardSprite()
    {
        if (cachedTornPaperCardSprite != null) return cachedTornPaperCardSprite;
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float leftTear = 1.5f + TornEdgeNoise1D(y, 11.3f) * 4.5f;
            float rightTear = 1.5f + TornEdgeNoise1D(y, 27.7f) * 4.5f;
            for (int x = 0; x < sz; x++)
            {
                float bottomTear = 1.5f + TornEdgeNoise1D(x, 43.1f) * 4.5f;
                float topTear = 1.5f + TornEdgeNoise1D(x, 61.9f) * 4.5f;

                float dLeft = x - leftTear;
                float dRight = (sz - 1 - x) - rightTear;
                float dBottom = y - bottomTear;
                float dTop = (sz - 1 - y) - topTear;

                float minDist = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBottom, dTop));
                float alpha = Mathf.Clamp01((minDist + 0.75f) / 1.5f);

                float grain = Mathf.PerlinNoise(x * 0.14f + 5.2f, y * 0.14f + 9.8f);
                byte lum = (byte)Mathf.RoundToInt(Mathf.Lerp(234f, 255f, grain));
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * sz + x] = new Color32(lum, lum, lum, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        cachedTornPaperCardSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, sz, sz),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(18f, 18f, 18f, 18f));
        cachedTornPaperCardSprite.name = "ZenithTornPaperCard";
        return cachedTornPaperCardSprite;
    }

    public static void ApplyTornPaperCard(Image img, Color tint)
    {
        if (img == null) return;
        img.sprite = GetTornPaperCardSprite();
        img.color = tint;
        img.type = Image.Type.Sliced;
    }

    public static Image AddInkSplashAccent(RectTransform parent, Color accentColor, float width = 4f)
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
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(width, 0f);
        return accent;
    }

    private static Sprite GetProceduralInkCardSprite()
    {
        if (cachedProceduralInkCardSprite != null) return cachedProceduralInkCardSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isBorder = x == 0 || x == size - 1 || y == 0 || y == size - 1;
                byte lum = isBorder ? (byte)255 : (byte)245;
                px[y * size + x] = new Color32(lum, lum, lum, 255);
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
            new Vector4(8f, 8f, 8f, 8f));
        cachedProceduralInkCardSprite.name = "UI_Inventory_InkCard_Procedural";
        return cachedProceduralInkCardSprite;
    }
}
