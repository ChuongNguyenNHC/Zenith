using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Full-game campaign wiring tool connecting ALL Zenith stages into ONE seamless playable game:
///   MainMenu -> ZenithUnity (Dojo Hub: Master SuFu + Boss Portal + Stage 1 & Stage 2 Expedition Portals)
///            <-> Stage1_MountainForest (8 live enemy camps / 23 Forest enemies + Return Portal + Summit Portal -> Stage 2)
///            -> Stage2_SunburnRidge (10 live enemy camps / 26 Desert enemies + 8 chests / 2 new Sunburn relics + Return & Summit Portals)
///            -> LavaBossArena (Final Boss: Magma Titan).
/// Preserves ALL existing Dojo chests, Master SuFu, SparringEnemy, BossArenaPortalInteractable, and LavaBossArena invariants.
/// </summary>
public static class ZenithCampaignWiringSetup
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string DojoScenePath = "Assets/ZenithUnity.unity";
    private const string Stage1ScenePath = "Assets/Scenes/Stage1_MountainForest.unity";
    private const string Stage2ScenePath = Stage2ZoneManifest.Stage2ScenePath;
    private const string LavaBossScenePath = "Assets/Scenes/LavaBossArena.unity";

    private const string DojoExpeditionRootName = "ZenithDojoExpeditionPortals";
    private const string Stage1CampaignRootName = "Stage1_CampaignEncountersAndPortals";

    [MenuItem("Zenith/Wire Full Connected Campaign (All Stages)")]
    public static void WireAllMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        WireAllInternal();
    }

    public static void WireAllFromCli()
    {
        WireAllInternal();
        Debug.Log("[ZenithCampaignWiringSetup] Full campaign wiring succeeded cleanly across all scenes.");
    }

    private static void WireAllInternal()
    {
        ZenithEncounterBuilderUtility.EnsureRelicSpritesImported();
        ZenithEncounterBuilderUtility.EnsureEnemyFbxHumanoidAvatars();
        ZenithEncounterBuilderUtility.UpgradeEnemyAnimatorLocomotion();

        // 1. Rebuild Stage 2 Sunburn Ridge + Gym (with 10 live camps, 26 enemies, 8 chests, upgraded art, portals)
        Stage2SunburnWorldBuilder.BuildAllFromCli();

        // 2. Wire ZenithUnity Dojo Hub (West Stage 1 Portal + East Stage 2 Portal + 8 Relic Sprites on Inventory & SuFu)
        WireDojoHubScene();

        // 3. Wire Stage 1 Mountain Forest (8 live Forest Bandit camps + supply caches + Return Portal + Stage 2 Summit Portal + 8 Relic Sprites)
        WireStage1MountainForestScene();

        // 4. Register all playable campaign scenes cleanly in EditorBuildSettings
        EnsureCampaignBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void WireDojoHubScene()
    {
        if (!File.Exists(DojoScenePath))
        {
            Debug.LogError("[ZenithCampaignWiringSetup] Missing Dojo scene: " + DojoScenePath);
            return;
        }

        Scene dojo = EditorSceneManager.OpenScene(DojoScenePath, OpenSceneMode.Single);

        // Update InventoryPanelUI & AccessoryUpgradeUI (on RiggedSuFu) with all 8 relic artworks!
        ZenithEncounterBuilderUtility.WireAll8RelicsIntoActiveSceneUI();

        // Clean & rebuild our 2 symmetric Dojo Expedition Portals (NEVER touches BossArenaPortalInteractable or 4 chests!)
        GameObject oldRoot = GameObject.Find(DojoExpeditionRootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        var root = new GameObject(DojoExpeditionRootName);
        Material stoneMat = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_DojoPortalStone.mat", new Color(0.24f, 0.23f, 0.25f), 0.12f, 0.30f, Color.black);
        Material jadeTrim = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_DojoJadeTrim.mat", new Color(0.22f, 0.62f, 0.44f), 0.35f, 0.58f, new Color(0.08f, 0.26f, 0.18f));
        Material solarTrim = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_DojoSolarTrim.mat", new Color(0.86f, 0.52f, 0.18f), 0.68f, 0.64f, new Color(0.32f, 0.14f, 0.03f));

        // West Flank Gate -> Stage 1: Mountain Forest (faces +X into courtyard)
        ZenithEncounterBuilderUtility.PlaceStagePortal(
            root.transform,
            "Portal_Stage1_MountainForest",
            new Vector3(-10.85f, 0f, 0f),
            yawDeg: 90f,
            targetScene: "Stage1_MountainForest",
            titleKey: "portalStage1Title",
            subtitleKey: "portalStage1Sub",
            actionKey: "portalStage1Act",
            accentColor: new Color(0.36f, 0.82f, 0.56f, 1f),
            stoneMat: stoneMat,
            trimMat: jadeTrim);

        // East Flank Gate -> Stage 2: Sunburn Ridge (faces -X into courtyard)
        ZenithEncounterBuilderUtility.PlaceStagePortal(
            root.transform,
            "Portal_Stage2_SunburnRidge",
            new Vector3(10.85f, 0f, 0f),
            yawDeg: -90f,
            targetScene: "Stage2_SunburnRidge",
            titleKey: "portalStage2Title",
            subtitleKey: "portalStage2Sub",
            actionKey: "portalStage2Act",
            accentColor: new Color(0.95f, 0.62f, 0.18f, 1f),
            stoneMat: stoneMat,
            trimMat: solarTrim);

        EditorSceneManager.MarkSceneDirty(dojo);
        EditorSceneManager.SaveScene(dojo, DojoScenePath);
        Debug.Log("[ZenithCampaignWiringSetup] Wired ZenithUnity Dojo Hub with Stage 1 & Stage 2 Expedition Portals + 8 Relic Sprites.");
    }

    private static void WireStage1MountainForestScene()
    {
        if (!File.Exists(Stage1ScenePath))
        {
            Debug.LogWarning("[ZenithCampaignWiringSetup] Stage 1 scene missing — skipping: " + Stage1ScenePath);
            return;
        }

        Scene stage1 = EditorSceneManager.OpenScene(Stage1ScenePath, OpenSceneMode.Single);

        // Wire all 8 relic sprites into Stage 1's InventoryPanelUI & SuFu UpgradeUI
        ZenithEncounterBuilderUtility.WireAll8RelicsIntoActiveSceneUI();

        GameObject oldRoot = GameObject.Find(Stage1CampaignRootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        var root = new GameObject(Stage1CampaignRootName);
        var campsParent = new GameObject("01_ForestEnemyCamps").transform;
        campsParent.SetParent(root.transform, false);
        var lootParent = new GameObject("02_ForestSupplyCaches").transform;
        lootParent.SetParent(root.transform, false);
        var portalsParent = new GameObject("03_StagePortals").transform;
        portalsParent.SetParent(root.transform, false);

        // Find Stage 1's actual 520m mountain terrain MeshCollider (strictly by huge XZ footprint — never a pillar!)
        MeshCollider terrainCol = null;
        float bestArea = 0f;
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include))
        {
            if (mc == null) continue;
            Vector3 sz = mc.bounds.size;
            float area = sz.x * sz.z;
            if (sz.x > 100f && sz.z > 100f && area > bestArea)
            {
                bestArea = area;
                terrainCol = mc;
            }
        }

        // Upgrade any broken/Built-in Standard shaders in Stage 1 to persisted URP Lit so Stage 1 has 0 error shaders!
        UpgradeStage1BrokenShadersToUrp();

        // Refit any rotated Zone 2 Tea Manor furniture BoxColliders whose local X/Z were swapped by legacy world-bounds fitting
        FixStage1RotatedManorColliders();

        float GroundY(float x, float z, float fallbackY)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 160f, z), Vector3.down), out RaycastHit hit, 260f))
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        Vector3 Pt(float x, float z, float fb = 3f) => new Vector3(x, GroundY(x, z, fb), z);

        Material stoneMat = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_ForestPortalStone.mat", new Color(0.28f, 0.30f, 0.28f), 0.10f, 0.26f, Color.black);
        Material goldTrim = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_ForestGoldTrim.mat", new Color(0.86f, 0.64f, 0.24f), 0.72f, 0.65f, new Color(0.22f, 0.14f, 0.04f));
        Material solarTrim = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_DojoSolarTrim.mat", new Color(0.86f, 0.52f, 0.18f), 0.68f, 0.64f, new Color(0.32f, 0.14f, 0.03f));

        // Return Portal to Dojo (Zone 1 safe spawn area, East of Master's yard)
        ZenithEncounterBuilderUtility.PlaceStagePortal(
            portalsParent,
            "Portal_S1_ReturnDojo",
            Pt(14.5f, -155f, 3.0f),
            yawDeg: -135f,
            targetScene: "ZenithUnity",
            titleKey: "portalDojoTitle",
            subtitleKey: "portalDojoSub",
            actionKey: "portalDojoAct",
            accentColor: new Color(0.88f, 0.76f, 0.44f, 1f),
            stoneMat: stoneMat,
            trimMat: goldTrim);

        // Summit Expedition Portal -> Stage 2: Sunburn Ridge (East flank of Zone 6 Summit Altar, clear of corner pillars, unlocked after Summit Guardians fall!)
        StageTransitionPortal stage2Portal = ZenithEncounterBuilderUtility.PlaceStagePortal(
            portalsParent,
            "Portal_S1_ToStage2_SunburnRidge",
            new Vector3(17.0f, GroundY(17.0f, 170.0f, 22.0f), 170.0f),
            yawDeg: -90f,
            targetScene: "Stage2_SunburnRidge",
            titleKey: "portalStage2Title",
            subtitleKey: "portalStage2Sub",
            actionKey: "portalStage2Act",
            accentColor: new Color(0.95f, 0.60f, 0.18f, 1f),
            stoneMat: stoneMat,
            trimMat: solarTrim,
            locked: true,
            lockedKey: "portalSummitLocked");

        // 8 Curated Forest Bandit Encounter Camps (23 real rigged enemies across Zones 1-6, keeping Spawn & SuFu peaceful!)
        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z1_GateRoad", Pt(18f, -112f, 2.5f), new[]
        {
            (EnemyArchetypeId.ForestScout, Pt(17.5f, -114.5f, 2.5f), 180f),
            (EnemyArchetypeId.ForestSwordsman, Pt(21.5f, -110.5f, 2.5f), 195f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z1_EastThicket", Pt(64f, -102f, 3.0f), new[]
        {
            (EnemyArchetypeId.ForestScout, Pt(61f, -105f, 3.0f), -120f),
            (EnemyArchetypeId.ForestSwordsman, Pt(67f, -104f, 3.0f), -150f),
            (EnemyArchetypeId.ForestSwordsman, Pt(64f, -99f, 3.0f), -135f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z2_TeahouseYard", Pt(-114f, -96f, 2.5f), new[]
        {
            (EnemyArchetypeId.ForestSwordsman, Pt(-117f, -99f, 2.5f), 45f),
            (EnemyArchetypeId.ForestScout, Pt(-111f, -98f, 2.5f), -45f),
            (EnemyArchetypeId.ForestBrute, Pt(-114f, -92f, 2.5f), 120f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z2_RiversideClearing", Pt(-142f, -68f, 2.0f), new[]
        {
            (EnemyArchetypeId.ForestScout, Pt(-145f, -71f, 2.0f), 30f),
            (EnemyArchetypeId.ForestSwordsman, Pt(-139f, -70f, 2.0f), -30f),
            (EnemyArchetypeId.ForestBrute, Pt(-142f, -64f, 2.0f), 160f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z3_InnCourtyard", Pt(-120f, 36f, 8.0f), new[]
        {
            (EnemyArchetypeId.ForestSwordsman, Pt(-124f, 33f, 8.0f), 135f),
            (EnemyArchetypeId.ForestScout, Pt(-116f, 33f, 8.0f), 135f),
            (EnemyArchetypeId.ForestBrute, Pt(-120f, 40f, 8.0f), 145f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z4_MoonGateCourtyard", Pt(0f, 36f, 11.0f), new[]
        {
            (EnemyArchetypeId.ForestSwordsman, Pt(-4f, 33f, 11.0f), 180f),
            (EnemyArchetypeId.ForestSwordsman, Pt( 4f, 33f, 11.0f), 180f),
            (EnemyArchetypeId.ForestScout, Pt(0f, 39f, 11.0f), 180f),
        });

        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z5_WatchtowerTerrace", Pt(126f, 26f, 11.0f), new[]
        {
            (EnemyArchetypeId.ForestScout, Pt(123f, 23f, 11.0f), 180f),
            (EnemyArchetypeId.ForestSwordsman, Pt(129f, 23f, 11.0f), 180f),
            (EnemyArchetypeId.ForestBrute, Pt(126f, 30f, 11.0f), -140f),
        });

        // Zone 6 Summit Altar Guardians -> defeating them unseals the Expedition Portal to Stage 2!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(campsParent, "S1_Z6_SummitGuardians", Pt(0f, 168f, 22.0f), new[]
        {
            (EnemyArchetypeId.ForestBrute, Pt(-4.5f, 171f, 22.0f), 170f),
            (EnemyArchetypeId.ForestBrute, Pt( 4.5f, 171f, 22.0f), -170f),
            (EnemyArchetypeId.ForestScout, Pt( 0.0f, 175f, 22.0f), 180f),
        }, linkedChest: null, linkedPortal: stage2Portal);

        // Tactical 3D Supply Pickups along Stage 1 trail
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(lootParent, "S1_Supply_Poultice_Z1", WorldLootKind.HerbalPoultice, 1, Pt(6f, -138f, 3.0f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(lootParent, "S1_Supply_Kunai_Z2", WorldLootKind.ThrowingKunai, 2, Pt(-104f, -104f, 2.5f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(lootParent, "S1_Supply_FocusTea_Z4", WorldLootKind.FocusTea, 1, Pt(0f, 52f, 11.0f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(lootParent, "S1_Supply_IronTonic_Z6", WorldLootKind.IronSkinTonic, 1, Pt(-8f, 152f, 22.0f));

        EditorSceneManager.MarkSceneDirty(stage1);
        EditorSceneManager.SaveScene(stage1, Stage1ScenePath);
        Debug.Log("[ZenithCampaignWiringSetup] Wired Stage1_MountainForest with 8 live Forest camps (23 enemies), supply caches, Return Portal & Stage 2 Summit Portal.");
    }

    private static void UpgradeStage1BrokenShadersToUrp()
    {
        Material fallbackPine = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_Stage1PineGreen.mat", new Color(0.24f, 0.44f, 0.24f), 0f, 0.14f, Color.black);
        Texture2D lpwAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MapAssets/Nicrom/Shaders/Wind/Assets/Textures/LPW_TextureAtlas_01.png");
        Material lpwUrpMat = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_Stage1LpwUrp.mat", Color.white, 0f, 0.16f, Color.black);
        if (lpwAtlas != null && lpwUrpMat.HasProperty("_BaseMap"))
        {
            lpwUrpMat.SetTexture("_BaseMap", lpwAtlas);
            EditorUtility.SetDirty(lpwUrpMat);
        }
        Material fallbackStone = ZenithEncounterBuilderUtility.GetOrCreateUrpLitMat("Campaign_Stage1FallbackStone.mat", new Color(0.42f, 0.40f, 0.38f), 0.05f, 0.25f, Color.black);
        int fixedCount = 0;

        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (r == null) continue;
            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) continue;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                bool isBroken = m == null || m.shader == null
                    || m.shader.name.Contains("Error")
                    || m.shader.name == "Standard"
                    || m.shader.name.Contains("Nicrom")
                    || m.shader.name.Contains("Legacy")
                    || m.name == "Stage1_LPW_TreeWind";
                if (isBroken)
                {
                    bool isLpw = (m != null && m.name.IndexOf("LPW", StringComparison.OrdinalIgnoreCase) >= 0)
                        || r.gameObject.name.IndexOf("LPW", StringComparison.OrdinalIgnoreCase) >= 0
                        || r.gameObject.name.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) >= 0
                        || r.gameObject.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0;
                    mats[i] = isLpw ? (lpwAtlas != null ? lpwUrpMat : fallbackPine) : fallbackStone;
                    changed = true;
                    fixedCount++;
                }
            }
            if (changed)
            {
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }
        }
        if (fixedCount > 0)
        {
            Debug.Log($"[ZenithCampaignWiringSetup] Upgraded {fixedCount} broken/Standard/Nicrom materials in Stage1_MountainForest to URP Lit.");
        }
    }

    private static void FixStage1RotatedManorColliders()
    {
        GameObject manor = GameObject.Find("Zone2_TeaManorCompound");
        if (manor == null) return;
        int refitCount = 0;
        foreach (var box in manor.GetComponentsInChildren<BoxCollider>(true))
        {
            if (box == null || box.isTrigger) continue;
            if (box.GetComponentsInChildren<MeshFilter>(true).Length == 0) continue;
            ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider(box.gameObject);
            EditorUtility.SetDirty(box);
            refitCount++;
        }
        if (refitCount > 0)
        {
            Debug.Log($"[ZenithCampaignWiringSetup] Refitted {refitCount} rotated Stage 1 Tea Manor prop BoxColliders cleanly to local mesh bounds.");
        }
    }

    private static void EnsureCampaignBuildSettings()
    {
        string[] requiredPaths =
        {
            MainMenuScenePath,
            DojoScenePath,
            Stage1ScenePath,
            Stage2ScenePath,
            LavaBossScenePath,
            Stage2ZoneManifest.GymScenePath
        };

        var existing = EditorBuildSettings.scenes.ToList();
        bool changed = false;

        foreach (string path in requiredPaths)
        {
            if (!File.Exists(path)) continue;
            var found = existing.FirstOrDefault(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                existing.Add(new EditorBuildSettingsScene(path, true));
                changed = true;
            }
            else if (!found.enabled)
            {
                found.enabled = true;
                changed = true;
            }
        }

        if (changed)
        {
            EditorBuildSettings.scenes = existing.ToArray();
        }
    }
}
