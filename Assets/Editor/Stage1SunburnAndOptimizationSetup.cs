using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Idempotent all-in-one upgrade for Stage1_MountainForest (plus enemy weapon wiring across Stage 1 & Stage 2):
///   1. Full Player-Only Sunburn (Liet Nhat) system in Stage 1:
///      - PlayerSunburnController + SunExposureSensor on Player (0 Sunburn on enemies)
///      - SolarFlareController linked to Stage 1 Directional Light
///      - Safe shade pergolas over Spawn & Master SuFu
///      - Non-blocking overhead tree-canopy shade colliders (>= 3.6m above ground) matching real URP tree shadows
///      - Architectural roof shade verification
///      - 15 grounded ceramic Cooling Water Jars (WaterJarInteractable)
///      - 6 Kunai-releasable Shade Canopies (SunShadeCanopy + CanopyRopeAnchor)
///      - 2 Stage 1 Sunburn Relic Chests (jade_sun_fan + solar_crown_ring)
///   2. Stage 1 Performance Optimization:
///      - StagePerformanceOptimizer (zero-GC proximity cap: <= 6 active point lights within 28m, particles culled > 38m)
///      - Disables redundant EmberLight micro-point-lights & point-light shadows
///      - Marks static world geometry with BatchingStatic | OccluderStatic | OccludeeStatic
///      - Enables GPU instancing on Stage 1 URP materials
///      - Prunes shadows on tiny decorative micro-props while strictly keeping shadows on trees, canopies, roofs & characters
///   3. Seamless Map Boundary Barriers:
///      - 4 solid perimeter BoxCollider walls at +/-234m sealing the 520m valley
///      - MapBoundaryClamp runtime failsafe at +/-230m
///   4. Distinct Enemy Weapons & 14-Move Animator Wiring:
///      - Upgrades EnemyAnimatorController with all 14 moveset clips + GuardStance
///      - Mounts 3D KayKit weapons (Twin Daggers / Steel Sword / Great-Axe / War Hammer) + CombatAudioBank on all enemies in Stage 1 & Stage 2
/// </summary>
public static class Stage1SunburnAndOptimizationSetup
{
    private const string Stage1ScenePath = "Assets/Scenes/Stage1_MountainForest.unity";
    private const string Stage2ScenePath = Stage2ZoneManifest.Stage2ScenePath;
    private const string Stage2GymScenePath = "Assets/Scenes/Stage2_SunburnGym.unity";
    private const string MatDir = "Assets/Materials/Stage1Sunburn";
    private const string RareChestPrefabPath = "Assets/Prefabs/Props/Chest_Rare.prefab";
    private const string ColumnFbxPath = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/A07_Timber_Column.fbx";
    private const string PlinthFbxPath = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/A08_Stone_Column_Base.fbx";
    private const string LanternFbxPath = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/E05_Round_Lantern.fbx";
    private const string WaterJarFbxPath = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/D04_Water_Jar.fbx";

    private const string SunburnRootName = "Stage1_SunburnSystems";
    private const string PerfRootName = "Stage1_PerformanceOptimizer";
    private const string BarrierRootName = "Stage1_MapBoundaryBarriers";

    private const float BoundaryWallOffset = 234f;
    private const float BoundaryClampLimit = 230f;

