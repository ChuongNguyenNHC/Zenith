using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Deterministic, idempotent world builder for the Sunburn Initiative (V1), strictly following
/// spec/SPEC-sunburn-world-map.md and scenario-unity-world-building gates:
///   - Stage2_SunburnGym.unity  (character/camera metric & Sunburn mechanic test gym)
///   - Stage2_SunburnRidge.unity (520m x 520m 6-Zone Xich Nhat Coc desert canyon)
/// Leaves MainMenu.unity, ZenithUnity.unity, Stage1_MountainForest.unity, and LavaBossArena.unity untouched.
/// </summary>
public static class Stage2SunburnWorldBuilder
{
    private const string SourceDojoScenePath = "Assets/ZenithUnity.unity";
    private const string MatDir = Stage2ZoneManifest.AssetDir;

    private const string TexSandPath = "Assets/MapAssets/Handpainted_Grass_and_Ground_Textures/Textures/Dirt/dirt_lighted/dirt_lighted_up.png";
    private const string TexClayPath = "Assets/MapAssets/Handpainted_Grass_and_Ground_Textures/Textures/Dirt/dirt_clay/dirt_clay_up.png";
    private const string TexRockPath = "Assets/MapAssets/Handpainted_Grass_and_Ground_Textures/Textures/Dirt/dirt_desatured_rocks/dirt_desatured_rocks_up.png";
    private const string TexRoadPath = "Assets/MapAssets/Handpainted_Grass_and_Ground_Textures/Textures/Dirt/dirt_claydarked/dirt_claydarked_up.png";
    private const string TexRockAlbedoPath = "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Textures/Sandy/rocks_sandy_small_Albedo.tga";
    private const string TexRockNormalPath = "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Textures/rocks_small_Normal.tga";

    private static readonly string[] SandyRockPrefabPaths =
    {
        "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Prefabs/Sandy/Small_Rock_000.prefab",
        "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Prefabs/Sandy/Small_Rock_001.prefab",
        "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Prefabs/Sandy/Small_Rock_002.prefab",
    };

    private const string SkyboxPath = "Assets/MapAssets/Fantasy Skybox FREE/Cubemaps/Classic/FS000_Day_01.mat";
    private const string AltSkyboxPath = "Assets/MapAssets/Fantasy Skybox FREE/Cubemaps/Classic/FS002_Day.mat";
    private const string SunShaftMatPath = "Assets/Materials/Stage1/Stage1_VolumetricSunShafts.mat";
    private const string CommonChestPrefabPath = "Assets/Prefabs/Props/Chest_Common.prefab";
    private const string RareChestPrefabPath = "Assets/Prefabs/Props/Chest_Rare.prefab";
    private const string TeahouseFbxPath = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/Chinese_Teahouse_V1.fbx";

    private const string HeaderFontPath = "Assets/UI/Fonts/CormorantGaramond-Bold SDF.asset";
    private const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    private const string KeycapSpritePath = "Assets/UI/Art/UI_Keycap_Frame.png";
    private const string SkewFrameSpritePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    private const string BrushDividerSpritePath = "Assets/UI/Art/UI_Brush_Divider.png";
    private const string EmberDotPath = "Assets/UI/Art/FX_Ember_SoftDot.png";

    private sealed class DesertMaterialBank
    {
        public Material Sandstone;
        public Material RedStone;
        public Material DarkStone;
        public Material Bronze;
        public Material Wood;
        public Material ClothShade;
        public Material CrimsonBanner;
        public Material GymFloor;
        public Material GymPass;
        public Material GymWarn;
        public Material GymFail;
        public Material SunShaft;
        public Material JarClay;
        public Material JarGlaze;
        public Material MirrorFace;
        public Material SunBeam;
        public Material AnchorGold;
        public Material SolarSeal;
        public Material SandyRock;
    }

