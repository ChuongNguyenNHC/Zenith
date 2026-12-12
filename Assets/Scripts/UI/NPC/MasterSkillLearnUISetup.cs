#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor utility inside Assets/Scripts/UI/ that wires MasterSkillLearnUI and its
/// Ink & Ember design assets onto RiggedSuFu in Assets/ZenithUnity.unity.
/// </summary>
[InitializeOnLoad]
public static class MasterSkillLearnUISetup
{
    private const string TrainingScenePath = "Assets/ZenithUnity.unity";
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
    private const string InkWipeMatPath = "Assets/UI/Materials/InkWipe.mat";

    static MasterSkillLearnUISetup()
    {
        EditorApplication.delayCall += EnsureWiredInOpenTrainingScene;
    }

    private static void EnsureWiredInOpenTrainingScene()
    {
        if (Application.isBatchMode || Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene active = SceneManager.GetActiveScene();
        if (active.path != TrainingScenePath) return;

        GameObject sufu = GameObject.Find("RiggedSuFu");
        if (sufu == null) return;
        if (sufu.GetComponent<MasterSkillLearnUI>() != null) return;

        WireInActiveScene();
    }

    [MenuItem("Zenith/Wire Master Skill Learn UI")]
    public static void WireMenu()
    {
        WireInActiveScene();
    }

    public static MasterSkillLearnUI WireInActiveScene()
    {
        GameObject sufu = GameObject.Find("RiggedSuFu");
        if (sufu == null)
        {
            Debug.LogWarning("[MasterSkillLearnUISetup] Could not find 'RiggedSuFu' in the active scene.");
            return null;
        }

        MasterSkillLearnUI skillUi = sufu.GetComponent<MasterSkillLearnUI>();
        if (skillUi == null)
        {
            skillUi = sufu.AddComponent<MasterSkillLearnUI>();
        }

        TMP_FontAsset headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        TMP_FontAsset bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        Sprite panelBevel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelBevelSpritePath);
        Sprite skewFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        Sprite skewMask = AssetDatabase.LoadAssetAtPath<Sprite>(SkewMaskSpritePath);
        Sprite brushDivider = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerSpritePath);
        Sprite brushHover = AssetDatabase.LoadAssetAtPath<Sprite>(BrushHoverSpritePath);
        Sprite sealVermilion = AssetDatabase.LoadAssetAtPath<Sprite>(SealVermilionSpritePath);
        Sprite sealMask = AssetDatabase.LoadAssetAtPath<Sprite>(SealMaskSpritePath);
        Sprite vignette = AssetDatabase.LoadAssetAtPath<Sprite>(VignetteSpritePath);
        Sprite sunCoin = AssetDatabase.LoadAssetAtPath<Sprite>(SunCoinSpritePath);
        Sprite emberGlow = AssetDatabase.LoadAssetAtPath<Sprite>(EmberGlowSpritePath);
        Sprite keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        Material inkWipe = AssetDatabase.LoadAssetAtPath<Material>(InkWipeMatPath);

        skillUi.ConfigureAssets(
            headerFont, bodyFont, panelBevel, skewFrame, skewMask,
            brushDivider, brushHover, sealVermilion, sealMask,
            vignette, sunCoin, emberGlow, keycap, inkWipe);

        EditorUtility.SetDirty(skillUi);
        EditorUtility.SetDirty(sufu);
        EditorSceneManager.MarkSceneDirty(sufu.scene);
        Debug.Log("[MasterSkillLearnUISetup] Wired MasterSkillLearnUI onto RiggedSuFu.");
        return skillUi;
    }
}
#endif
