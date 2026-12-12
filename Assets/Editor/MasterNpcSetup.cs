using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Wires MasterNpcInteractable and Ink & Ember UI assets onto RiggedSuFu in the active scene.
/// </summary>
public static class MasterNpcSetup
{
    private const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    private const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    private const string PanelBevelSpritePath = "Assets/UI/Art/UI_Panel_BevelFrame.png";
    private const string KeycapSpritePath = "Assets/UI/Art/UI_Keycap_Frame.png";
    private const string SkewFrameSpritePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    private const string SkewMaskSpritePath = "Assets/UI/Art/UI_Button_SkewMask.png";
    private const string BrushDividerSpritePath = "Assets/UI/Art/UI_Brush_Divider.png";
    private const string BrushHoverSpritePath = "Assets/UI/Art/UI_Brush_Hover.png";
    private const string SealVermilionSpritePath = "Assets/UI/Art/UI_Seal_Vermilion.png";
    private const string SealMaskSpritePath = "Assets/UI/Art/UI_Seal_Mask.png";
    private const string VignetteSpritePath = "Assets/UI/Art/UI_Vignette_Ink.png";
    private const string SunCoinSpritePath = "Assets/UI/Art/Icon_SunCoin.png";
    private const string EmberGlowSpritePath = "Assets/UI/Art/FX_Ember_SoftDot.png";

    private static readonly string[] PlaceholderArtworkPaths =
    {
        "Assets/UI/Art/Accessories/Art_Placeholder_Pendant.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Bracer.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Beads.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Sigil.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Ring.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Gourd.png",
        "Assets/UI/Art/Accessories/Art_Relic_JadeSunFan.png",
        "Assets/UI/Art/Accessories/Art_Relic_SolarCrownRing.png"
    };

    [MenuItem("Zenith/Setup Master NPC (SuFu)")]
    public static void SetupMasterNpcMenu()
    {
        SetupInOpenScene();
    }

    public static MasterNpcInteractable SetupInOpenScene()
    {
        GameObject sufu = GameObject.Find("RiggedSuFu");
        if (sufu == null)
        {
            Debug.LogError("[MasterNpcSetup] Could not find GameObject 'RiggedSuFu' in the active scene.");
            return null;
        }

        MasterNpcInteractable npc = sufu.GetComponent<MasterNpcInteractable>();
        if (npc == null)
        {
            npc = sufu.AddComponent<MasterNpcInteractable>();
        }

        MasterNpcDialogueUI dialogue = sufu.GetComponent<MasterNpcDialogueUI>();
        if (dialogue == null)
        {
            dialogue = sufu.AddComponent<MasterNpcDialogueUI>();
        }

        AccessoryUpgradeUI upgradeUI = sufu.GetComponent<AccessoryUpgradeUI>();
        if (upgradeUI == null)
        {
            upgradeUI = sufu.AddComponent<AccessoryUpgradeUI>();
        }

        TMP_FontAsset headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        TMP_FontAsset bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        Sprite panelBevel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelBevelSpritePath);
        Sprite keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        Sprite skewFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        Sprite skewMask = AssetDatabase.LoadAssetAtPath<Sprite>(SkewMaskSpritePath);
        Sprite brushDivider = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerSpritePath);
        Sprite brushHover = AssetDatabase.LoadAssetAtPath<Sprite>(BrushHoverSpritePath);
        Sprite sealVermilion = AssetDatabase.LoadAssetAtPath<Sprite>(SealVermilionSpritePath);
        Sprite sealMask = AssetDatabase.LoadAssetAtPath<Sprite>(SealMaskSpritePath);
        Sprite vignette = AssetDatabase.LoadAssetAtPath<Sprite>(VignetteSpritePath);
        Sprite sunCoin = AssetDatabase.LoadAssetAtPath<Sprite>(SunCoinSpritePath);
        Sprite emberGlow = AssetDatabase.LoadAssetAtPath<Sprite>(EmberGlowSpritePath);
        Sprite[] accessoryArtworks = new Sprite[PlaceholderArtworkPaths.Length];
        for (int i = 0; i < PlaceholderArtworkPaths.Length; i++)
        {
            accessoryArtworks[i] = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderArtworkPaths[i]);
        }

        npc.ConfigureAssets(headerFont, bodyFont, keycap, skewFrame, skewMask, brushDivider);
        dialogue.ConfigureAssets(headerFont, bodyFont, panelBevel, skewFrame, skewMask, brushDivider, sealVermilion, keycap);
        upgradeUI.ConfigureAssets(headerFont, bodyFont, panelBevel, skewFrame, skewMask, brushDivider, brushHover, sealVermilion, sealMask, vignette, sunCoin, emberGlow, accessoryArtworks);

        EditorUtility.SetDirty(npc);
        EditorUtility.SetDirty(dialogue);
        EditorUtility.SetDirty(upgradeUI);
        EditorUtility.SetDirty(sufu);

        Debug.Log("[MasterNpcSetup] Configured MasterNpcInteractable, MasterNpcDialogueUI, and AccessoryUpgradeUI on RiggedSuFu.");
        return npc;
    }
}