    [MenuItem("Zenith/Stage 2 Sunburn/Build All (Gym + Stage 2)")]
    public static void BuildAllMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildAllInternal();
    }

    public static void BuildAllFromCli()
    {
        BuildAllInternal();
        Debug.Log("[Stage2SunburnWorldBuilder] CLI build succeeded cleanly.");
    }

    [MenuItem("Zenith/Stage 2 Sunburn/Open Stage 2 - Sunburn Ridge")]
    public static void OpenStage2()
    {
        if (!File.Exists(Stage2ZoneManifest.Stage2ScenePath)) BuildAllInternal();
        EditorSceneManager.OpenScene(Stage2ZoneManifest.Stage2ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Zenith/Stage 2 Sunburn/Open Stage 2 - Level Gym")]
    public static void OpenGym()
    {
        if (!File.Exists(Stage2ZoneManifest.GymScenePath)) BuildAllInternal();
        EditorSceneManager.OpenScene(Stage2ZoneManifest.GymScenePath, OpenSceneMode.Single);
    }

    private static void BuildAllInternal()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder("Assets/Materials");
        EnsureFolder(MatDir);

        DesertMaterialBank mats = BuildDesertMaterials();

        BuildGymScene(mats);
        BuildStage2Scene(mats);
        EnsureBuildSettingsRegistered();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    // =========================================================================
    // 1. LEVEL GYM (Stage2_SunburnGym.unity) — Gate 3 Metric & Mechanic Proof
    // =========================================================================
    private static void BuildGymScene(DesertMaterialBank mats)
    {
        Scene scene = CloneCleanPlayerRigScene(Stage2ZoneManifest.GymScenePath);
        GameObject root = new GameObject("Stage2_SunburnGym");

        Light sun = ConfigureDesertLighting(root.transform, enableFog: false);

        // Flat desert test pad (120m x 120m)
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "GymFloor_120x120m";
        floor.transform.SetParent(root.transform, false);
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(120f, 1.0f, 120f);
        floor.GetComponent<Renderer>().sharedMaterial = mats.GymFloor;
        floor.isStatic = true;

        // Lane A: Ramp walkability metrics (30°, 35°, 40° pass vs 45° steep boundary)
        Transform rampLane = CreateChild(root.transform, "LaneA_SlopeRamps");
        float[] rampAngles = { 30f, 35f, 40f, 45f };
        for (int i = 0; i < rampAngles.Length; i++)
        {
            float deg = rampAngles[i];
            float len = 6.0f;
            float rad = deg * Mathf.Deg2Rad;
            float rise = Mathf.Sin(rad) * len;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = deg <= Stage2ZoneManifest.MaxWalkableSlopeDeg
                ? $"Ramp_{deg:0}deg_Pass_3x6m"
                : $"Ramp_{deg:0}deg_SteepFail_3x6m";
            ramp.transform.SetParent(rampLane, false);
            ramp.transform.position = new Vector3(-22f + i * 4.5f, rise * 0.5f - 0.1f, 10f);
            ramp.transform.rotation = Quaternion.Euler(-deg, 0f, 0f);
            ramp.transform.localScale = new Vector3(3.0f, 0.35f, len);
            ramp.GetComponent<Renderer>().sharedMaterial = deg <= 40f ? mats.GymPass : mats.GymFail;
            ramp.isStatic = true;
        }

        // Lane B: Step & Jump clearance (Step 0.25m, Jump Ledge 1.35m < 1.65m max jump)
        Transform jumpLane = CreateChild(root.transform, "LaneB_StepsAndJump");
        CreateBlock(jumpLane, "Step_0.25m_Pass", new Vector3(-22f, 0.125f, -6f), new Vector3(3.5f, 0.25f, 2.5f), mats.GymPass);
        CreateBlock(jumpLane, "JumpLedge_1.35m_Pass", new Vector3(-16f, 0.675f, -6f), new Vector3(3.5f, 1.35f, 3.5f), mats.GymPass);
        CreateBlock(jumpLane, "JumpWall_2.20m_Block", new Vector3(-10f, 1.10f, -6f), new Vector3(3.5f, 2.20f, 3.5f), mats.GymFail);

        // Lane C: Doorway / Arch Camera Boom Clearance (1.4x2.4, 2.0x3.0, 2.5x3.2 Stage2 Min, 3.5x4.0 Main Gate)
        Transform archLane = CreateChild(root.transform, "LaneC_CameraDoorwayArches");
        (string tag, float w, float h, Material m)[] arches =
        {
            ("Arch_1.4x2.4m_Tight",    1.4f, 2.4f, mats.GymFail),
            ("Arch_2.0x3.0m_Marginal", 2.0f, 3.0f, mats.GymWarn),
            ("Arch_2.5x3.2m_Stage2Min",2.5f, 3.2f, mats.GymPass),
            ("Arch_3.5x4.0m_MainGate", 3.5f, 4.0f, mats.Sandstone),
        };
        for (int i = 0; i < arches.Length; i++)
        {
            BuildSandstoneArch(archLane, arches[i].tag, new Vector3(-3f + i * 7.5f, 0f, 14f), 0f, arches[i].w, arches[i].h, 1.4f, arches[i].m, mats.RedStone);
        }

        // Lane D: Sunburn Mechanic & Env Interactables Sandbox
        Transform sunburnLane = CreateChild(root.transform, "LaneD_SunburnMechanics");
        var flareObj = new GameObject("SolarFlareController");
        flareObj.transform.SetParent(sunburnLane, false);
        var flare = flareObj.AddComponent<SolarFlareController>();
        flare.SetSunLight(sun);
        flare.ConfigureTimings(19f, 3f, 6f, 2.5f);

        PlaceShadeCanopy(sunburnLane, "GymCanopy_Deployed_5x5m", new Vector3(12f, 0f, 0f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, mats);
        PlaceShadeCanopy(sunburnLane, "GymCanopy_KunaiRolled_5x5m", new Vector3(22f, 0f, 0f), 0f, false, new Vector2(5.0f, 5.0f), 3.6f, mats);

        PlaceWaterJar(sunburnLane, "GymWaterJar_01", new Vector3(6f, 0f, 4f), mats);
        PlaceWaterJar(sunburnLane, "GymWaterJar_02", new Vector3(9f, 0f, 4f), mats);
        PlaceWaterJar(sunburnLane, "GymWaterJar_03", new Vector3(16f, 0f, 6f), mats);

        var mirrorGo = new GameObject("GymBronzeMirror");
        mirrorGo.transform.SetParent(sunburnLane, false);
        mirrorGo.transform.position = new Vector3(12f, 0f, -12f);
        var mirror = mirrorGo.AddComponent<BronzeSunMirror>();
        mirror.SetSunLight(sun);
        mirror.Configure(startYawDeg: 45f, stepDeg: 45f, maxDist: 34f);
        mirror.BuildForEditor(mats.Sandstone, mats.Bronze, mats.MirrorFace, mats.SunBeam);

        var gateGo = new GameObject("GymSunSealGate");
        gateGo.transform.SetParent(sunburnLane, false);
        gateGo.transform.position = new Vector3(12f, 0f, -24f);
        var gate = gateGo.AddComponent<SunSealGate>();
        gate.Configure(new Vector3(3.5f, 3.6f, 0.7f), 1.2f);
        gate.BuildForEditor(mats.DarkStone, mats.SolarSeal);

        var sundialGo = new GameObject("GymSundialRotator");
        sundialGo.transform.SetParent(sunburnLane, false);
        sundialGo.transform.position = new Vector3(28f, 0f, -14f);
        var sundial = sundialGo.AddComponent<SundialGnomonRotator>();
        sundial.Configure(20f, 12f, 3.6f, 4.2f, 10f, true);
        sundial.BuildForEditor(mats.Sandstone, mats.Bronze, mats.CrimsonBanner);

        // Position Player at Gym origin facing Lane C arches with Sunburn attached
        AttachPlayerForSunburn(scene, new Vector3(0f, 0.95f, -4f), Quaternion.identity, sun);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Stage2ZoneManifest.GymScenePath);
        Debug.Log($"[Stage2SunburnWorldBuilder] Saved Gym: {Stage2ZoneManifest.GymScenePath}");
    }

    // =========================================================================
    // 2. STAGE 2: XICH NHAT COC (Stage2_SunburnRidge.unity)
    // =========================================================================
    private static void BuildStage2Scene(DesertMaterialBank mats)
    {
        // Step A: Build deterministic heightfield + erosion + A* roads + 4-layer splat
        Stage2TerrainRecipe.TerrainBuildResult recipe = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);
        Debug.Log($"[Stage2SunburnWorldBuilder] Recipe Seed={recipe.Seed} Hash=0x{recipe.HeightHash:X16} MaxRoadGrade={recipe.MaxRoadGradePercent:0.00}% Layers=[{string.Join(", ", recipe.LayerCoverageFraction.Select(f => (f * 100f).ToString("0.0") + "%"))}]");

        // Step B: Persist TerrainData BEFORE setting alphamaps (prevents world.splat_lost!)
        TerrainData terrainData = CreateAndPersistTerrainData(recipe);

        // Step C: Clone clean Player + Camera + HUD rig from Dojo (leaving ZenithUnity untouched)
        Scene scene = CloneCleanPlayerRigScene(Stage2ZoneManifest.Stage2ScenePath);

        GameObject root = new GameObject("Stage2_SunburnRidge");
        Transform tTerrain = CreateChild(root.transform, "01_Terrain");
        Transform tLandmarks = CreateChild(root.transform, "02_ArchitectureAndLandmarks");
        Transform tSunburn = CreateChild(root.transform, "03_SunburnInteractables");
        Transform tRocks = CreateChild(root.transform, "04_DesertRocks");
        Transform tChests = CreateChild(root.transform, "05_LootChests");
        Transform tEnemyZones = CreateChild(root.transform, "06_EnemyZones");
        Transform tAtmos = CreateChild(root.transform, "07_LightingAndAtmosphere");

        // Instantiate Terrain with persisted TerrainData
        GameObject terrainGo = Terrain.CreateTerrainGameObject(terrainData);
        terrainGo.name = "Stage2_SunburnTerrain";
        terrainGo.transform.SetParent(tTerrain, false);
        terrainGo.transform.position = new Vector3(-Stage2ZoneManifest.HalfWorldSize, 0f, -Stage2ZoneManifest.HalfWorldSize);
        terrainGo.isStatic = true;

        Terrain terrain = terrainGo.GetComponent<Terrain>();
        terrain.drawInstanced = true;
        terrain.heightmapPixelError = 4f;
        terrain.basemapDistance = 420f;
        terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
        terrain.detailObjectDistance = 80f;
        terrain.treeDistance = 260f;
        Material terrainMat = BuildUrpTerrainMaterial();
        if (terrainMat != null) terrain.materialTemplate = terrainMat;

        Physics.SyncTransforms();

        // Atmosphere, Sun, Desert Haze Fog & Solar Flare Controller
        Light sun = ConfigureDesertLighting(tAtmos, enableFog: true);
        var flareObj = new GameObject("SolarFlareController");
        flareObj.transform.SetParent(tSunburn, false);
        var flare = flareObj.AddComponent<SolarFlareController>();
        flare.SetSunLight(sun);
        flare.ConfigureTimings(19f, 3f, 6f, 2.5f);

        var ambientObj = new GameObject("Stage2AmbientDesertFX");
        ambientObj.transform.SetParent(tAtmos, false);
        ambientObj.AddComponent<Stage2AmbientDesertFX>();

        // Helper for exact terrain ground sampling
        float GroundY(float wx, float wz) => terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrainGo.transform.position.y;
        float FootprintMaxY(float wx, float wz, float halfExt)
        {
            float y = GroundY(wx, wz);
            y = Mathf.Max(y, GroundY(wx - halfExt, wz - halfExt));
            y = Mathf.Max(y, GroundY(wx + halfExt, wz - halfExt));
            y = Mathf.Max(y, GroundY(wx - halfExt, wz + halfExt));
            y = Mathf.Max(y, GroundY(wx + halfExt, wz + halfExt));
            return y;
        }

        // ---------------------------------------------------------------------
        // ZONE 1: Sun Gate & Water Post (0, -162) — Safe Onboarding & Sightline
        // ---------------------------------------------------------------------
        Transform z1Arch = CreateChild(tLandmarks, "Zone1_SunGate");
        // Monumental Canyon Sun Gate framed directly in front of Spawn looking North toward Zone 6 Obelisk
        BuildSandstoneArch(z1Arch, "Arch_5.0x5.2m_SunGate", new Vector3(0f, GroundY(0f, -155f), -155f), 0f, 5.0f, 5.2f, 2.0f, mats.Sandstone, mats.CrimsonBanner);
        // 3 Intermittent Shade Pergolas snapped to 2.5m kit grid (yaw multiples of 90°)
        PlaceGridCanopy(tSunburn, "Z1_Pergola_West_5x5m", new Vector2(-12.5f, -162.5f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z1_Pergola_East_5x5m", new Vector2(12.5f, -157.5f), 90f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z1_Pergola_North_5x5m", new Vector2(0f, -140.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.8f, GroundY, mats);
        // Onboarding Water Jars
        PlaceWaterJar(tSunburn, "Z1_WaterJar_01", new Vector3(-5.5f, GroundY(-5.5f, -165f), -165f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_02", new Vector3(6.0f, GroundY(6.0f, -162f), -162f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_03", new Vector3(-8.5f, GroundY(-8.5f, -148f), -148f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_04", new Vector3(9.5f, GroundY(9.5f, -144f), -144f), mats);
        PlaceLootChest(tChests, "stage2_z1_gate_chest", "Rương Trạm Nắng", ChestTier.Common,
            new Vector3(-17.5f, GroundY(-17.5f, -162.5f), -162.5f), 90f,
            new LootPayload { gold = 350, stoneTier1 = 5, herbalPoultice = 2, throwingKunai = 2 });

        // ---------------------------------------------------------------------
        // ZONE 2: Abandoned Waystation (-114, -76) — Kunai Canopies & Combat
        // ---------------------------------------------------------------------
        Transform z2Arch = CreateChild(tLandmarks, "Zone2_DesertWaystation");
        PlaceDesertWaystation(z2Arch, new Vector3(-125f, FootprintMaxY(-125f, -85f, 5f), -85f), 90f, mats);
        PlaceGridCanopy(tSunburn, "Z2_Pergola_South_5x5m", new Vector2(-107.5f, -90.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z2_KunaiCanopy_Center_5x5m", new Vector2(-112.5f, -72.5f), 0f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z2_KunaiCanopy_North_5x5m", new Vector2(-105.0f, -62.5f), 90f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_01", new Vector3(-118f, GroundY(-118f, -76f), -76f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_02", new Vector3(-104f, GroundY(-104f, -82f), -82f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_03", new Vector3(-112f, GroundY(-112f, -60f), -60f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_04", new Vector3(-124f, GroundY(-124f, -68f), -68f), mats);
        PlaceLootChest(tChests, "stage2_z2_waystation_chest", "Rương Dịch Trạm", ChestTier.Common,
            new Vector3(-130f, GroundY(-130f, -72f), -72f), 90f,
            new LootPayload { gold = 450, stoneTier1 = 6, focusTea = 1, throwingKunai = 3 });
        PlaceLootChest(tChests, "stage2_z2_hidden_chest", "Rương Cổ Hoàng Sa", ChestTier.Rare,
            new Vector3(-136f, GroundY(-136f, -92f), -92f), 45f,
            new LootPayload { gold = 700, stoneTier1 = 4, stoneTier2 = 4, ironSkinTonic = 1 });
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z2_CourtyardA", new Vector3(-112f, GroundY(-112f, -76f), -76f), 11f);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z2_CourtyardB", new Vector3(-102f, GroundY(-102f, -64f), -64f), 9f);

        // ---------------------------------------------------------------------
        // ZONE 3: Scorched Sand Canyon (-116, 42) — Solar Flare Rhythm Alcoves
        // ---------------------------------------------------------------------
        Transform z3Arch = CreateChild(tLandmarks, "Zone3_SolarCanyon");
        // 4 shade stone arches spaced ~20m along the canyon corridor for Solar Flare hopping
        Vector2[] z3Arches = { new Vector2(-125f, 15f), new Vector2(-120f, 32.5f), new Vector2(-115f, 50f), new Vector2(-97.5f, 52.5f) };
        float[] z3Yaws = { 0f, 0f, 0f, 90f };
        for (int i = 0; i < z3Arches.Length; i++)
        {
            Vector2 p = Stage2ZoneManifest.SnapToKitGrid(z3Arches[i]);
            BuildSandstoneArch(z3Arch, $"Z3_ShadeArch_{i}_4.0x4.2m", new Vector3(p.x, GroundY(p.x, p.y), p.y), z3Yaws[i], 4.0f, 4.2f, 3.6f, mats.RedStone, mats.Sandstone);
        }
        PlaceGridCanopy(tSunburn, "Z3_KunaiCanopy_Mid_5x5m", new Vector2(-110f, 40f), 0f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_01", new Vector3(-122f, GroundY(-122f, 22f), 22f), mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_02", new Vector3(-112f, GroundY(-112f, 42f), 42f), mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_03", new Vector3(-104f, GroundY(-104f, 54f), 54f), mats);
        PlaceLootChest(tChests, "stage2_z3_canyon_chest", "Rương Hẻm Gió Cát", ChestTier.Rare,
            new Vector3(-135f, GroundY(-135f, 52f), 52f), 90f,
            new LootPayload { gold = 750, stoneTier2 = 5, herbalPoultice = 2, throwingKunai = 2 });
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z3_AmbushA", new Vector3(-118f, GroundY(-118f, 38f), 38f), 10f);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z3_AmbushB", new Vector3(-105f, GroundY(-105f, 50f), 50f), 9f);

        // ---------------------------------------------------------------------
        // ZONE 4: Bronze Mirror Ruins (0, 46) — Mirror Puzzle + Sealed Vault
        // ---------------------------------------------------------------------
        Transform z4Arch = CreateChild(tLandmarks, "Zone4_MirrorRuins");
        // Modular 2-story desert pavilion on West flank of plaza (2.5m grid, 3m story)
        BuildDesertPavilion(z4Arch, "Z4_DesertOutpostPavilion", new Vector3(-17.5f, GroundY(-17.5f, 47.5f), 47.5f), 90f, mats);
        PlaceGridCanopy(tSunburn, "Z4_Pergola_South_5x5m", new Vector2(12.5f, 35.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z4_Pergola_North_5x5m", new Vector2(-10.0f, 62.5f), 90f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);

        // Bronze Sun Mirror Puzzle -> unseals East Treasure Vault alcove!
        Vector3 mirrorPos = new Vector3(2.5f, GroundY(2.5f, 47.5f), 47.5f);
        var z4MirrorGo = new GameObject("Z4_BronzeSunMirror_Main");
        z4MirrorGo.transform.SetParent(tSunburn, false);
        z4MirrorGo.transform.position = mirrorPos;
        var z4Mirror = z4MirrorGo.AddComponent<BronzeSunMirror>();
        z4Mirror.SetSunLight(sun);
        z4Mirror.Configure(startYawDeg: 45f, stepDeg: 45f, maxDist: 36f); // Player rotates +45° to 90° (+X) -> hits SunSealGate!
        z4Mirror.BuildForEditor(mats.Sandstone, mats.Bronze, mats.MirrorFace, mats.SunBeam);

        Vector3 mirror2Pos = new Vector3(-5.0f, GroundY(-5.0f, 37.5f), 37.5f);
        var z4Mirror2Go = new GameObject("Z4_BronzeSunMirror_Relay");
        z4Mirror2Go.transform.SetParent(tSunburn, false);
        z4Mirror2Go.transform.position = mirror2Pos;
        var z4Mirror2 = z4Mirror2Go.AddComponent<BronzeSunMirror>();
        z4Mirror2.SetSunLight(sun);
        z4Mirror2.Configure(startYawDeg: 315f, stepDeg: 45f, maxDist: 32f);
        z4Mirror2.BuildForEditor(mats.Sandstone, mats.Bronze, mats.MirrorFace, mats.SunBeam);

        Vector3 vaultGatePos = new Vector3(20.0f, GroundY(20.0f, 47.5f), 47.5f);
        BuildVaultAlcove(z4Arch, "Z4_SolarVaultAlcove", vaultGatePos, mats);
        var z4GateGo = new GameObject("Z4_SunSealGate");
        z4GateGo.transform.SetParent(tSunburn, false);
        z4GateGo.transform.position = vaultGatePos;
        z4GateGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var z4Gate = z4GateGo.AddComponent<SunSealGate>();
        z4Gate.Configure(new Vector3(3.6f, 3.6f, 0.7f), 1.2f);
        z4Gate.BuildForEditor(mats.DarkStone, mats.SolarSeal);

        PlaceLootChest(tChests, "stage2_z4_mirror_vault_chest", "Rương Mật Thất Nhật Quang", ChestTier.Rare,
            new Vector3(24.5f, GroundY(24.5f, 47.5f), 47.5f), 270f,
            new LootPayload { gold = 900, stoneTier2 = 6, stoneTier3 = 2, focusTea = 2 });

        PlaceWaterJar(tSunburn, "Z4_WaterJar_01", new Vector3(6f, GroundY(6f, 42f), 42f), mats);
        PlaceWaterJar(tSunburn, "Z4_WaterJar_02", new Vector3(-6f, GroundY(-6f, 54f), 54f), mats);
        PlaceWaterJar(tSunburn, "Z4_WaterJar_03", new Vector3(14f, GroundY(14f, 56f), 56f), mats);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z4_PlazaCenter", new Vector3(0f, GroundY(0f, 46f), 46f), 12f);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z4_NorthSteps", new Vector3(0f, GroundY(0f, 64f), 64f), 10f);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z4_SouthEntry", new Vector3(4f, GroundY(4f, 28f), 28f), 10f);

        // ---------------------------------------------------------------------
        // ZONE 5: Cracked Dry Lakebed (122, 34) — Rotating Wind Banner Shade
        // ---------------------------------------------------------------------
        Transform z5Arch = CreateChild(tLandmarks, "Zone5_DryLakebed");
        Vector3 z5Center = new Vector3(122f, GroundY(122f, 34f), 34f);
        var windTowerGo = new GameObject("Z5_WindBannerShadeTower");
        windTowerGo.transform.SetParent(tSunburn, false);
        windTowerGo.transform.position = z5Center;
        var windTower = windTowerGo.AddComponent<SundialGnomonRotator>();
        windTower.Configure(degPerSec: 22f, length: 15f, width: 3.8f, heightY: 4.2f, obeliskH: 14f, buildGeo: true);
        windTower.BuildForEditor(mats.RedStone, mats.Bronze, mats.CrimsonBanner);

        // Ring of 5 Water Jars around the scorched lakebed
        for (int i = 0; i < 5; i++)
        {
            float ang = i * (360f / 5f) * Mathf.Deg2Rad;
            float jx = 122f + Mathf.Cos(ang) * 14.5f;
            float jz = 34f + Mathf.Sin(ang) * 14.5f;
            PlaceWaterJar(tSunburn, $"Z5_LakeWaterJar_{i:00}", new Vector3(jx, GroundY(jx, jz), jz), mats);
        }
        // Perimeter stone pillars around lakebed shore
        for (int i = 0; i < 4; i++)
        {
            float ang = (45f + i * 90f) * Mathf.Deg2Rad;
            float px = 122f + Mathf.Cos(ang) * 24f;
            float pz = 34f + Mathf.Sin(ang) * 24f;
            CreateSandstonePillar(z5Arch, $"Z5_ShorePillar_{i}", new Vector3(px, GroundY(px, pz), pz), 5.5f, mats.RedStone, mats.Bronze);
        }
        PlaceLootChest(tChests, "stage2_z5_lakebed_chest", "Rương Lòng Hồ Khô", ChestTier.Rare,
            new Vector3(144f, GroundY(144f, 44f), 44f), 225f,
            new LootPayload { gold = 800, stoneTier2 = 5, stoneTier3 = 1, ironSkinTonic = 2 });
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z5_LakebedElite", z5Center + new Vector3(0f, 0f, -10f), 13f);
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z5_EastShore", z5Center + new Vector3(14f, 0f, 8f), 10f);

        // ---------------------------------------------------------------------
        // ZONE 6: Zenith Sundial Arena (0, 170, +20.5m) — Primary Landmark & Boss Dais
        // ---------------------------------------------------------------------
        Transform z6Arch = CreateChild(tLandmarks, "Zone6_SundialSummit");
        Vector3 z6Center = new Vector3(0f, GroundY(0f, 170f), 170f);
        BuildSundialArenaDais(z6Arch, z6Center, mats);

        // Monumental Rotating Sundial Gnomon + 30m Obelisk Landmark (visible from Spawn!)
        var sundialGo = new GameObject("Z6_ZenithSundialObelisk");
        sundialGo.transform.SetParent(tSunburn, false);
        sundialGo.transform.position = z6Center + Vector3.up * 0.30f;
        var sundial = sundialGo.AddComponent<SundialGnomonRotator>();
        sundial.Configure(
            degPerSec: 18f,
            length: 22f,
            width: 4.4f,
            heightY: 4.6f,
            obeliskH: Stage2ZoneManifest.PrimaryLandmarkObeliskHeight,
            buildGeo: true);
        sundial.BuildForEditor(mats.Sandstone, mats.Bronze, mats.CrimsonBanner);

        // 4 Perimeter Sandstone Sun Pillars + 4 Water Jars
        for (int i = 0; i < 4; i++)
        {
            float ang = (45f + i * 90f) * Mathf.Deg2Rad;
            float px = z6Center.x + Mathf.Cos(ang) * 21.5f;
            float pz = z6Center.z + Mathf.Sin(ang) * 21.5f;
            CreateSandstonePillar(z6Arch, $"Z6_SundialPillar_{i}", new Vector3(px, GroundY(px, pz), pz), 8.2f, mats.Sandstone, mats.Bronze);

            float jx = z6Center.x + Mathf.Cos(ang + 0.45f) * 16.0f;
            float jz = z6Center.z + Mathf.Sin(ang + 0.45f) * 16.0f;
            PlaceWaterJar(tSunburn, $"Z6_ArenaWaterJar_{i:00}", new Vector3(jx, GroundY(jx, jz), jz), mats);
        }

        // Volumetric Sun Shafts framing Zone 1 Gate & Zone 6 Obelisk
        if (mats.SunShaft != null)
        {
            PlaceSunShaft(tAtmos, "SunShaft_Zone1Gate", new Vector3(0f, GroundY(0f, -150f) + 14f, -150f), new Vector3(14f, 34f, 1f), mats.SunShaft);
            PlaceSunShaft(tAtmos, "SunShaft_Zone6Summit", z6Center + new Vector3(0f, 22f, 0f), new Vector3(24f, 52f, 1f), mats.SunShaft);
        }

        PlaceLootChest(tChests, "stage2_z6_summit_chest", "Rương Thiên Đỉnh", ChestTier.Boss,
            new Vector3(-24f, GroundY(-24f, 178f), 178f), 120f,
            new LootPayload { gold = 1400, stoneTier2 = 6, stoneTier3 = 4, herbalPoultice = 2, focusTea = 2 });
        PlaceEnemyZoneMarker(tEnemyZones, "EnemyZone_Z6_BossAltar", z6Center + new Vector3(0f, 0f, 10f), 20f);

        // ---------------------------------------------------------------------
        // DESERT ROCK DRESSING (Strict Firewatch 3-rock rule, URP Lit SandyRock mat, never blocking roads)
        // ---------------------------------------------------------------------
        ScatterDesertRocks(tRocks, recipe, GroundY, mats.SandyRock);

        // ---------------------------------------------------------------------
        // PLAYER SPAWN (Zone 1 facing North toward Obelisk, Sunburn active!)
        // ---------------------------------------------------------------------
        Vector2 spXZ = Stage2ZoneManifest.SpawnXZ;
        Vector3 spawnPos = new Vector3(spXZ.x, GroundY(spXZ.x, spXZ.y) + 0.96f, spXZ.y);
        AttachPlayerForSunburn(scene, spawnPos, Quaternion.LookRotation(Stage2ZoneManifest.SpawnForward, Vector3.up), sun);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Stage2ZoneManifest.Stage2ScenePath);
        Debug.Log($"[Stage2SunburnWorldBuilder] Saved Stage 2: {Stage2ZoneManifest.Stage2ScenePath}");
    }

    // =========================================================================
    // TERRAIN PERSISTENCE (Persist Asset FIRST -> Splat AFTER!)
    // =========================================================================
    private static TerrainData CreateAndPersistTerrainData(Stage2TerrainRecipe.TerrainBuildResult recipe)
    {
        TerrainLayer[] layers = CreateOrUpdateTerrainLayers();

        // Remove stale asset cleanly so regeneration is 100% deterministic
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(Stage2ZoneManifest.TerrainDataPath) != null)
        {
            AssetDatabase.DeleteAsset(Stage2ZoneManifest.TerrainDataPath);
        }

        var td = new TerrainData();
        // 1. Lock resolutions & world size FIRST (Unity 6 Terrain manual)
        td.heightmapResolution = Stage2ZoneManifest.HeightmapResolution;
        td.alphamapResolution = Stage2ZoneManifest.AlphamapResolution;
        td.SetDetailResolution(Stage2ZoneManifest.DetailResolution, Stage2ZoneManifest.DetailResolutionPerPatch);
        td.size = new Vector3(Stage2ZoneManifest.WorldSize, Stage2ZoneManifest.MaxTerrainHeight, Stage2ZoneManifest.WorldSize);

        // 2. Persist TerrainData asset BEFORE painting splat alphamaps (prevents world.splat_lost!)
        AssetDatabase.CreateAsset(td, Stage2ZoneManifest.TerrainDataPath);
        AssetDatabase.SaveAssets();

        // 3. Apply heightmap & layers & splat alphamaps onto the persisted asset
        td.SetHeights(0, 0, recipe.Heights01);
        td.terrainLayers = layers;
        td.SetAlphamaps(0, 0, recipe.Alphamaps);

        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssets();
        return td;
    }

    private static TerrainLayer[] CreateOrUpdateTerrainLayers()
    {
        Texture2D rockNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRockNormalPath);
        var specs = new (string file, string texPath, Texture2D normal, float tileSize, float smoothness)[]
        {
            ("Stage2_Layer0_SunSand.terrainlayer",    TexSandPath, null,       14f, 0.14f),
            ("Stage2_Layer1_RedClay.terrainlayer",    TexClayPath, null,       16f, 0.18f),
            ("Stage2_Layer2_CanyonRock.terrainlayer", TexRockPath, rockNormal, 18f, 0.22f),
            ("Stage2_Layer3_PackedRoad.terrainlayer", TexRoadPath, null,       10f, 0.20f),
        };

        var layers = new TerrainLayer[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            string path = $"{MatDir}/{specs[i].file}";
            TerrainLayer tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (tl == null)
            {
                tl = new TerrainLayer();
                AssetDatabase.CreateAsset(tl, path);
            }
            tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(specs[i].texPath);
            tl.normalMapTexture = specs[i].normal;
            tl.tileSize = new Vector2(specs[i].tileSize, specs[i].tileSize);
            tl.smoothness = specs[i].smoothness;
            tl.metallic = 0f;
            EditorUtility.SetDirty(tl);
            layers[i] = tl;
        }
        AssetDatabase.SaveAssets();
        return layers;
    }

    // =========================================================================
    // SCENE CLONING & PLAYER/SUNBURN WIRING
    // =========================================================================
    private static Scene CloneCleanPlayerRigScene(string targetPath)
    {
        Scene dojo = EditorSceneManager.OpenScene(SourceDojoScenePath, OpenSceneMode.Single);
        if (!EditorSceneManager.SaveScene(dojo, targetPath, true))
        {
            throw new IOException("Failed to clone scene to " + targetPath);
        }

        Scene scene = EditorSceneManager.OpenScene(targetPath, OpenSceneMode.Single);
        StripDojoObjects(scene);
        return scene;
    }

    private static void StripDojoObjects(Scene scene)
    {
        string[] dojoRootNames =
        {
            "ShowcaseArena", "Dummy", "Characters", "Assets", "RiggedSuFu",
            "ZenithLootChests", "BossArenaPortal", "Stage1_MountainForest",
            "Stage2_SunburnGym", "Stage2_SunburnRidge", "Directional Light"
        };

        var toDestroy = new HashSet<GameObject>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (dojoRootNames.Contains(r.name)) toDestroy.Add(r);
            foreach (var p in r.GetComponentsInChildren<BossArenaPortalInteractable>(true)) toDestroy.Add(p.gameObject);
            foreach (var c in r.GetComponentsInChildren<LootChest>(true)) toDestroy.Add(c.gameObject);
            foreach (var d in r.GetComponentsInChildren<DummyEnemy>(true)) toDestroy.Add(d.gameObject);
            foreach (var s in r.GetComponentsInChildren<SparringEnemy>(true)) toDestroy.Add(s.gameObject);
            foreach (var m in r.GetComponentsInChildren<MasterNpcInteractable>(true)) toDestroy.Add(m.gameObject);
            foreach (var h in r.GetComponentsInChildren<ShowcaseHUD>(true)) toDestroy.Add(h.gameObject);
            foreach (var l in r.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional && l.GetComponentInParent<PlayerController>() == null)
                    toDestroy.Add(l.gameObject);
            }
        }

        foreach (var go in toDestroy)
        {
            if (go == null) continue;
            if (go.GetComponentInChildren<PlayerController>(true) != null) continue;
            Object.DestroyImmediate(go);
        }
    }

    private static void AttachPlayerForSunburn(Scene scene, Vector3 pos, Quaternion rot, Light sunLight)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) throw new InvalidOperationException("PlayerController missing in cloned Stage 2 scene.");

        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(pos, rot);
        if (cc != null) cc.enabled = true;

        var sensor = player.GetComponent<SunExposureSensor>();
        if (sensor == null) sensor = player.gameObject.AddComponent<SunExposureSensor>();
        sensor.SetSunLight(sunLight);

        var sunburn = player.GetComponent<PlayerSunburnController>();
        if (sunburn == null) sunburn = player.gameObject.AddComponent<PlayerSunburnController>();
        sunburn.SetSunburnActive(true);

        var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
        if (cam != null)
        {
            cam.transform.position = pos - (rot * Vector3.forward) * 5.0f + Vector3.up * 2.2f;
            cam.transform.LookAt(pos + Vector3.up * 1.1f);
        }
    }

    // =========================================================================
    // ARCHITECTURE, INTERACTABLES & DRESSING HELPERS
    // =========================================================================
    private static Light ConfigureDesertLighting(Transform parent, bool enableFog)
    {
        var sunGo = new GameObject("Stage2_SunDirectionalLight");
        sunGo.transform.SetParent(parent, false);
        // High desert sun angled cleanly so shades read crisp & dramatic across the canyon floor
        sunGo.transform.rotation = Quaternion.Euler(52f, 32f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.91f, 0.75f, 1f);
        sun.intensity = 1.75f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.88f;
        sun.shadowBias = 0.04f;
        sun.shadowNormalBias = 0.35f;

        // Clear any inherited baked lightmaps / lighting data from ZenithUnity so real-time desert sun lights cleanly
        Lightmapping.ClearLightingDataAsset();
        LightmapSettings.lightmaps = Array.Empty<LightmapData>();

        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.78f, 0.68f, 0.54f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.48f, 0.36f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.22f, 0.16f, 1f);

        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath)
                    ?? AssetDatabase.LoadAssetAtPath<Material>(AltSkyboxPath);
        if (sky != null) RenderSettings.skybox = sky;

        RenderSettings.fog = enableFog;
        RenderSettings.fogMode = FogMode.Exponential;
        // Desert sand-gold horizon fog harmonizing with sunny skybox
        RenderSettings.fogColor = new Color(0.87f, 0.72f, 0.52f, 1f);
        RenderSettings.fogDensity = 0.0020f;

        return sun;
    }

    private static void BuildSandstoneArch(Transform parent, string name, Vector3 pos, float yawDeg, float clearWidth, float clearHeight, float depth, Material pillarMat, Material lintelMat)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        root.isStatic = true;

        float pillarW = 1.15f;
        float halfSpan = clearWidth * 0.5f + pillarW * 0.5f;

        CreateBlock(root.transform, "Pillar_L", new Vector3(-halfSpan, clearHeight * 0.5f, 0f), new Vector3(pillarW, clearHeight, depth), pillarMat);
        CreateBlock(root.transform, "Pillar_R", new Vector3( halfSpan, clearHeight * 0.5f, 0f), new Vector3(pillarW, clearHeight, depth), pillarMat);
        CreateBlock(root.transform, "LintelBeam", new Vector3(0f, clearHeight + 0.55f, 0f), new Vector3(clearWidth + pillarW * 2.4f, 1.10f, depth + 0.35f), lintelMat);
        CreateBlock(root.transform, "EaveRoof", new Vector3(0f, clearHeight + 1.25f, 0f), new Vector3(clearWidth + pillarW * 2.9f, 0.42f, depth + 0.95f), pillarMat);
    }

    private static void PlaceDesertWaystation(Transform parent, Vector3 pos, float yawDeg, DesertMaterialBank mats)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(TeahouseFbxPath);
        if (fbx != null)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = "Z2_DesertTeahouse_Waystation";
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos - Vector3.up * 0.12f, Quaternion.Euler(0f, yawDeg, 0f));
            inst.transform.localScale = Vector3.one * 0.85f;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                if (r.sharedMaterial == null || r.sharedMaterial.shader.name.Contains("Error"))
                {
                    r.sharedMaterial = mats.Sandstone;
                }
            }
            if (inst.GetComponentInChildren<Collider>() == null)
            {
                var box = inst.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2.2f, 0f);
                box.size = new Vector3(6.5f, 4.4f, 6.5f);
            }
            return;
        }

        BuildDesertPavilion(parent, "Z2_DesertWaystationPavilion", pos, yawDeg, mats);
    }

    private static void BuildDesertPavilion(Transform parent, string name, Vector3 pos, float yawDeg, DesertMaterialBank mats)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        root.isStatic = true;

        // Ground-floor stepped plinth + 4 corner columns (5m wide opening >= 2.5m min!) + overhanging shade roof
        CreateBlock(root.transform, "StonePlinth_7.5x7.5m", new Vector3(0f, 0.22f, 0f), new Vector3(7.5f, 0.44f, 7.5f), mats.DarkStone);
        Vector3[] cols =
        {
            new Vector3(-3.0f, 2.1f, -3.0f),
            new Vector3( 3.0f, 2.1f, -3.0f),
            new Vector3(-3.0f, 2.1f,  3.0f),
            new Vector3( 3.0f, 2.1f,  3.0f),
        };
        for (int i = 0; i < cols.Length; i++)
        {
            CreateBlock(root.transform, $"Col_{i}", cols[i], new Vector3(0.55f, 3.8f, 0.55f), mats.Wood);
        }
        CreateBlock(root.transform, "LowerRoof_9.5x9.5m", new Vector3(0f, 4.15f, 0f), new Vector3(9.5f, 0.45f, 9.5f), mats.RedStone);
        CreateBlock(root.transform, "UpperTier_5.5x5.5m", new Vector3(0f, 5.75f, 0f), new Vector3(5.5f, 2.75f, 5.5f), mats.Sandstone);
        CreateBlock(root.transform, "UpperRoof_7.5x7.5m", new Vector3(0f, 7.35f, 0f), new Vector3(7.5f, 0.50f, 7.5f), mats.CrimsonBanner);
    }

    private static void BuildVaultAlcove(Transform parent, string name, Vector3 gatePos, DesertMaterialBank mats)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = gatePos;
        root.isStatic = true;

        // Encloses the treasure alcove directly behind (+X) the SunSealGate
        CreateBlock(root.transform, "VaultWall_N", new Vector3(3.8f, 2.3f,  3.2f), new Vector3(7.6f, 4.6f, 0.9f), mats.RedStone);
        CreateBlock(root.transform, "VaultWall_S", new Vector3(3.8f, 2.3f, -3.2f), new Vector3(7.6f, 4.6f, 0.9f), mats.RedStone);
        CreateBlock(root.transform, "VaultWall_Back", new Vector3(7.4f, 2.3f, 0f), new Vector3(0.9f, 4.6f, 7.2f), mats.RedStone);
        CreateBlock(root.transform, "VaultRoof", new Vector3(3.8f, 4.75f, 0f), new Vector3(8.2f, 0.55f, 7.6f), mats.Sandstone);
    }

    private static void BuildSundialArenaDais(Transform parent, Vector3 center, DesertMaterialBank mats)
    {
        var root = new GameObject("Zone6_SundialDais");
        root.transform.SetParent(parent, false);
        root.transform.position = center;
        root.isStatic = true;

        var outerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        outerRing.name = "SundialOuterDisc_52m";
        outerRing.transform.SetParent(root.transform, false);
        outerRing.transform.localPosition = new Vector3(0f, 0.34f, 0f);
        outerRing.transform.localScale = new Vector3(52f, 0.42f, 52f);
        outerRing.GetComponent<Renderer>().sharedMaterial = mats.Sandstone;
        outerRing.isStatic = true;

        var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        innerDisc.name = "SundialBronzeDial_26m";
        innerDisc.transform.SetParent(root.transform, false);
        innerDisc.transform.localPosition = new Vector3(0f, 0.64f, 0f);
        innerDisc.transform.localScale = new Vector3(26f, 0.16f, 26f);
        innerDisc.GetComponent<Renderer>().sharedMaterial = mats.DarkStone;
        innerDisc.isStatic = true;

        // 12 radial bronze hour-lines inlaid flush on the sundial floor
        for (int h = 0; h < 12; h++)
        {
            float ang = h * 30f;
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = $"HourMarker_{h:00}";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localRotation = Quaternion.Euler(0f, ang, 0f);
            marker.transform.localPosition = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0.78f, 18.5f);
            marker.transform.localScale = new Vector3(0.55f, 0.08f, 11.0f);
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.GetComponent<Renderer>().sharedMaterial = mats.Bronze;
            marker.isStatic = true;
        }
    }

    private static void CreateSandstonePillar(Transform parent, string name, Vector3 pos, float height, Material stoneMat, Material capMat)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.isStatic = true;

        CreateBlock(root.transform, "Shaft", new Vector3(0f, height * 0.5f, 0f), new Vector3(1.55f, height, 1.55f), stoneMat);
        CreateBlock(root.transform, "Cap", new Vector3(0f, height + 0.25f, 0f), new Vector3(2.15f, 0.50f, 2.15f), capMat);
    }

    private static void PlaceGridCanopy(Transform parent, string name, Vector2 xz, float yawDeg, bool deployed, Vector2 size, float height, Func<float, float, float> groundY, DesertMaterialBank mats)
    {
        Vector2 snapped = Stage2ZoneManifest.SnapToKitGrid(xz);
        float cleanYaw = Mathf.Round(yawDeg / 90f) * 90f;
        PlaceShadeCanopy(parent, name, new Vector3(snapped.x, groundY(snapped.x, snapped.y), snapped.y), cleanYaw, deployed, size, height, mats);
    }

    private static void PlaceShadeCanopy(Transform parent, string name, Vector3 pos, float yawDeg, bool deployed, Vector2 size, float height, DesertMaterialBank mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        var canopy = go.AddComponent<SunShadeCanopy>();
        canopy.Configure(deployed, size, height, withPosts: true);
        canopy.BuildForEditor(mats.Wood, mats.ClothShade, mats.CrimsonBanner, mats.AnchorGold);
    }

    private static void PlaceWaterJar(Transform parent, string name, Vector3 pos, DesertMaterialBank mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var jar = go.AddComponent<WaterJarInteractable>();
        jar.BuildForEditor(mats.JarClay, mats.JarGlaze);
    }

    private static void PlaceLootChest(Transform parent, string id, string displayName, ChestTier tier, Vector3 pos, float yawDeg, LootPayload payload)
    {
        string prefabPath = tier == ChestTier.Common ? CommonChestPrefabPath : RareChestPrefabPath;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject go = prefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : new GameObject($"Chest_{id}");
        go.name = $"Chest_{id}";
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        var chest = go.GetComponent<LootChest>();
        if (chest == null) chest = go.AddComponent<LootChest>();
        chest.Configure(id, displayName, tier, payload, locked: false);

        var headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        var keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        var skew = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        var div = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerSpritePath);
        var dot = AssetDatabase.LoadAssetAtPath<Sprite>(EmberDotPath);
        chest.ConfigureVisualAssets(headerFont, bodyFont, keycap, skew, div, dot);
    }

    private static void PlaceEnemyZoneMarker(Transform parent, string name, Vector3 pos, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        // Lightweight marker sphere (disabled collider) kept consistent with Stage1 EnemyZone convention
        var sc = go.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = radius;
        sc.enabled = false;
    }

    private static void PlaceSunShaft(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        quad.transform.SetParent(parent, false);
        quad.transform.position = pos;
        quad.transform.rotation = Quaternion.Euler(14f, 22f, -26f);
        quad.transform.localScale = scale;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        var r = quad.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static void ScatterDesertRocks(Transform parent, Stage2TerrainRecipe.TerrainBuildResult recipe, Func<float, float, float> groundY, Material urpRockMat)
    {
        var prefabs = SandyRockPrefabPaths
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p))
            .Where(p => p != null)
            .ToArray();

        if (prefabs.Length == 0) return;

        var rng = new System.Random(Stage2ZoneManifest.RecipeSeed + 77);
        int placed = 0;

        // Deterministic rock clusters around canyon basin edges & steep mesas (strictly clear of roads & spawns!)
        for (int attempt = 0; attempt < 420 && placed < 96; attempt++)
        {
            float wx = (float)(rng.NextDouble() * 420.0 - 210.0);
            float wz = (float)(rng.NextDouble() * 420.0 - 210.0);

            // Keep central Zone 1 -> Zone 6 sightline spine & all road corridors completely clear
            if (IsTooCloseToRoadOrCenter(wx, wz, recipe)) continue;

            float slope = recipe.SampleSlopeDegWorld(wx, wz);
            if (slope < 8f || slope > 42f) continue;

            float wy = groundY(wx, wz);
            GameObject prefab = prefabs[rng.Next(prefabs.Length)];
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = $"SandyRock_{placed:000}";
            inst.transform.SetParent(parent, false);
            float scale = 1.6f + (float)rng.NextDouble() * 2.8f;
            // Sink slightly (-0.25 * scale) into slope so rock NEVER hovers above sloped terrain!
            inst.transform.SetPositionAndRotation(
                new Vector3(wx, wy - 0.22f * scale, wz),
                Quaternion.Euler((float)(rng.NextDouble() * 14.0 - 7.0), (float)(rng.NextDouble() * 360.0), (float)(rng.NextDouble() * 14.0 - 7.0)));
            inst.transform.localScale = Vector3.one * scale;
            inst.isStatic = true;
            if (urpRockMat != null)
            {
                foreach (var rend in inst.GetComponentsInChildren<Renderer>(true))
                {
                    rend.sharedMaterial = urpRockMat;
                    rend.shadowCastingMode = ShadowCastingMode.On;
                }
            }
            placed++;
        }
    }

    private static bool IsTooCloseToRoadOrCenter(float wx, float wz, Stage2TerrainRecipe.TerrainBuildResult recipe)
    {
        // Keep spawn corridor clear
        if (Vector2.Distance(new Vector2(wx, wz), Stage2ZoneManifest.SpawnXZ) < 22f) return true;

        // Keep zone centers clear for combat & landmarks
        foreach (var z in Stage2ZoneManifest.Zones)
        {
            if (Vector2.Distance(new Vector2(wx, wz), z.CenterXZ) < z.FlatRadius * 0.78f) return true;
        }

        // Keep road corridors >= 7.5m clear
        foreach (var road in recipe.Roads)
        {
            for (int i = 0; i < road.WorldPoints.Count; i += 2)
            {
                Vector3 rp = road.WorldPoints[i];
                float dx = wx - rp.x;
                float dz = wz - rp.z;
                if (dx * dx + dz * dz < 7.5f * 7.5f) return true;
            }
        }
        return false;
    }

    private static GameObject CreateBlock(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = scale;
        var r = cube.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        cube.isStatic = true;
        return cube;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // =========================================================================
    // URP MATERIALS & BUILD SETTINGS
    // =========================================================================
    private static DesertMaterialBank BuildDesertMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        return new DesertMaterialBank
        {
            Sandstone = SaveMat("Stage2_Sandstone.mat", lit, new Color(0.76f, 0.58f, 0.39f), 0f, 0.22f),
            RedStone = SaveMat("Stage2_RedSandstone.mat", lit, new Color(0.62f, 0.34f, 0.22f), 0f, 0.20f),
            DarkStone = SaveMat("Stage2_DarkBasalt.mat", lit, new Color(0.30f, 0.24f, 0.20f), 0.05f, 0.28f),
            Bronze = SaveMat("Stage2_AncientBronze.mat", lit, new Color(0.78f, 0.56f, 0.22f), 0.80f, 0.68f),
            Wood = SaveMat("Stage2_DesertTimber.mat", lit, new Color(0.32f, 0.21f, 0.14f), 0f, 0.22f),
            ClothShade = SaveMat("Stage2_SunCloth.mat", lit, new Color(0.84f, 0.70f, 0.48f), 0f, 0.12f),
            CrimsonBanner = SaveMat("Stage2_CrimsonBanner.mat", lit, new Color(0.66f, 0.17f, 0.11f), 0f, 0.18f),
            GymFloor = SaveMat("Stage2_GymFloor.mat", lit, new Color(0.74f, 0.60f, 0.42f), 0f, 0.15f),
            GymPass = SaveMat("Stage2_GymPass.mat", lit, new Color(0.28f, 0.68f, 0.42f), 0f, 0.25f),
            GymWarn = SaveMat("Stage2_GymWarn.mat", lit, new Color(0.88f, 0.64f, 0.20f), 0f, 0.25f),
            GymFail = SaveMat("Stage2_GymFail.mat", lit, new Color(0.78f, 0.24f, 0.18f), 0f, 0.25f),
            SunShaft = AssetDatabase.LoadAssetAtPath<Material>(SunShaftMatPath),
            JarClay = SaveMat("Stage2_JarClay.mat", lit, new Color(0.56f, 0.30f, 0.18f), 0f, 0.25f),
            JarGlaze = SaveMat("Stage2_JarGlaze.mat", lit, new Color(0.22f, 0.76f, 0.76f), 0.1f, 0.78f, new Color(0.14f, 0.52f, 0.56f) * 0.7f),
            MirrorFace = SaveMat("Stage2_MirrorFace.mat", lit, new Color(1.0f, 0.90f, 0.58f), 0.9f, 0.92f, new Color(1.0f, 0.78f, 0.25f) * 1.1f),
            SunBeam = SaveMat("Stage2_SunBeam.mat", unlit, new Color(1.0f, 0.84f, 0.34f, 0.92f), 0f, 0f),
            AnchorGold = SaveMat("Stage2_AnchorGold.mat", lit, new Color(0.95f, 0.68f, 0.20f), 0.5f, 0.65f, new Color(0.85f, 0.36f, 0.08f) * 1.2f),
            SolarSeal = SaveMat("Stage2_SolarSeal.mat", lit, new Color(0.88f, 0.42f, 0.14f), 0.2f, 0.50f, new Color(0.85f, 0.35f, 0.08f) * 0.8f),
            SandyRock = BuildSandyRockMaterial(lit),
        };
    }

    private static Material BuildSandyRockMaterial(Shader lit)
    {
        Material m = SaveMat("Stage2_SandyRock.mat", lit, new Color(0.88f, 0.72f, 0.52f), 0f, 0.16f);
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRockAlbedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRockNormalPath);
        if (albedo != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildUrpTerrainMaterial()
    {
        Shader terrainLit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (terrainLit == null) return null;
        string path = $"{MatDir}/Stage2_TerrainLit.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(terrainLit);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.shader = terrainLit;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material SaveMat(string fileName, Shader shader, Color color, float metallic, float smoothness, Color? emission = null)
    {
        string path = $"{MatDir}/{fileName}";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else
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
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void EnsureBuildSettingsRegistered()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => string.Equals(s.path, Stage2ZoneManifest.Stage2ScenePath, StringComparison.OrdinalIgnoreCase)))
        {
            scenes.Add(new EditorBuildSettingsScene(Stage2ZoneManifest.Stage2ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    private static void EnsureFolder(string assetPath)
    {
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
