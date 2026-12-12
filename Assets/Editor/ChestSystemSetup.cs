using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Generates reusable Ink & Ember LootChest prefabs (Common / Rare / Boss) with persistent URP materials,
/// places 4 ready-to-test chests in Assets/ZenithUnity.unity (unlocking all 4 locked accessories + gold/stones/consumables),
/// and wires InventoryPanelUI + LootToastUI with Ink & Ember fonts & sprites.
/// Leaves LavaBossArena.unity completely untouched.
/// </summary>
public static class ChestSystemSetup
{
    private const string ScenePath = "Assets/ZenithUnity.unity";
    private const string PrefabDir = "Assets/Prefabs/Props";
    private const string MaterialDir = "Assets/Materials/Chests";

    private const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    private const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    private const string PanelBevelPath = "Assets/UI/Art/UI_Panel_BevelFrame.png";
    private const string KeycapPath = "Assets/UI/Art/UI_Keycap_Frame.png";
    private const string SkewFramePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    private const string BrushDividerPath = "Assets/UI/Art/UI_Brush_Divider.png";
    private const string BrushHoverPath = "Assets/UI/Art/UI_Brush_Hover.png";
    private const string InventoryInkBgPath = "Assets/UI/Art/UI_Inventory_InkBrushBg.png";
    private const string InventoryInkCardPath = "Assets/UI/Art/UI_Inventory_InkCard.png";
    private const string VignettePath = "Assets/UI/Art/UI_Vignette_Ink.png";
    private const string SunCoinPath = "Assets/UI/Art/Icon_SunCoin.png";
    private const string EmberDotPath = "Assets/UI/Art/FX_Ember_SoftDot.png";
    private const string PlayerHudFramePath = "Assets/Boss/UI/Art/UI_PlayerHUD_Frame.png";
    private const string BarFillPath = "Assets/Boss/UI/Art/UI_BossBar_Fill.png";
    private const string BarDelayPath = "Assets/Boss/UI/Art/UI_BossBar_DelayFill.png";
    private const string StructFillPath = "Assets/Boss/UI/Art/UI_BossStruct_Fill.png";
    private const string HitImpactVfxPath = "Assets/VFX/Prefabs/VFX_Combat_HitImpact.prefab";
    private const string ParryBurstVfxPath = "Assets/VFX/Prefabs/VFX_Combat_ParryBurst.prefab";

    private static readonly string[] AccessoryArtworkPaths =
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

    [MenuItem("Zenith/Setup Chests & Inventory System")]
    public static void SetupMenu()
    {
        RunSetup(saveScene: true);
    }

    public static void SetupFromBatchmode()
    {
        RunSetup(saveScene: true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ChestSystemSetup] Batchmode setup completed successfully.");
    }

