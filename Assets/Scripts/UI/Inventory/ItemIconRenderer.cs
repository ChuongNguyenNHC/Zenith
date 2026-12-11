using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders authentic Ink & Ember item and upgrade stone artwork (loaded from Resources/UI/Icons)
/// across HUD quick slots, InventoryPanelUI, LootToastUI, and LootChest 3D reveals, with
/// procedural geometric fallbacks if a sprite asset is unavailable.
/// </summary>
public static class ItemIconRenderer
{
    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
    private static readonly Color Bone = new Color(0.937f, 0.914f, 0.867f, 1f);
    private static readonly Color Gold = new Color(0.898f, 0.663f, 0.235f, 1f);
    private static readonly Color GoldBright = new Color(1.00f, 0.86f, 0.45f, 1f);
    private static readonly Color Bronze = new Color(0.690f, 0.505f, 0.305f, 1f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1f);
    private static readonly Color VermilionBright = new Color(1.00f, 0.52f, 0.34f, 1f);
    private static readonly Color Jade = new Color(0.360f, 0.820f, 0.560f, 1f);
    private static readonly Color JadeDark = new Color(0.160f, 0.440f, 0.300f, 1f);
    private static readonly Color CyanMist = new Color(0.420f, 0.860f, 0.960f, 1f);
    private static readonly Color SlateSteel = new Color(0.76f, 0.80f, 0.84f, 1f);
    private static readonly Color Ink = new Color(0.055f, 0.050f, 0.062f, 1f);

