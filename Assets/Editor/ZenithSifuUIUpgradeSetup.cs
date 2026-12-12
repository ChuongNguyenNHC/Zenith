using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// One-command SIFU-inspired UI & Typography Upgrade pipeline:
/// 1. Builds crisp BarlowCondensed-ExtraBold SDF font asset (full Vietnamese + ASCII dynamic atlas)
///    and attaches BeVietnamPro-SemiBold SDF as fallback.
/// 2. Regenerates crisp, zero-blur architectural UI textures (UI_Inventory_InkBrushBg & UI_Inventory_InkCard).
/// 3. Replaces ALL legacy CormorantGaramond-Bold SDF references across every scene & UI prefab
///    with BarlowCondensed-ExtraBold SDF and firms up modal overlay backdrops (zero washed-out blur).
/// </summary>
public static class ZenithSifuUIUpgradeSetup
{
    private const string FontDir = "Assets/UI/Fonts/";
    private const string DisplayFontName = "BarlowCondensed-ExtraBold";
    private const string BodyFontName = "BeVietnamPro-SemiBold";
    private const string LegacyFontName = "CormorantGaramond-Bold";

    private static readonly string[] TargetScenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/ZenithUnity.unity",
        "Assets/Scenes/Stage1_MountainForest.unity",
        "Assets/Scenes/Stage2_SunburnRidge.unity",
        "Assets/Scenes/LavaBossArena.unity",
    };

    [MenuItem("Zenith/Apply SIFU UI & Typography Upgrade (All Scenes)")]
    public static void RunMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        RunFromCli();
    }

    public static void RunFromCli()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1. Build crisp BarlowCondensed-ExtraBold SDF + ensure BeVietnamPro-SemiBold SDF fallback
        TMP_FontAsset bodyFont = EnsureFontAsset(BodyFontName);
        TMP_FontAsset displayFont = EnsureFontAsset(DisplayFontName);
        if (displayFont == null)
        {
            throw new InvalidOperationException("Failed to create or load BarlowCondensed-ExtraBold SDF font asset.");
        }

        if (bodyFont != null)
        {
            displayFont.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!displayFont.fallbackFontAssetTable.Contains(bodyFont))
            {
                displayFont.fallbackFontAssetTable.Add(bodyFont);
            }
            EditorUtility.SetDirty(displayFont);
        }

        // 2. Regenerate crisp, non-blurry architectural background & card textures
        InventoryInkBgGenerator.Generate();

        // 3. Upgrade all UI prefabs (PauseMenu, SettingsPanel, MenuButton, etc.)
        int prefabSwaps = UpgradeAllPrefabs(displayFont, bodyFont);

        // 4. Upgrade every campaign scene (re-wire all legacy CormorantGaramond refs -> BarlowCondensed-ExtraBold)
        int sceneSwaps = 0;
        var prevSetup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (string scenePath in TargetScenes)
            {
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int swaps = UpgradeLoadedSceneFontsAndBackdrops(displayFont, bodyFont);
                sceneSwaps += swaps;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"[ZenithSifuUIUpgradeSetup] Upgraded '{scenePath}': {swaps} font/UI updates.");
            }
        }
        finally
        {
            if (!Application.isBatchMode && prevSetup != null && prevSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(prevSetup);
            }
        }

        // 5. Re-run audio setup across all 5 scenes so new organic foley OGGs + cleaned MP3s are cleanly wired
        ZenithAudioSetup.Run();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ZenithSifuUIUpgradeSetup] COMPLETE: Prefab swaps={prefabSwaps}, Scene swaps={sceneSwaps}.");
    }

    private static TMP_FontAsset EnsureFontAsset(string baseName)
    {
        string assetPath = FontDir + baseName + " SDF.asset";
        string ttfPath = FontDir + baseName + ".ttf";
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (font == null)
        {
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                Debug.LogError("[ZenithSifuUIUpgradeSetup] Missing source TTF: " + ttfPath);
                return null;
            }

            font = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                samplingPointSize: 64,
                atlasPadding: 7,
                renderMode: GlyphRenderMode.SDFAA,
                atlasWidth: 1024,
                atlasHeight: 1024,
                atlasPopulationMode: AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);
            font.name = baseName + " SDF";
            AssetDatabase.CreateAsset(font, assetPath);
            if (font.material != null) AssetDatabase.AddObjectToAsset(font.material, font);
            if (font.atlasTexture != null) AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
        }

        var so = new SerializedObject(font);
        var getFeatures = so.FindProperty("m_GetFontFeatures");
        if (getFeatures != null) getFeatures.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(font);
        return font;
    }

    private static int UpgradeAllPrefabs(TMP_FontAsset displayFont, TMP_FontAsset bodyFont)
    {
        int totalSwaps = 0;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/UI", "Assets/Prefabs" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int swaps = UpgradeHierarchy(root, displayFont, bodyFont);
                if (swaps > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    totalSwaps += swaps;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        return totalSwaps;
    }

    private static int UpgradeLoadedSceneFontsAndBackdrops(TMP_FontAsset displayFont, TMP_FontAsset bodyFont)
    {
        int totalSwaps = 0;
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            totalSwaps += UpgradeHierarchy(roots[i], displayFont, bodyFont);
        }
        return totalSwaps;
    }

    private static int UpgradeHierarchy(GameObject root, TMP_FontAsset displayFont, TMP_FontAsset bodyFont)
    {
        int swaps = 0;

        // 1. Replace legacy CormorantGaramond on all TMP_Text components
        var texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text t = texts[i];
            if (t == null) continue;
            if (t.font != null && t.font.name.Contains(LegacyFontName))
            {
                t.font = displayFont;
                EditorUtility.SetDirty(t);
                swaps++;
            }
        }

        // 2. Replace serialized TMP_FontAsset fields referencing CormorantGaramond on any MonoBehaviour
        var mbs = root.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < mbs.Length; i++)
        {
            MonoBehaviour mb = mbs[i];
            if (mb == null) continue;
            var so = new SerializedObject(mb);
            SerializedProperty prop = so.GetIterator();
            bool dirty = false;
            while (prop.NextVisible(true))
            {
                if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                    prop.objectReferenceValue is TMP_FontAsset fontRef &&
                    fontRef.name.Contains(LegacyFontName))
                {
                    prop.objectReferenceValue = displayFont;
                    dirty = true;
                    swaps++;
                }
            }
            if (dirty)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mb);
            }
        }

        // 3. Firm up PauseMenu & SettingsPanel modal scrims so world noise never bleeds through
        var images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img == null) continue;
            string n = img.gameObject.name;
            if ((n.Equals("PauseMenu", StringComparison.OrdinalIgnoreCase) ||
                 n.Equals("Backdrop", StringComparison.OrdinalIgnoreCase) ||
                 n.Equals("Dim", StringComparison.OrdinalIgnoreCase) ||
                 n.Equals("Scrim", StringComparison.OrdinalIgnoreCase)) &&
                img.color.r < 0.12f && img.color.g < 0.12f && img.color.b < 0.14f && img.color.a > 0.2f && img.color.a < 0.90f)
            {
                img.color = ZenithInkTheme.InkBackdrop;
                EditorUtility.SetDirty(img);
                swaps++;
            }
        }

        return swaps;
    }
}