    private static void RunSetup(bool saveScene)
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(PrefabDir);
        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialDir);

        TMP_FontAsset headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        TMP_FontAsset bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        Sprite panelBevel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelBevelPath);
        Sprite keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapPath);
        Sprite skewFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFramePath);
        Sprite brushDivider = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerPath);
        Sprite brushHover = AssetDatabase.LoadAssetAtPath<Sprite>(BrushHoverPath);
        Sprite inventoryInkBg = AssetDatabase.LoadAssetAtPath<Sprite>(InventoryInkBgPath);
        Sprite inventoryInkCard = AssetDatabase.LoadAssetAtPath<Sprite>(InventoryInkCardPath);
        Sprite vignette = AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
        Sprite sunCoin = AssetDatabase.LoadAssetAtPath<Sprite>(SunCoinPath);
        Sprite emberDot = AssetDatabase.LoadAssetAtPath<Sprite>(EmberDotPath);

        Sprite[] accessoryArtworks = new Sprite[AccessoryArtworkPaths.Length];
        for (int i = 0; i < AccessoryArtworkPaths.Length; i++)
        {
            accessoryArtworks[i] = AssetDatabase.LoadAssetAtPath<Sprite>(AccessoryArtworkPaths[i]);
        }

        Material particleMat = CreateOrUpdateParticleMaterial($"{MaterialDir}/Chest_EmberParticle.mat", emberDot);

        GameObject commonPrefab = BuildChestPrefab(
            $"{PrefabDir}/Chest_Common.prefab",
            "Chest_Common",
            ChestTier.Common,
            "Rương Thường",
            lockedByDefault: false,
            lockedHint: "Đang khóa",
            headerFont, bodyFont, keycap, skewFrame, brushDivider, emberDot, particleMat);

        GameObject rarePrefab = BuildChestPrefab(
            $"{PrefabDir}/Chest_Rare.prefab",
            "Chest_Rare",
            ChestTier.Rare,
            "Rương Hiếm",
            lockedByDefault: false,
            lockedHint: "Đang khóa",
            headerFont, bodyFont, keycap, skewFrame, brushDivider, emberDot, particleMat);

        BuildChestPrefab(
            $"{PrefabDir}/Chest_Boss.prefab",
            "Chest_Boss",
            ChestTier.Boss,
            "Rương Hoàng Kim",
            lockedByDefault: true,
            lockedHint: "Hạ Boss để mở khóa",
            headerFont, bodyFont, keycap, skewFrame, brushDivider, emberDot, particleMat);

        string kunaiPath = $"{PrefabDir}/Kunai_Projectile.prefab";
        BuildKunaiPrefab(
            kunaiPath,
            particleMat,
            emberDot != null ? emberDot.texture : null);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Place 4 test chests + Inventory/Toast UI into ZenithUnity.unity (never touches LavaBossArena.unity)
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        float floorY = ResolveFloorY();

        var avoidAnchors = new List<Vector3>();
        CollectAvoidAnchor("Player", avoidAnchors);
        CollectAvoidAnchor("RiggedSuFu", avoidAnchors);
        CollectAvoidAnchor("SparringOpponent", avoidAnchors);
        CollectAvoidAnchor("Dummy", avoidAnchors);
        CollectAvoidAnchor("Dummy_Left", avoidAnchors);
        CollectAvoidAnchor("Dummy_Right", avoidAnchors);

        GameObject existingRoot = GameObject.Find("ZenithLootChests");
        if (existingRoot != null) Object.DestroyImmediate(existingRoot);

        GameObject chestRoot = new GameObject("ZenithLootChests");
        chestRoot.transform.position = Vector3.zero;

        SpawnChestInstance(
            commonPrefab, chestRoot.transform,
            "Chest_Dojo_TigerBeads", "chest_dojo_tiger_beads", "Rương Bạch Hổ",
            ChestTier.Common,
            PickClearPosition(new Vector3(-7.4f, floorY, 6.4f), floorY, avoidAnchors),
            new LootPayload
            {
                gold = 1200,
                stoneTier1 = 14,
                stoneTier2 = 4,
                stoneTier3 = 0,
                herbalPoultice = 2,
                throwingKunai = 2,
                unlockAccessoryId = "tiger_beads"
            });

        SpawnChestInstance(
            commonPrefab, chestRoot.transform,
            "Chest_Dojo_ThunderRing", "chest_dojo_thunder_ring", "Rương Lôi Đình",
            ChestTier.Common,
            PickClearPosition(new Vector3(7.4f, floorY, 6.4f), floorY, avoidAnchors),
            new LootPayload
            {
                gold = 1500,
                stoneTier1 = 16,
                stoneTier2 = 6,
                stoneTier3 = 2,
                focusTea = 2,
                throwingKunai = 2,
                unlockAccessoryId = "thunder_ring"
            });

        SpawnChestInstance(
            rarePrefab, chestRoot.transform,
            "Chest_Dojo_IronGourd", "chest_dojo_iron_gourd", "Rương Thiết Mộc",
            ChestTier.Rare,
            PickClearPosition(new Vector3(-7.4f, floorY, -6.4f), floorY, avoidAnchors),
            new LootPayload
            {
                gold = 3200,
                stoneTier1 = 16,
                stoneTier2 = 14,
                stoneTier3 = 8,
                ironSkinTonic = 2,
                herbalPoultice = 1,
                unlockAccessoryId = "iron_gourd"
            });

        SpawnChestInstance(
            rarePrefab, chestRoot.transform,
            "Chest_Dojo_VoidSigil", "chest_dojo_void_sigil", "Rương Vô Cực",
            ChestTier.Rare,
            PickClearPosition(new Vector3(7.4f, floorY, -6.4f), floorY, avoidAnchors),
            new LootPayload
            {
                gold = 5500,
                stoneTier1 = 14,
                stoneTier2 = 18,
                stoneTier3 = 14,
                focusTea = 1,
                ironSkinTonic = 1,
                throwingKunai = 1,
                unlockAccessoryId = "void_sigil"
            });

        // Wire InventoryPanelUI & LootToastUI in ZenithUnity
        GameObject existingUi = GameObject.Find("ZenithInventoryUI");
        if (existingUi != null) Object.DestroyImmediate(existingUi);

        GameObject uiRoot = new GameObject("ZenithInventoryUI");
        var invUi = uiRoot.AddComponent<InventoryPanelUI>();
        invUi.ConfigureAssets(headerFont, bodyFont, panelBevel, brushDivider, vignette, sunCoin, keycap, accessoryArtworks, brushHover, inventoryInkBg, inventoryInkCard);
        var toastUi = uiRoot.AddComponent<LootToastUI>();
        toastUi.ConfigureAssets(headerFont, bodyFont, brushDivider, sunCoin, emberDot);
        var hudUi = uiRoot.AddComponent<ZenithGameplayHUD>();
        hudUi.ConfigureAssets(
            headerFont,
            bodyFont,
            sunCoin,
            brushDivider,
            emberDot,
            AssetDatabase.LoadAssetAtPath<Sprite>(PlayerHudFramePath),
            AssetDatabase.LoadAssetAtPath<Sprite>(BarFillPath),
            AssetDatabase.LoadAssetAtPath<Sprite>(BarDelayPath),
            AssetDatabase.LoadAssetAtPath<Sprite>(StructFillPath),
            vignette);
        EditorUtility.SetDirty(uiRoot);

        // Wire real Ink & Ember combat VFX prefabs, sculpted Kunai prefab, PlayerHealth & PlayerActionVFX onto Player
        var playerCtrl = Object.FindAnyObjectByType<PlayerController>();
        if (playerCtrl != null)
        {
            if (playerCtrl.GetComponent<PlayerHealth>() == null) playerCtrl.gameObject.AddComponent<PlayerHealth>();
            var actionVfx = playerCtrl.GetComponent<PlayerActionVFX>();
            if (actionVfx == null) actionVfx = playerCtrl.gameObject.AddComponent<PlayerActionVFX>();
            actionVfx.ConfigureAssets(
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Swirl.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Smoke.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Spark.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Cross.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Scorch.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Slash.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_InkSplash_Mask.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Tileable_PerlinNoise.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Ramp_InkEmber.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Art/FX_Ember_SoftDot.png"),
                AssetDatabase.LoadAssetAtPath<Mesh>("Assets/VFX/Prefabs/Mantle spiral.asset"),
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/FX_Tileable_VoronoiCracks.png"),
                AssetDatabase.LoadAssetAtPath<Mesh>("Assets/VFX/Prefabs/Swing arc.asset"));
            EditorUtility.SetDirty(actionVfx);
            var hitFx = AssetDatabase.LoadAssetAtPath<GameObject>(HitImpactVfxPath);
            var parryFx = AssetDatabase.LoadAssetAtPath<GameObject>(ParryBurstVfxPath);
            ThrowingKunaiProjectile kunaiPrefab = AssetDatabase.LoadAssetAtPath<ThrowingKunaiProjectile>(kunaiPath);
            if (kunaiPrefab == null)
            {
                var kGo = AssetDatabase.LoadAssetAtPath<GameObject>(kunaiPath);
                if (kGo != null) kunaiPrefab = kGo.GetComponent<ThrowingKunaiProjectile>();
            }
            if (kunaiPrefab == null)
            {
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(kunaiPath))
                {
                    if (obj is ThrowingKunaiProjectile tk) { kunaiPrefab = tk; break; }
                }
            }
            var soPlayer = new SerializedObject(playerCtrl);
            if (hitFx != null) soPlayer.FindProperty("hitEffect").objectReferenceValue = hitFx;
            if (parryFx != null) soPlayer.FindProperty("parryEffect").objectReferenceValue = parryFx;
            if (kunaiPrefab != null) soPlayer.FindProperty("kunaiProjectilePrefab").objectReferenceValue = kunaiPrefab;
            soPlayer.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerCtrl);
            EditorUtility.SetDirty(playerCtrl.gameObject);
            Debug.Log($"[ChestSystemSetup] Wired Player VFX: hit={hitFx != null}, parry={parryFx != null}, kunai={kunaiPrefab != null} (prop={soPlayer.FindProperty("kunaiProjectilePrefab").objectReferenceValue != null})");
        }

        // Keep demo HUD uncluttered by default (press F1 to toggle full guide/debug panels)
        var showcaseHud = Object.FindAnyObjectByType<ShowcaseHUD>();
        if (showcaseHud != null)
        {
            var soHud = new SerializedObject(showcaseHud);
            var propPanels = soHud.FindProperty("showShowcasePanels");
            if (propPanels != null) propPanels.boolValue = false;
            var propKey = soHud.FindProperty("togglePanelsKey");
            if (propKey != null) propKey.intValue = (int)UnityEngine.InputSystem.Key.F1;
            soHud.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(showcaseHud);
        }

        // Upgrade ZenithUnity's Global Volume with tasteful Ink & Ember ACES + HDR Bloom so VFX & chests glow cinematically
        ConfigureDojoPostProcessing();

        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene)
        {
            EditorSceneManager.SaveScene(scene);
        }

        Debug.Log($"[ChestSystemSetup] Generated 3 chest prefabs in {PrefabDir} and placed 4 chests + ZenithInventoryUI in {ScenePath} (floorY={floorY:F2}).");
    }

    private static void ConfigureDojoPostProcessing()
    {
        const string profilePath = "Assets/VFX/DojoVolumeProfile.asset";
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (existing != null) AssetDatabase.DeleteAsset(profilePath);

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "DojoVolumeProfile";
        AssetDatabase.CreateAsset(profile, profilePath);

        var tone = profile.Add<Tonemapping>(true);
        tone.name = "Tonemapping";
        tone.hideFlags = HideFlags.HideInHierarchy;
        tone.mode.Override(TonemappingMode.ACES);
        AssetDatabase.AddObjectToAsset(tone, profile);

        var bloom = profile.Add<Bloom>(true);
        bloom.name = "Bloom";
        bloom.hideFlags = HideFlags.HideInHierarchy;
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.58f);
        bloom.scatter.Override(0.68f);
        bloom.highQualityFiltering.Override(true);
        bloom.tint.Override(new Color(1f, 0.96f, 0.90f));
        AssetDatabase.AddObjectToAsset(bloom, profile);

        var vig = profile.Add<Vignette>(true);
        vig.name = "Vignette";
        vig.hideFlags = HideFlags.HideInHierarchy;
        vig.intensity.Override(0.24f);
        vig.smoothness.Override(0.42f);
        AssetDatabase.AddObjectToAsset(vig, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volObj = GameObject.Find("Global Volume");
        if (volObj == null)
        {
            volObj = new GameObject("Global Volume");
            var v = volObj.AddComponent<Volume>();
            v.isGlobal = true;
        }
        var vol = volObj.GetComponent<Volume>();
        if (vol != null)
        {
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(vol);
        }

        if (Camera.main != null && Camera.main.TryGetComponent(out UniversalAdditionalCameraData camData))
        {
            camData.renderPostProcessing = true;
            EditorUtility.SetDirty(camData);
        }
    }

    private static ThrowingKunaiProjectile BuildKunaiPrefab(string prefabPath, Material sparkMat, Texture2D sparkTex)
    {
        string bladeMeshPath = $"{MaterialDir}/Kunai_LeafBlade.asset";
        Mesh bladeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(bladeMeshPath);
        if (bladeMesh == null)
        {
            bladeMesh = ThrowingKunaiProjectile.CreateLeafBladeMesh();
            AssetDatabase.CreateAsset(bladeMesh, bladeMeshPath);
        }

        Material bladeMat = CreateOrUpdateLitMaterial($"{MaterialDir}/Kunai_Blade.mat",
            new Color(0.86f, 0.89f, 0.94f), 0.94f, 0.86f, new Color(0.95f, 0.72f, 0.30f) * 0.45f);
        Material goldMat = CreateOrUpdateLitMaterial($"{MaterialDir}/Kunai_Gold.mat",
            new Color(0.90f, 0.67f, 0.24f), 0.90f, 0.80f, new Color(0.90f, 0.67f, 0.24f) * 0.85f);
        Material gripMat = CreateOrUpdateLitMaterial($"{MaterialDir}/Kunai_Grip.mat",
            new Color(0.58f, 0.11f, 0.09f), 0.15f, 0.42f, Color.black);
        Material trailMat = CreateOrUpdateParticleMaterial($"{MaterialDir}/Kunai_Trail.mat", null);

        var temp = new GameObject("Kunai_Projectile");
        var proj = temp.AddComponent<ThrowingKunaiProjectile>();
        proj.BuildSculptedGeometry(bladeMat, goldMat, gripMat, trailMat, sparkMat, bladeMesh, sparkTex, trackForCleanup: false);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        Debug.Log($"[ChestSystemSetup] Generated 3D Kunai prefab at {prefabPath}");
        return saved != null ? saved.GetComponent<ThrowingKunaiProjectile>() : null;
    }

    private static GameObject BuildChestPrefab(
        string prefabPath,
        string rootName,
        ChestTier tier,
        string defaultTitle,
        bool lockedByDefault,
        string lockedHint,
        TMP_FontAsset headerFont,
        TMP_FontAsset bodyFont,
        Sprite keycap,
        Sprite skewFrame,
        Sprite brushDivider,
        Sprite emberDot,
        Material particleMat)
    {
        string prefix = $"{MaterialDir}/Chest_{tier}";
        Material bodyMat = CreateOrUpdateLitMaterial($"{prefix}_Body.mat", LootChest.GetBodyColor(tier), 0.14f, 0.50f, Color.black);
        Material trimMat = CreateOrUpdateLitMaterial($"{prefix}_Trim.mat", LootChest.GetTrimColor(tier), 0.86f, 0.74f, Color.black);
        Material sealMat = CreateOrUpdateLitMaterial($"{prefix}_Seal.mat", LootChest.GetTierAccentColor(tier), 0.55f, 0.82f, LootChest.GetSealEmission(tier));
        Material glowMat = CreateOrUpdateLitMaterial($"{prefix}_Glow.mat", new Color(0.95f, 0.72f, 0.25f), 0.1f, 0.9f, LootChest.GetTierAccentColor(tier) * 2.5f);

        GameObject temp = new GameObject(rootName);
        var chest = temp.AddComponent<LootChest>();
        chest.Configure(
            $"chest_{tier.ToString().ToLowerInvariant()}",
            defaultTitle,
            tier,
            tier == ChestTier.Boss
                ? new LootPayload { gold = 6000, stoneTier1 = 12, stoneTier2 = 16, stoneTier3 = 12, herbalPoultice = 2, focusTea = 2 }
                : (tier == ChestTier.Rare
                    ? new LootPayload { gold = 2500, stoneTier1 = 12, stoneTier2 = 10, stoneTier3 = 4, herbalPoultice = 1, ironSkinTonic = 1 }
                    : new LootPayload { gold = 900, stoneTier1 = 10, stoneTier2 = 2, herbalPoultice = 1, throwingKunai = 2 }),
            locked: lockedByDefault);

        SerializedObject so = new SerializedObject(chest);
        so.FindProperty("lockedHintText").stringValue = lockedHint;
        so.ApplyModifiedPropertiesWithoutUndo();

        chest.ConfigureVisualAssets(headerFont, bodyFont, keycap, skewFrame, brushDivider, emberDot);
        chest.BuildProceduralVisuals(bodyMat, trimMat, sealMat, glowMat, particleMat, trackForRuntimeCleanup: false);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        return saved;
    }

    private static void SpawnChestInstance(
        GameObject prefab,
        Transform parent,
        string objName,
        string chestId,
        string displayName,
        ChestTier tier,
        Vector3 position,
        LootPayload payload)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = objName;
        inst.transform.position = position;

        // Face inward toward the center of the dojo (+Z is the front seal face)
        Vector3 toCenter = new Vector3(0f, position.y, 0f) - position;
        if (toCenter.sqrMagnitude > 0.01f)
        {
            inst.transform.rotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
        }

        var chest = inst.GetComponent<LootChest>();
        chest.Configure(chestId, displayName, tier, payload, locked: false);
        EditorUtility.SetDirty(chest);
        EditorUtility.SetDirty(inst);
        Debug.Log($"[ChestSystemSetup] Placed {objName} ({tier}) at {position} -> unlocks '{payload.unlockAccessoryId}'");
    }

    private static float ResolveFloorY()
    {
        GameObject ground = GameObject.Find("Ground");
        if (ground != null && ground.TryGetComponent(out Collider gc))
        {
            return gc.bounds.max.y;
        }
        return 0f;
    }

    private static void CollectAvoidAnchor(string name, List<Vector3> list)
    {
        GameObject go = GameObject.Find(name);
        if (go != null)
        {
            list.Add(go.transform.position);
            Debug.Log($"[ChestSystemSetup] Anchor '{name}' at {go.transform.position}");
        }
    }

    private static Vector3 PickClearPosition(Vector3 desired, float floorY, List<Vector3> avoid)
    {
        const float minClearance = 4.2f;
        Vector3 candidate = new Vector3(desired.x, floorY, desired.z);
        if (IsClear(candidate, avoid, minClearance))
        {
            avoid.Add(candidate);
            return candidate;
        }

        // Try rotating in 15-degree offsets around the dojo ring
        float baseAngle = Mathf.Atan2(desired.z, desired.x);
        float radius = Mathf.Clamp(new Vector2(desired.x, desired.z).magnitude, 7.5f, 9.6f);
        for (int step = 1; step <= 12; step++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float a = baseAngle + sign * step * 15f * Mathf.Deg2Rad;
                Vector3 test = new Vector3(
                    Mathf.Clamp(Mathf.Cos(a) * radius, -9.8f, 9.8f),
                    floorY,
                    Mathf.Clamp(Mathf.Sin(a) * radius, -9.8f, 9.8f));
                if (IsClear(test, avoid, minClearance))
                {
                    avoid.Add(test);
                    return test;
                }
            }
        }
        avoid.Add(candidate);
        return candidate;
    }

    private static bool IsClear(Vector3 pos, List<Vector3> avoid, float minDist)
    {
        float minSq = minDist * minDist;
        for (int i = 0; i < avoid.Count; i++)
        {
            float dx = pos.x - avoid[i].x;
            float dz = pos.z - avoid[i].z;
            if (dx * dx + dz * dz < minSq) return false;
        }
        return true;
    }

    private static Material CreateOrUpdateLitMaterial(string path, Color baseColor, float metallic, float smoothness, Color emission)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != sh)
        {
            mat.shader = sh;
        }

        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        else if (mat.HasProperty("_EmissionColor"))
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateParticleMaterial(string path, Sprite emberDot)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != sh)
        {
            mat.shader = sh;
        }

        if (emberDot != null && emberDot.texture != null)
        {
            mat.mainTexture = emberDot.texture;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", emberDot.texture);
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
        {
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