    [MenuItem("Zenith/Apply Stage 1 Sunburn, Optimization, Barriers & Enemy Weapons")]
    public static void RunMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        RunFromCli();
    }

    public static void RunFromCli()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureSunburnVfxTexturesImported();

        // 1. Ensure humanoid avatars & upgrade shared EnemyAnimatorController with all 14 combat clips + GuardStance
        ZenithEncounterBuilderUtility.EnsureEnemyFbxHumanoidAvatars();
        ZenithEncounterBuilderUtility.UpgradeEnemyAnimatorLocomotion();

        // 2. Apply full Stage 1 Sunburn + Performance Optimization + Map Barriers + Enemy Weapons
        if (File.Exists(Stage1ScenePath))
        {
            ApplyStage1FullUpgrade();
        }
        else
        {
            Debug.LogError("[Stage1SunburnAndOptimizationSetup] Missing Stage 1 scene: " + Stage1ScenePath);
        }

        // 3. Re-wire 3D Enemy Weapons & CombatAudioBank in Stage 2 Sunburn Ridge (and Gym if present)
        WireEnemyWeaponsInScene(Stage2ScenePath);
        WireEnemyWeaponsInScene(Stage2GymScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Stage1SunburnAndOptimizationSetup] ALL UPGRADES COMPLETE.");
    }

    private static void WireEnemyWeaponsInScene(string scenePath)
    {
        if (!File.Exists(scenePath)) return;
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int count = ZenithEncounterBuilderUtility.WireAllSceneEnemyWeaponsAndAudio();
        StripEnemySunburnComponents();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log($"[Stage1SunburnAndOptimizationSetup] Wired 3D enemy weapons & audio in '{scenePath}': {count} enemies.");
    }

    private static void ApplyStage1FullUpgrade()
    {
        Scene stage1 = EditorSceneManager.OpenScene(Stage1ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        // Locate Stage 1 terrain MeshCollider
        MeshCollider terrainCol = FindStage1TerrainCollider();
        float GroundY(float x, float z, float fallback = 3.0f)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 180f, z), Vector3.down), out RaycastHit hit, 320f))
            {
                return hit.point.y;
            }
            if (Physics.Raycast(new Vector3(x, 180f, z), Vector3.down, out RaycastHit genHit, 320f, ~0, QueryTriggerInteraction.Ignore))
            {
                return genHit.point.y;
            }
            return fallback;
        }
        Vector3 GroundPt(float x, float z, float fb = 3.0f) => new Vector3(x, GroundY(x, z, fb), z);

        // Ensure all 8 relic sprites (including jade_sun_fan & solar_crown_ring) are wired into Stage 1 UI
        ZenithEncounterBuilderUtility.WireAll8RelicsIntoActiveSceneUI();

        // Configure Layer 30 (SunShadeMeshCaster.ShadeLayer) to never collide physically in DynamicsManager
        ConfigureShadeLayerPhysicsMatrix();

        // Configure Stage 1 Directional Light for readable forest shadows matching SunExposureSensor
        Light sunLight = ConfigureStage1SunLight();

        // Wire Player-Only Sunburn (and enforce 0 Sunburn on enemies)
        WirePlayerSunburn(sunLight);
        StripEnemySunburnComponents();

        // Build Sunburn world props: SolarFlareController, Spawn/SuFu arbors, Tree Canopy shade colliders,
        // 15 Water Jars, 6 Kunai Canopies, and 2 Stage 1 Sunburn Relic Chests
        var mats = BuildStage1SunburnMaterials();
        BuildStage1SunburnWorld(sunLight, GroundY, GroundPt, mats);

        // Make ALL pre-existing Stage 1 decorative water jars/urns/buckets breakable to cool Sunburn too!
        int convertedJars = AttachBreakableWaterJarToExistingStage1Jars();

        // Apply Stage 1 performance optimization (light/particle proximity culler, static batching, instancing, shadow pruning)
        var perfStats = ApplyStage1PerformanceOptimization();

        // Add seamless 360-degree map boundary barriers + runtime failsafe clamp
        float spawnY = GroundY(0f, -162f, 3.0f);
        BuildStage1MapBoundaryBarriers(new Vector3(0f, spawnY + 1.2f, -162f));

        // Mount 3D archetype weapons & wire CombatAudioBank on all Stage 1 Forest enemies
        int wiredEnemies = ZenithEncounterBuilderUtility.WireAllSceneEnemyWeaponsAndAudio();

        // Refit any rotated legacy prop BoxColliders (e.g., Temple_MeditationBench) so Gate6 collider audit passes cleanly
        int refitCols = FixOversizedStage1Colliders();

        EditorSceneManager.MarkSceneDirty(stage1);
        EditorSceneManager.SaveScene(stage1, Stage1ScenePath);

        Debug.Log($"[Stage1SunburnAndOptimizationSetup] Saved Stage 1: enemiesWired={wiredEnemies}, convertedExistingJars={convertedJars}, refitColliders={refitCols}, " +
                  $"disabledEmberLights={perfStats.disabledEmberLights}, staticObjects={perfStats.staticMarked}, " +
                  $"instancedMats={perfStats.instancedMaterials}, prunedMicroShadows={perfStats.prunedMicroShadows}.");
    }

    // =========================================================================
    // 1. STAGE 1 SUNBURN (PLAYER-ONLY)
    // =========================================================================

    private static Light ConfigureStage1SunLight()
    {
        Light keyLight = RenderSettings.sun;
        if (keyLight == null || keyLight.type != LightType.Directional)
        {
            keyLight = Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .FirstOrDefault(l => l.type == LightType.Directional && l.name == "Directional Light")
                ?? Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                    .FirstOrDefault(l => l.type == LightType.Directional);
        }

        if (keyLight == null)
        {
            var go = new GameObject("Directional Light");
            keyLight = go.AddComponent<Light>();
            keyLight.type = LightType.Directional;
        }

        // Crisp dynamic mountain morning sun: rich readable shadows matching 1:1 object meshes with zero acne/peter-panning
        keyLight.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
        keyLight.shadows = LightShadows.Soft;
        keyLight.shadowStrength = 0.78f;
        keyLight.shadowBias = 0.03f;
        keyLight.shadowNormalBias = 0.25f;
        RenderSettings.sun = keyLight;
        EditorUtility.SetDirty(keyLight);
        return keyLight;
    }

    private static void WirePlayerSunburn(Light sunLight)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            Debug.LogError("[Stage1SunburnAndOptimizationSetup] PlayerController not found in Stage 1!");
            return;
        }

        var playerCc = player.GetComponent<CharacterController>();
        if (playerCc != null)
        {
            playerCc.excludeLayers |= SunShadeMeshCaster.ShadeLayerMask;
            EditorUtility.SetDirty(playerCc);
        }

        var sensor = player.GetComponent<SunExposureSensor>() ?? player.gameObject.AddComponent<SunExposureSensor>();
        sensor.SetSunLight(sunLight);
        var sensorSo = new SerializedObject(sensor);
        var sunProp = sensorSo.FindProperty("sunLightOverride");
        if (sunProp != null) sunProp.objectReferenceValue = sunLight;
        var intervalProp = sensorSo.FindProperty("sampleInterval");
        if (intervalProp != null) intervalProp.floatValue = 0.025f;
        var maxDistProp = sensorSo.FindProperty("maxRayDistance");
        if (maxDistProp != null) maxDistProp.floatValue = 420f;
        sensorSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sensor);

        var sunburn = player.GetComponent<PlayerSunburnController>() ?? player.gameObject.AddComponent<PlayerSunburnController>();
        sunburn.SetSunburnActive(true);
        var sbSo = new SerializedObject(sunburn);
        var activeProp = sbSo.FindProperty("sunburnActive");
        if (activeProp != null) activeProp.boolValue = true;
        var vfxProp = sbSo.FindProperty("enableDiegeticVfx");
        if (vfxProp != null) vfxProp.boolValue = true;
        sbSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sunburn);
    }

    private static void StripEnemySunburnComponents()
    {
        foreach (var enemy in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include))
        {
            if (enemy == null) continue;
            var sb = enemy.GetComponent<PlayerSunburnController>();
            if (sb != null) Object.DestroyImmediate(sb);
            var sens = enemy.GetComponent<SunExposureSensor>();
            if (sens != null) Object.DestroyImmediate(sens);
        }
    }

    private static void BuildStage1SunburnWorld(
        Light sunLight,
        Func<float, float, float, float> groundY,
        Func<float, float, float, Vector3> groundPt,
        Stage1SunburnMats mats)
    {
        GameObject oldRoot = GameObject.Find(SunburnRootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        var root = new GameObject(SunburnRootName);

        // 1A. Solar Flare Controller (24s Calm -> 3s Telegraph -> 6s Active x2.2 heat surge)
        var flareGo = new GameObject("SolarFlareController");
        flareGo.transform.SetParent(root.transform, false);
        var flare = flareGo.AddComponent<SolarFlareController>();
        flare.ConfigureTimings(calmSec: 24.0f, telegraphSec: 3.0f, activeSec: 6.0f, exposureMul: 2.2f);
        flare.SetSunLight(sunLight);
        var flareSo = new SerializedObject(flare);
        var flareSunProp = flareSo.FindProperty("sunLightOverride");
        if (flareSunProp != null) flareSunProp.objectReferenceValue = sunLight;
        flareSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(flare);

        // 1A-2. Dynamic Real-Time Sun Arc Controller (sweeps real URP shadows & SunExposureSensor 1:1!)
        var sunCycleGo = new GameObject("DynamicSunCycleController");
        sunCycleGo.transform.SetParent(root.transform, false);
        var sunCycle = sunCycleGo.AddComponent<DynamicSunCycleController>();
        sunCycle.Configure(sunLight, cycleSec: 160f, phase01: 0.20f);
        EditorUtility.SetDirty(sunCycle);

        // 1B. Guaranteed Safe Shade Pergolas over Spawn & Master SuFu courtyard
        // Built with handcrafted Chinese Teahouse timber columns & stone plinths, ZERO blocking post colliders!
        var arborsRoot = CreateChild(root.transform, "01_SafeShadeArbors");
        PlaceCanopy(arborsRoot, "S1_SpawnShadePergola", groundPt(0f, -162f, 3.0f), 0f, deployed: true, new Vector2(8.6f, 8.6f), 3.85f, mats);
        PlaceCanopy(arborsRoot, "S1_SuFuShadePergola", groundPt(-8.2f, -153.8f, 3.0f), 45f, deployed: true, new Vector2(8.2f, 8.2f), 3.85f, mats);

        // 1B-2. Wire real Stage 1 rivers, brooks, creeks & ponds as NaturalWaterCoolingZones so wading into water cools Sunburn!
        int waterZonesWired = WireNaturalWaterCoolingZones();

        // 1B-3. Ensure build-safe WaterSlash & WaterRipple VFX shader anchors + textures exist in Resources/SunburnVFX
        EnsureWaterVfxResourceAnchors();

        // 1C. Exact 1:1 Non-Blocking Trigger Mesh Shade Casters (trees, pines, roofs, arches, overhangs)
        // Matches real visual URP directional shadows pixel-for-pixel without ever blocking movement!
        var canopyRoot = CreateChild(root.transform, "02_ExactObjectShadeMeshCasters");
        int meshShadeCasters = BuildExact1to1ObjectShadeMeshCasters(canopyRoot);

        // 1D. 15 Grounded Ceramic Cooling Water Jars across Zones 1-6 (using authentic Chinese D04_Water_Jar.fbx!)
        var jarsRoot = CreateChild(root.transform, "03_CoolingWaterJars");
        (string name, float x, float z, float fb)[] jarSpecs =
        {
            ("S1_Z1_WaterJar_SpawnEast",      4.2f, -158.0f,  3.0f),
            ("S1_Z1_WaterJar_Trailhead",     -3.5f, -142.0f,  3.0f),
            ("S1_Z1_WaterJar_GateRoad",      12.0f, -106.5f,  2.5f),
            ("S1_Z1_WaterJar_EastThicket",   58.0f, -106.0f,  3.0f),
            ("S1_Z2_WaterJar_ForestPath",   -62.0f, -112.0f,  2.5f),
            ("S1_Z2_WaterJar_Teahouse",    -110.5f, -101.5f,  2.5f),
            ("S1_Z2_WaterJar_Riverside",   -137.0f,  -72.5f,  2.0f),
            ("S1_Z3_WaterJar_Ascent",      -126.0f,  -12.0f,  6.0f),
            ("S1_Z3_WaterJar_InnYard",     -114.5f,   31.0f,  8.0f),
            ("S1_Z4_WaterJar_MoonWest",     -22.0f,   38.0f, 11.0f),
            ("S1_Z4_WaterJar_MoonEast",       7.5f,   33.5f, 11.0f),
            ("S1_Z5_WaterJar_PineTrail",     74.0f,   32.0f, 11.0f),
            ("S1_Z5_WaterJar_Watchtower",   120.0f,   22.0f, 11.0f),
            ("S1_Z6_WaterJar_SummitWest",    -5.5f,  158.0f, 22.0f),
            ("S1_Z6_WaterJar_SummitEast",     6.0f,  161.0f, 22.0f),
        };
        foreach (var js in jarSpecs)
        {
            PlaceWaterJar(jarsRoot, js.name, groundPt(js.x, js.z, js.fb), mats);
        }

        // 1E. 6 Kunai-Releasable Roadside Shade Awnings (placed cleanly in sunlit clearings OFF main roads, bridges, bonfires & tree clumps!)
        var kunaiCanopiesRoot = CreateChild(root.transform, "04_KunaiShadeCanopies");
        (string name, float x, float z, float fb, float yaw, float size)[] canopySpecs =
        {
            ("S1_Z1_KunaiCanopy_GateRoad",      9.5f, -135.5f,  3.0f,  15f, 5.2f),
            ("S1_Z1_KunaiCanopy_EastThicket",  54.0f,  -95.5f,  3.0f, -30f, 5.2f),
            ("S1_Z2_KunaiCanopy_Teahouse",   -116.5f,  -91.5f,  2.5f,  45f, 5.2f),
            ("S1_Z3_KunaiCanopy_InnYard",    -122.0f,   41.0f,  8.0f,  90f, 5.2f),
            ("S1_Z4_KunaiCanopy_MoonGate",    -12.5f,   34.5f, 11.0f,   0f, 5.2f),
            ("S1_Z6_KunaiCanopy_Summit",      -10.0f,  157.5f, 22.0f,   0f, 5.4f),
        };
        foreach (var cs in canopySpecs)
        {
            PlaceCanopy(kunaiCanopiesRoot, cs.name, groundPt(cs.x, cs.z, cs.fb), cs.yaw, deployed: false, new Vector2(cs.size, cs.size), 3.75f, mats);
        }

        // 1F. 2 Stage 1 Sunburn Relic Chests so both Sunburn Relics (jade_sun_fan & solar_crown_ring) can be earned in Map 1!
        var relicChestsRoot = CreateChild(root.transform, "05_SunburnRelicChests");
        GameObject rareChestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RareChestPrefabPath);
        if (rareChestPrefab != null)
        {
            SpawnSunburnRelicChest(
                rareChestPrefab, relicChestsRoot,
                "Chest_S1_Z2_JadeSunFan", "stage1_sunburn_jade_fan", "Rương Quạt Ngọc Tị Hỏa",
                ChestTier.Rare, groundPt(-146.5f, -62.5f, 2.0f), Quaternion.Euler(0f, 135f, 0f),
                new LootPayload
                {
                    gold = 2200,
                    stoneTier1 = 12,
                    stoneTier2 = 6,
                    stoneTier3 = 2,
                    throwingKunai = 3,
                    herbalPoultice = 1,
                    unlockAccessoryId = "jade_sun_fan"
                });

            SpawnSunburnRelicChest(
                rareChestPrefab, relicChestsRoot,
                "Chest_S1_Z5_SolarCrownRing", "stage1_sunburn_solar_ring", "Rương Nhật Luân Khuyên",
                ChestTier.Boss, groundPt(132.5f, 29.5f, 11.0f), Quaternion.Euler(0f, -120f, 0f),
                new LootPayload
                {
                    gold = 3200,
                    stoneTier1 = 16,
                    stoneTier2 = 10,
                    stoneTier3 = 5,
                    ironSkinTonic = 2,
                    focusTea = 2,
                    unlockAccessoryId = "solar_crown_ring"
                });
        }

        Debug.Log($"[Stage1SunburnAndOptimizationSetup] Built Stage 1 Sunburn world: exactMeshShadeCasters={meshShadeCasters}, " +
                  $"waterZonesWired={waterZonesWired}, waterJars={jarSpecs.Length}, kunaiCanopies={canopySpecs.Length}.");
    }

    private static int BuildExact1to1ObjectShadeMeshCasters(Transform parent)
    {
        int created = 0;
        var allMeshFilters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allMeshFilters.Length; i++)
        {
            MeshFilter mf = allMeshFilters[i];
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount < 4) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (IsDynamicGameplayTransform(mf.transform)) continue;
            if (mf.transform.IsChildOf(parent)) continue;

            // Skip objects inside our own Sunburn root (Spawn pergolas & Kunai canopies already cast exact roof shade!)
            if (mf.transform.IsChildOf(parent.parent)) continue;
            if (mf.GetComponentInParent<MapBoundaryClamp>() != null) continue;

            // NOTE: Do NOT skip objects just because they have a small trunk CapsuleCollider!
            // Many Stage 1 trees have a narrow 0.3m trunk CapsuleCollider on the same GameObject as
            // the full wide canopy MeshFilter; skipping them caused real tree shadows to miss gameplay cooldown!
            var ownMeshCol = mf.GetComponent<MeshCollider>();
            if (ownMeshCol != null && ownMeshCol.enabled && !ownMeshCol.isTrigger && !ownMeshCol.convex && ownMeshCol.sharedMesh == mf.sharedMesh)
            {
                // Already has an exact triangle-accurate non-convex MeshCollider of the exact same mesh
                continue;
            }

            if (SunShadeMeshCaster.IsAtmosphericSunbeamTransform(mf.transform)) continue;

            // Never turn transparent/additive atmosphere or VFX materials (sunbeams, mist, god rays) into shadow casters
            Material sharedMat = r.sharedMaterial;
            if (sharedMat != null && sharedMat.renderQueue >= 2600) continue;

            string n = mf.gameObject.name;
            bool isIgnoredAtmosphere =
                n.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bird", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("SunRay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sunbeam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("RayPlane", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Petal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Fern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isIgnoredAtmosphere) continue;

            Bounds b = r.bounds;
            bool isShadeObject = IsTreeOrFoliageCanopy(mf.transform) ||
                n.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("TileSlope", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Eave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Arch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Gate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pillar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Boulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Cliff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (b.size.y >= 2.0f && Mathf.Max(b.size.x, b.size.z) >= 1.4f);

            if (!isShadeObject) continue;
            if (b.size.y < 1.15f && Mathf.Max(b.size.x, b.size.z) < 1.5f) continue;
            if (Mathf.Max(b.size.x, b.size.z) > 65f) continue;

            // Guarantee real visual URP shadow casting on every shade-casting object!
            if (r.shadowCastingMode != ShadowCastingMode.On)
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                EditorUtility.SetDirty(r);
            }
            if (!r.receiveShadows)
            {
                r.receiveShadows = true;
                EditorUtility.SetDirty(r);
            }

            // Create exact TRIANGLE-ACCURATE NON-CONVEX MeshCollider on non-colliding Layer 30 (SunShadeMeshCaster.ShadeLayer)!
            // Zero bloated convex hulls shading sunlit open air, zero skipped trees, zero player movement blocking!
            var proxy = new GameObject($"ShadeMesh_{created:0000}");
            proxy.layer = SunShadeMeshCaster.ShadeLayer;
            proxy.transform.SetParent(parent, false);
            proxy.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
            proxy.transform.localScale = mf.transform.lossyScale;
            proxy.isStatic = true;

            bool attached = false;
            try
            {
                if (mf.sharedMesh.triangles != null && mf.sharedMesh.triangles.Length >= 3)
                {
                    var mc = proxy.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    mc.isTrigger = false;
                    attached = true;
                }
            }
            catch
            {
                attached = false;
            }

            if (!attached)
            {
                Bounds lb = mf.sharedMesh.bounds;
                var bc = proxy.AddComponent<BoxCollider>();
                bc.center = lb.center;
                bc.size = new Vector3(
                    Mathf.Max(0.20f, lb.size.x),
                    Mathf.Max(0.20f, lb.size.y),
                    Mathf.Max(0.20f, lb.size.z));
                bc.isTrigger = true;
            }

            proxy.AddComponent<SunShadeMeshCaster>();
            created++;
        }

        return created;
    }

    private static bool IsTreeOrFoliageCanopy(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            string n = cur.name;
            if (n == "04_FoliageAndTrees") return true;
            if (n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bamboo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Cedar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Willow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (n == "02_CliffsAndBoundaries" || n == "03_ArchitectureAndLandmarks" || n == SunburnRootName)
            {
                return false;
            }
            cur = cur.parent;
        }
        return false;
    }

    // =========================================================================
    // 2. STAGE 1 PERFORMANCE OPTIMIZATION
    // =========================================================================

    private struct PerfStats
    {
        public int disabledEmberLights;
        public int staticMarked;
        public int instancedMaterials;
        public int prunedMicroShadows;
    }

    private static PerfStats ApplyStage1PerformanceOptimization()
    {
        var stats = new PerfStats();

        // 2A. Attach zero-GC StagePerformanceOptimizer capping active point lights <= 6 and distant ambient particles
        GameObject oldPerf = GameObject.Find(PerfRootName);
        if (oldPerf != null) Object.DestroyImmediate(oldPerf);
        var perfGo = new GameObject(PerfRootName);
        var optimizer = perfGo.AddComponent<StagePerformanceOptimizer>();
        var optSo = new SerializedObject(optimizer);
        optSo.FindProperty("maxActivePointLights").intValue = 6;
        optSo.FindProperty("lightCullDistance").floatValue = 28f;
        optSo.FindProperty("lightFadeStartDistance").floatValue = 20f;
        optSo.FindProperty("particleCullDistance").floatValue = 38f;
        optSo.FindProperty("particleResumeDistance").floatValue = 34f;
        optSo.FindProperty("cameraFarClipPlane").floatValue = 270f;
        optSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(optimizer);

        // 2B. Disable redundant EmberLight micro point lights & disable shadows on ALL non-directional lights
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (l == null || l.type == LightType.Directional) continue;
            if (l.shadows != LightShadows.None)
            {
                l.shadows = LightShadows.None;
                EditorUtility.SetDirty(l);
            }
            if (l.gameObject.name.IndexOf("EmberLight", StringComparison.OrdinalIgnoreCase) >= 0 && l.enabled)
            {
                l.enabled = false;
                EditorUtility.SetDirty(l);
                stats.disabledEmberLights++;
            }
        }

        // 2C. Static batching + GPU instancing + safe micro-prop shadow pruning
        var instancedMats = new HashSet<Material>();
        const StaticEditorFlags StaticWorldFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (r == null) continue;
            bool isDynamic = IsDynamicGameplayTransform(r.transform);

            // Enable GPU instancing on all non-error URP materials used in Stage 1
            var mats = r.sharedMaterials;
            if (mats != null)
            {
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null) continue;
                    if (!mat.enableInstancing && mat.shader.name.Contains("Universal Render Pipeline"))
                    {
                        mat.enableInstancing = true;
                        EditorUtility.SetDirty(mat);
                        if (instancedMats.Add(mat)) stats.instancedMaterials++;
                    }
                }
            }

            if (isDynamic) continue;

            // Mark static scenery objects for static batching & occlusion culling
            GameObject go = r.gameObject;
            var curFlags = GameObjectUtility.GetStaticEditorFlags(go);
            if ((curFlags & StaticWorldFlags) != StaticWorldFlags)
            {
                GameObjectUtility.SetStaticEditorFlags(go, curFlags | StaticWorldFlags);
                stats.staticMarked++;
            }

            // Prune shadow casting ONLY on atmospheric billboards or tiny micro-props
            // NEVER touch trees, roofs, canopies, buildings, walls, cliffs, or arches!
            string n = go.name;
            bool isAlwaysNoShadow = r is ParticleSystemRenderer
                || SunShadeMeshCaster.IsAtmosphericSunbeamTransform(go.transform)
                || n.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Bird", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("SunRay", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Sunbeam", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("RayPlane", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Petal", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Fern", StringComparison.OrdinalIgnoreCase) >= 0;

            bool isTinyMicroProp = !IsTreeOrFoliageCanopy(go.transform)
                && n.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Pillar", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) < 0
                && r.bounds.size.y < 1.25f && r.bounds.size.x < 1.45f && r.bounds.size.z < 1.45f;

            if ((isAlwaysNoShadow || isTinyMicroProp) && r.shadowCastingMode != ShadowCastingMode.Off)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(r);
                stats.prunedMicroShadows++;
            }
        }

        // Tighten main camera far clip plane cleanly within mountain horizon fog
        if (Camera.main != null && Camera.main.farClipPlane > 280f)
        {
            Camera.main.farClipPlane = 270f;
            EditorUtility.SetDirty(Camera.main);
        }

        return stats;
    }

    private static bool IsDynamicGameplayTransform(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            if (cur.GetComponent<PlayerController>() != null ||
                cur.GetComponent<DesertEnemyController>() != null ||
                cur.GetComponent<MasterNpcInteractable>() != null ||
                cur.GetComponent<LootChest>() != null ||
                cur.GetComponent<WaterJarInteractable>() != null ||
                cur.GetComponent<SunShadeCanopy>() != null ||
                cur.GetComponent<CanopyRopeAnchor>() != null ||
                cur.GetComponent<WorldLootPickup>() != null ||
                cur.GetComponent<StageTransitionPortal>() != null ||
                cur.GetComponent<BonfireWaystoneInteractable>() != null ||
                cur.GetComponent<Animator>() != null ||
                cur.GetComponent<Rigidbody>() != null ||
                cur.GetComponent<ParticleSystem>() != null)
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    // =========================================================================
    // 3. SEAMLESS MAP BOUNDARY BARRIERS
    // =========================================================================

    private static void BuildStage1MapBoundaryBarriers(Vector3 safeSpawnFallback)
    {
        GameObject oldBarriers = GameObject.Find(BarrierRootName);
        if (oldBarriers != null) Object.DestroyImmediate(oldBarriers);

        var root = new GameObject(BarrierRootName);
        root.isStatic = true;

        var clamp = root.AddComponent<MapBoundaryClamp>();
        clamp.Configure(-BoundaryClampLimit, BoundaryClampLimit, -BoundaryClampLimit, BoundaryClampLimit, safeSpawnFallback);
        EditorUtility.SetDirty(clamp);

        const float wallSpan = (BoundaryWallOffset + 16f) * 2f;
        const float wallHeight = 140f;
        const float wallThickness = 16f;
        const float wallCenterY = 45f;

        CreateBoundaryWall(root.transform, "BoundaryWall_North",
            new Vector3(0f, wallCenterY, BoundaryWallOffset + wallThickness * 0.5f),
            new Vector3(wallSpan, wallHeight, wallThickness));
        CreateBoundaryWall(root.transform, "BoundaryWall_South",
            new Vector3(0f, wallCenterY, -(BoundaryWallOffset + wallThickness * 0.5f)),
            new Vector3(wallSpan, wallHeight, wallThickness));
        CreateBoundaryWall(root.transform, "BoundaryWall_East",
            new Vector3(BoundaryWallOffset + wallThickness * 0.5f, wallCenterY, 0f),
            new Vector3(wallThickness, wallHeight, wallSpan));
        CreateBoundaryWall(root.transform, "BoundaryWall_West",
            new Vector3(-(BoundaryWallOffset + wallThickness * 0.5f), wallCenterY, 0f),
            new Vector3(wallThickness, wallHeight, wallSpan));
    }

    private static void CreateBoundaryWall(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.isStatic = true;
        var col = go.AddComponent<BoxCollider>();
        col.size = size;
    }

    private static int AttachBreakableWaterJarToExistingStage1Jars()
    {
        int converted = 0;
        var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null) continue;
            if (t.GetComponentInParent<WaterJarInteractable>() != null) continue;

            string n = t.name;
            bool isExistingJarProp =
                (n.IndexOf("WaterJar", StringComparison.OrdinalIgnoreCase) >= 0 && !n.StartsWith("S1_", StringComparison.OrdinalIgnoreCase) && n != "WaterJarVisual") ||
                n.IndexOf("WineUrn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bucket", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isExistingJarProp) continue;
            if (t.GetComponentsInChildren<Renderer>(true).Length == 0) continue;

            // Unmark static on jar and children so Shatter() cleanly hides meshes without static batching ghosting!
            foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            }

            // Ensure hittable collider exists on existing decorative jar/urn
            if (t.GetComponentInChildren<Collider>(true) == null)
            {
                ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider(t.gameObject);
            }

            var jar = t.gameObject.AddComponent<WaterJarInteractable>();
            EditorUtility.SetDirty(jar);
            EditorUtility.SetDirty(t.gameObject);
            converted++;
        }
        return converted;
    }

    private static void ConfigureShadeLayerPhysicsMatrix()
    {
        for (int other = 0; other < 32; other++)
        {
            Physics.IgnoreLayerCollision(SunShadeMeshCaster.ShadeLayer, other, true);
        }

        var dynAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset");
        if (dynAssets != null && dynAssets.Length > 0 && dynAssets[0] != null)
        {
            EditorUtility.SetDirty(dynAssets[0]);
        }

        // Also ensure every enemy CharacterController in the scene excludes Layer 30
        foreach (var enemy in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include))
        {
            if (enemy == null) continue;
            var cc = enemy.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.excludeLayers |= SunShadeMeshCaster.ShadeLayerMask;
                EditorUtility.SetDirty(cc);
            }
        }
    }

    private static int FixOversizedStage1Colliders()
    {
        Physics.SyncTransforms();
        int fixedCount = 0;
        foreach (var box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
        {
            if (box == null || !box.enabled || box.isTrigger) continue;
            if (box.gameObject.layer == SunShadeMeshCaster.ShadeLayer) continue;
            if (box.GetComponentInParent<PlayerController>() != null ||
                box.GetComponentInParent<DesertEnemyController>() != null ||
                box.GetComponentInParent<SunShadeCanopy>() != null ||
                box.GetComponentInParent<MapBoundaryClamp>() != null ||
                box.GetComponentInParent<WaterJarInteractable>() != null ||
                box.GetComponentInParent<LootChest>() != null ||
                box.GetComponentInParent<BonfireWaystoneInteractable>() != null)
            {
                continue;
            }

            Renderer ownRend = box.GetComponent<Renderer>();
            Bounds? visBounds = null;
            if (ownRend != null && ownRend.enabled)
            {
                visBounds = ownRend.bounds;
            }
            else
            {
                var childRends = box.GetComponentsInChildren<Renderer>(false);
                Bounds b = default;
                bool any = false;
                for (int i = 0; i < childRends.Length; i++)
                {
                    var cr = childRends[i];
                    if (cr == null || !cr.enabled || cr is ParticleSystemRenderer || cr is TrailRenderer) continue;
                    if (!any) { b = cr.bounds; any = true; }
                    else b.Encapsulate(cr.bounds);
                }
                if (any) visBounds = b;
            }

            if (!visBounds.HasValue) continue;
            Bounds cb = box.bounds;
            Bounds vb = visBounds.Value;
            float offsetXZ = Vector2.Distance(new Vector2(cb.center.x, cb.center.z), new Vector2(vb.center.x, vb.center.z));
            float offsetY = Mathf.Abs(cb.center.y - vb.center.y);
            bool isDetached = offsetXZ > 0.28f || offsetY > 0.45f;
            bool isOversized = cb.size.x > vb.size.x * 1.28f + 0.25f ||
                               cb.size.y > vb.size.y * 1.28f + 0.25f ||
                               cb.size.z > vb.size.z * 1.28f + 0.25f;

            if (isDetached || isOversized)
            {
                ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider(box.gameObject);
                EditorUtility.SetDirty(box);
                fixedCount++;
            }
        }
        return fixedCount;
    }

    // =========================================================================
    // PROP & MATERIAL HELPERS
    // =========================================================================

    private struct Stage1SunburnMats
    {
        public Material Wood;
        public Material Cloth;
        public Material Trim;
        public Material AnchorGold;
        public Material JarClay;
        public Material JarGlaze;
        public GameObject ColumnPrefab;
        public GameObject PlinthPrefab;
        public GameObject LanternPrefab;
        public GameObject WaterJarPrefab;
    }

    private static Stage1SunburnMats BuildStage1SunburnMaterials()
    {
        EnsureFolder(MatDir);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        return new Stage1SunburnMats
        {
            Wood = SaveUrpMat("S1_Sunburn_Timber.mat", lit, new Color(0.24f, 0.17f, 0.12f), 0f, 0.22f),
            Cloth = SaveUrpMat("S1_Sunburn_LinenCanopy.mat", lit, new Color(0.58f, 0.50f, 0.39f), 0f, 0.12f),
            Trim = SaveUrpMat("S1_Sunburn_CrimsonTrim.mat", lit, new Color(0.50f, 0.14f, 0.11f), 0.04f, 0.20f),
            AnchorGold = SaveUrpMat("S1_Sunburn_AnchorGold.mat", lit, new Color(0.84f, 0.34f, 0.14f), 0.25f, 0.45f, new Color(0.75f, 0.24f, 0.06f) * 0.95f),
            JarClay = SaveUrpMat("S1_Sunburn_JarClay.mat", lit, new Color(0.54f, 0.30f, 0.19f), 0f, 0.28f),
            JarGlaze = SaveUrpMat("S1_Sunburn_JarJadeGlaze.mat", lit, new Color(0.22f, 0.76f, 0.74f), 0.10f, 0.80f, new Color(0.14f, 0.52f, 0.54f) * 0.75f),
            ColumnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ColumnFbxPath),
            PlinthPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlinthFbxPath),
            LanternPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LanternFbxPath),
            WaterJarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WaterJarFbxPath),
        };
    }

    private static int WireNaturalWaterCoolingZones()
    {
        int wired = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (r == null) continue;
            var mat = r.sharedMaterial;
            bool isWaterMat = mat != null && (
                mat.name.IndexOf("StreamWater", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (mat.shader != null && mat.shader.name.IndexOf("StylizedWater", StringComparison.OrdinalIgnoreCase) >= 0));
            bool isWaterObj = r.gameObject.name.IndexOf("BrookWater", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              r.gameObject.name.IndexOf("CreekWater", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              r.gameObject.name.IndexOf("PondWater", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isWaterMat && !isWaterObj) continue;
            // Only wire walkable rivers, brooks, creeks & ponds (skip tall vertical waterfall curtains!)
            if (r.gameObject.name.IndexOf("Waterfall", StringComparison.OrdinalIgnoreCase) >= 0 || r.bounds.size.y > 4.0f) continue;

            if (r.GetComponent<NaturalWaterCoolingZone>() == null)
            {
                var z = r.gameObject.AddComponent<NaturalWaterCoolingZone>();
                EditorUtility.SetDirty(z);
                EditorUtility.SetDirty(r.gameObject);
            }
            wired++;
        }
        return wired;
    }

    private static void EnsureWaterVfxResourceAnchors()
    {
        const string resDir = "Assets/Resources/SunburnVFX";
        EnsureFolder(resDir);

        // Copy existing project VFX textures into Resources/SunburnVFX so WaterSlash & WaterRipple load reliably in all builds
        string[] srcNames =
        {
            "FX_Slash.png",
            "FX_InkSplash_Mask.png",
            "FX_Spark.png",
            "FX_Tileable_PerlinNoise.png",
            "FX_Tileable_VoronoiCracks.png"
        };
        foreach (string fn in srcNames)
        {
            string src = $"Assets/VFX/Textures/{fn}";
            string dst = $"{resDir}/{fn}";
            if (File.Exists(src) && !File.Exists(dst))
            {
                AssetDatabase.CopyAsset(src, dst);
            }
        }
        AssetDatabase.Refresh();

        Texture2D slashTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{resDir}/FX_Slash.png");
        Texture2D noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{resDir}/FX_Tileable_PerlinNoise.png");
        Texture2D foamTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{resDir}/FX_Tileable_VoronoiCracks.png");

        Shader slashShader = Shader.Find("Zenith/VFX/WaterSlash");
        if (slashShader != null)
        {
            string path = $"{resDir}/Mat_WaterSlash.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(slashShader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = slashShader;
            if (slashTex != null) m.SetTexture("_MainTex", slashTex);
            if (noiseTex != null) m.SetTexture("_NoiseTex", noiseTex);
            if (foamTex != null) m.SetTexture("_FoamTex", foamTex);
            EditorUtility.SetDirty(m);
        }

        Shader rippleShader = Shader.Find("Zenith/VFX/WaterRipple");
        if (rippleShader != null)
        {
            string path = $"{resDir}/Mat_WaterRipple.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(rippleShader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = rippleShader;
            if (noiseTex != null) m.SetTexture("_NoiseTex", noiseTex);
            EditorUtility.SetDirty(m);
        }
    }

    private static Material SaveUrpMat(string fileName, Shader shader, Color color, float metallic, float smoothness, Color? emission = null)
    {
        string path = $"{MatDir}/{fileName}";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader)
        {
            m.shader = shader;
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        else m.color = color;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void PlaceCanopy(
        Transform parent, string name, Vector3 pos, float yawDeg, bool deployed, Vector2 size, float height, Stage1SunburnMats mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        var canopy = go.AddComponent<SunShadeCanopy>();
        canopy.Configure(deployed, size, height, withPosts: true);
        canopy.BuildForEditor(mats.Wood, mats.Cloth, mats.Trim, mats.AnchorGold,
            columnPrefab: mats.ColumnPrefab, plinthPrefab: mats.PlinthPrefab, lanternPrefab: mats.LanternPrefab);
        EditorUtility.SetDirty(canopy);
    }

    private static void PlaceWaterJar(Transform parent, string name, Vector3 pos, Stage1SunburnMats mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var jar = go.AddComponent<WaterJarInteractable>();
        jar.BuildForEditor(mats.JarClay, mats.JarGlaze, jarModelPrefab: null);
        EditorUtility.SetDirty(jar);
    }

    private static void SpawnSunburnRelicChest(
        GameObject prefab, Transform parent, string objName, string chestId, string displayName,
        ChestTier tier, Vector3 pos, Quaternion rot, LootPayload payload)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = objName;
        inst.transform.SetPositionAndRotation(pos, rot);
        var chest = inst.GetComponent<LootChest>();
        chest.Configure(chestId, displayName, tier, payload, locked: false);
        EditorUtility.SetDirty(chest);
        EditorUtility.SetDirty(inst);
    }

    private static MeshCollider FindStage1TerrainCollider()
    {
        MeshCollider best = null;
        float bestArea = 0f;
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include))
        {
            if (mc == null) continue;
            Vector3 sz = mc.bounds.size;
            float area = sz.x * sz.z;
            if (sz.x > 100f && sz.z > 100f && area > bestArea)
            {
                bestArea = area;
                best = mc;
            }
        }
        return best;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void EnsureSunburnVfxTexturesImported()
    {
        string[] dirs = { "Assets/Resources/SunburnVFX", "Assets/Textures/VFX" };
        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (string file in Directory.GetFiles(dir, "*.png"))
            {
                string assetPath = file.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;
                bool isTileNoise = assetPath.EndsWith("T_Sunburn_EmberNoise.png", StringComparison.OrdinalIgnoreCase);
                bool dirty = false;
                if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
                if (!isTileNoise && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                var desiredWrap = isTileNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (imp.wrapMode != desiredWrap) { imp.wrapMode = desiredWrap; dirty = true; }
                if (imp.sRGBTexture && isTileNoise) { imp.sRGBTexture = false; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        // Bake Resources shader reference materials so standalone/WebGL/Mobile builds never strip our custom URP shaders!
        EnsureFolder("Assets/Resources/SunburnVFX");
        BakeResourceShaderMaterial("Assets/Resources/SunburnVFX/Mat_SunburnAuraOverlay.mat", "Zenith/URP/SunburnAuraOverlay",
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/SunburnVFX/T_Sunburn_EmberNoise.png"), "_BurnNoiseTex");
        BakeResourceShaderMaterial("Assets/Resources/SunburnVFX/Mat_SoftParticle.mat", "Zenith/URP/SoftParticle",
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/SunburnVFX/T_VFX_FlameLick.png"), "_BaseMap");
    }

    private static void BakeResourceShaderMaterial(string matPath, string shaderName, Texture2D defaultTex, string texProp)
    {
        var sh = Shader.Find(shaderName);
        if (sh == null) return;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(sh);
            if (defaultTex != null && mat.HasProperty(texProp)) mat.SetTexture(texProp, defaultTex);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            if (mat.shader != sh) mat.shader = sh;
            if (defaultTex != null && mat.HasProperty(texProp)) mat.SetTexture(texProp, defaultTex);
            EditorUtility.SetDirty(mat);
        }
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