    private static Sprite TryLoadIconSprite(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath)) return null;
        if (SpriteCache.TryGetValue(resourcePath, out Sprite cached) && cached != null)
            return cached;

        Sprite loaded = Resources.Load<Sprite>(resourcePath);
        if (loaded != null)
            SpriteCache[resourcePath] = loaded;
        return loaded;
    }

    private static void BuildSpriteIcon(RectTransform parent, string name, Sprite sprite)
    {
        var img = MakePart(parent, name, Color.white, Vector2.zero, new Vector2(0.92f, 0.92f));
        img.sprite = sprite;
        img.preserveAspect = true;
    }

    public static void BuildGoldIcon(RectTransform parent, Sprite sunCoinSprite)
    {
        if (sunCoinSprite != null)
        {
            // Soft forged-gold radial-style halo behind dark antique SunCoin sprite so it clearly gleams
            MakePart(parent, "CoinGlowA", new Color(1.0f, 0.78f, 0.28f, 0.24f), Vector2.zero, new Vector2(0.82f, 0.82f), 45f);
            MakePart(parent, "CoinGlowB", new Color(1.0f, 0.84f, 0.36f, 0.22f), Vector2.zero, new Vector2(0.76f, 0.76f), 0f);
            var img = MakePart(parent, "SunCoin", new Color(1.0f, 0.96f, 0.86f, 1f), Vector2.zero, new Vector2(0.86f, 0.86f));
            img.sprite = sunCoinSprite;
            img.preserveAspect = true;
            return;
        }

        // Stylized ancient square-hole forged gold coin
        MakePart(parent, "CoinOuter", Gold, Vector2.zero, new Vector2(0.62f, 0.62f), 45f);
        MakePart(parent, "CoinOuter2", Gold, Vector2.zero, new Vector2(0.62f, 0.62f), 0f);
        MakePart(parent, "CoinRim", GoldBright, Vector2.zero, new Vector2(0.48f, 0.48f), 45f);
        MakePart(parent, "CoinHole", Ink, Vector2.zero, new Vector2(0.18f, 0.18f), 0f);
    }

    public static void BuildStoneIcon(RectTransform parent, int tier)
    {
        string path = tier switch
        {
            2 => "UI/Icons/Icon_Stone_Tier2",
            3 => "UI/Icons/Icon_Stone_Tier3",
            _ => "UI/Icons/Icon_Stone_Tier1",
        };
        Sprite sprite = TryLoadIconSprite(path);
        if (sprite != null)
        {
            BuildSpriteIcon(parent, $"StoneArt_T{tier}", sprite);
            return;
        }

        Color primary, highlight, deep;
        switch (tier)
        {
            case 2:
                primary = Vermilion;
                highlight = VermilionBright;
                deep = new Color(0.45f, 0.10f, 0.07f, 1f);
                break;
            case 3:
                primary = Gold;
                highlight = GoldBright;
                deep = new Color(0.48f, 0.32f, 0.09f, 1f);
                break;
            default:
                primary = new Color(0.78f, 0.77f, 0.74f, 1f);
                highlight = Color.white;
                deep = new Color(0.32f, 0.33f, 0.36f, 1f);
                break;
        }

        // Side shards for higher tiers so Tier I / II / III read distinctly at a glance
        if (tier >= 2)
        {
            MakePart(parent, "ShardL", deep, new Vector2(-0.20f, -0.06f), new Vector2(0.22f, 0.36f), 20f);
            MakePart(parent, "ShardR", deep, new Vector2(0.20f, -0.06f), new Vector2(0.22f, 0.36f), -20f);
        }
        if (tier >= 3)
        {
            MakePart(parent, "Halo", new Color(Gold.r, Gold.g, Gold.b, 0.30f), Vector2.zero, new Vector2(0.72f, 0.72f), 45f);
            MakePart(parent, "SparkT", GoldBright, new Vector2(0f, 0.34f), new Vector2(0.10f, 0.10f), 45f);
        }

        // Main faceted crystal core
        MakePart(parent, "CrystalBase", deep, new Vector2(0.02f, -0.03f), new Vector2(0.42f, 0.56f), 45f);
        MakePart(parent, "CrystalBody", primary, Vector2.zero, new Vector2(0.38f, 0.52f), 45f);
        MakePart(parent, "CrystalFacet", highlight, new Vector2(-0.06f, 0.08f), new Vector2(0.18f, 0.26f), 45f);
    }

    public static void BuildConsumableIcon(RectTransform parent, int slotIndex)
    {
        string path = slotIndex switch
        {
            0 => "UI/Icons/Icon_Item_Poultice",
            1 => "UI/Icons/Icon_Item_FocusTea",
            2 => "UI/Icons/Icon_Item_IronTonic",
            _ => "UI/Icons/Icon_Item_Kunai",
        };
        Sprite sprite = TryLoadIconSprite(path);
        if (sprite != null)
        {
            BuildSpriteIcon(parent, $"ConsumableArt_{slotIndex}", sprite);
            return;
        }

        switch (slotIndex)
        {
            case 0: // Herbal Poultice — Jade medicine gourd + bright cross emblem
                MakePart(parent, "Cork", Bronze, new Vector2(0f, 0.30f), new Vector2(0.16f, 0.11f));
                MakePart(parent, "Neck", JadeDark, new Vector2(0f, 0.19f), new Vector2(0.22f, 0.14f));
                MakePart(parent, "BodyShadow", JadeDark, new Vector2(0f, -0.08f), new Vector2(0.56f, 0.50f), 45f);
                MakePart(parent, "Body", Jade, new Vector2(0f, -0.08f), new Vector2(0.48f, 0.44f), 45f);
                MakePart(parent, "Band", Gold, new Vector2(0f, 0.13f), new Vector2(0.28f, 0.055f));
                MakePart(parent, "CrossV", Bone, new Vector2(0f, -0.08f), new Vector2(0.09f, 0.28f));
                MakePart(parent, "CrossH", Bone, new Vector2(0f, -0.08f), new Vector2(0.28f, 0.09f));
                break;

            case 1: // Focus Tea — Celadon teacup + glowing cyan/gold steam wisps
                MakePart(parent, "SteamL", CyanMist, new Vector2(-0.12f, 0.20f), new Vector2(0.06f, 0.22f), -12f);
                MakePart(parent, "SteamM", GoldBright, new Vector2(0f, 0.24f), new Vector2(0.065f, 0.26f), 8f);
                MakePart(parent, "SteamR", CyanMist, new Vector2(0.12f, 0.19f), new Vector2(0.06f, 0.20f), -10f);
                MakePart(parent, "Rim", Gold, new Vector2(0f, 0.03f), new Vector2(0.62f, 0.08f));
                MakePart(parent, "Cup", new Color(0.22f, 0.54f, 0.62f, 1f), new Vector2(0f, -0.10f), new Vector2(0.54f, 0.24f));
                MakePart(parent, "CupBase", new Color(0.14f, 0.34f, 0.40f, 1f), new Vector2(0f, -0.22f), new Vector2(0.38f, 0.10f));
                MakePart(parent, "Saucer", Bronze, new Vector2(0f, -0.28f), new Vector2(0.64f, 0.06f));
                break;

            case 2: // Iron Skin Tonic — Armored bronze/gold beveled shield + ember diamond
                MakePart(parent, "ShieldOuter", Gold, new Vector2(0f, 0.01f), new Vector2(0.58f, 0.64f));
                MakePart(parent, "ShieldTip", Gold, new Vector2(0f, -0.18f), new Vector2(0.38f, 0.38f), 45f);
                MakePart(parent, "ShieldInner", new Color(0.24f, 0.18f, 0.14f, 1f), new Vector2(0f, 0.02f), new Vector2(0.46f, 0.50f));
                MakePart(parent, "ShieldInnerTip", new Color(0.24f, 0.18f, 0.14f, 1f), new Vector2(0f, -0.14f), new Vector2(0.28f, 0.28f), 45f);
                MakePart(parent, "EmberCore", GoldBright, new Vector2(0f, 0.0f), new Vector2(0.20f, 0.26f), 45f);
                MakePart(parent, "EmberInner", Vermilion, new Vector2(0f, 0.0f), new Vector2(0.11f, 0.15f), 45f);
                break;

            default: // Throwing Kunai — Angled bone-silver blade + crimson grip + ring
                MakePart(parent, "BladeBack", new Color(0.46f, 0.50f, 0.55f, 1f), new Vector2(0.10f, 0.10f), new Vector2(0.24f, 0.46f), -45f);
                MakePart(parent, "BladeEdge", SlateSteel, new Vector2(0.13f, 0.13f), new Vector2(0.18f, 0.42f), -45f);
                MakePart(parent, "BladeSpine", Color.white, new Vector2(0.14f, 0.14f), new Vector2(0.045f, 0.40f), -45f);
                MakePart(parent, "Guard", Gold, new Vector2(-0.07f, -0.07f), new Vector2(0.24f, 0.06f), -45f);
                MakePart(parent, "Grip", Vermilion, new Vector2(-0.18f, -0.18f), new Vector2(0.09f, 0.24f), -45f);
                MakePart(parent, "RingOuter", Gold, new Vector2(-0.29f, -0.29f), new Vector2(0.17f, 0.17f), 45f);
                MakePart(parent, "RingHole", Ink, new Vector2(-0.29f, -0.29f), new Vector2(0.08f, 0.08f), 45f);
                break;
        }
    }

    public static Color GetConsumableAccent(int slotIndex)
    {
        switch (slotIndex)
        {
            case 0: return Jade;
            case 1: return CyanMist;
            case 2: return Gold;
            default: return VermilionBright;
        }
    }

    public static string GetConsumableShortName(int slotIndex)
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        switch (slotIndex)
        {
            case 0: return isEn ? "Poultice" : "Thuốc hồi";
            case 1: return isEn ? "Focus Tea" : "Trà tâm";
            case 2: return isEn ? "Iron Tonic" : "Hộ thân";
            default: return isEn ? "Kunai" : "Phi tiêu";
        }
    }

    private static Image MakePart(RectTransform parent, string name, Color color, Vector2 normCenter, Vector2 normSize, float rotZ = 0f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        Vector2 half = normSize * 0.5f;
        Vector2 c = new Vector2(0.5f + normCenter.x, 0.5f + normCenter.y);
        rt.anchorMin = c - half;
        rt.anchorMax = c + half;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);

        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}
