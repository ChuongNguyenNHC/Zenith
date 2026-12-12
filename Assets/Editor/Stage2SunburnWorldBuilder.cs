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
    private const string TexBasaltFloorPath = "Assets/Boss/VFX/Textures/FX_BasaltFloor_Albedo.png";
    private const string TexLavaEmissivePath = "Assets/Boss/VFX/Textures/FX_LavaFloor_Emission.png";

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

    private const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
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
        public Material AltarCourtFloor;
        public Material AltarInnerDial;
        public Material ImperialGold;
        public Material SolarCoreGlow;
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
        ZenithEncounterBuilderUtility.EnsureEnemyFbxHumanoidAvatars();
        ZenithEncounterBuilderUtility.UpgradeEnemyAnimatorLocomotion();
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
        Transform tSupplies = CreateChild(root.transform, "08_WorldSupplyCaches");
        Transform tPortals = CreateChild(root.transform, "09_StagePortalsAndTriggers");

        // Instantiate Terrain with persisted TerrainData
        GameObject terrainGo = Terrain.CreateTerrainGameObject(terrainData);
        terrainGo.name = "Stage2_SunburnTerrain";
        terrainGo.transform.SetParent(tTerrain, false);
        terrainGo.transform.position = new Vector3(-Stage2ZoneManifest.HalfWorldSize, 0f, -Stage2ZoneManifest.HalfWorldSize);
        terrainGo.isStatic = true;

        Terrain terrain = terrainGo.GetComponent<Terrain>();
        terrain.drawInstanced = true;
        terrain.heightmapPixelError = 2f;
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
        Vector3 GroundPt(float wx, float wz) => new Vector3(wx, GroundY(wx, wz), wz);
        float FootprintMaxY(float wx, float wz, float halfExt)
        {
            float y = GroundY(wx, wz);
            y = Mathf.Max(y, GroundY(wx - halfExt, wz - halfExt));
            y = Mathf.Max(y, GroundY(wx + halfExt, wz - halfExt));
            y = Mathf.Max(y, GroundY(wx - halfExt, wz + halfExt));
            y = Mathf.Max(y, GroundY(wx + halfExt, wz + halfExt));
            return y;
        }
        Material flameMat = AssetDatabase.LoadAssetAtPath<Material>(ZenithEncounterBuilderUtility.FlameMatPath);

        // ---------------------------------------------------------------------
        // ZONE 1: Sun Gate & Water Post (0, -162) — Safe Onboarding & Return Portal
        // ---------------------------------------------------------------------
        Transform z1Arch = CreateChild(tLandmarks, "Zone1_SunGate");
        // Monumental Canyon Sun Gate framed directly in front of Spawn looking North toward Zone 6 Obelisk
        BuildSandstoneArch(z1Arch, "Arch_5.0x5.2m_SunGate", GroundPt(0f, -155f), 0f, 5.0f, 5.2f, 2.0f, mats.Sandstone, mats.CrimsonBanner, mats.Bronze, flameMat);
        // 3 Intermittent Shade Pergolas snapped to 2.5m kit grid (yaw multiples of 90°)
        PlaceGridCanopy(tSunburn, "Z1_Pergola_West_5x5m", new Vector2(-12.5f, -162.5f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z1_Pergola_East_5x5m", new Vector2(12.5f, -157.5f), 90f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z1_Pergola_North_5x5m", new Vector2(0f, -140.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.8f, GroundY, mats);
        // Onboarding Water Jars
        PlaceWaterJar(tSunburn, "Z1_WaterJar_01", GroundPt(-5.5f, -165f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_02", GroundPt(6.0f, -162f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_03", GroundPt(-8.5f, -148f), mats);
        PlaceWaterJar(tSunburn, "Z1_WaterJar_04", GroundPt(9.5f, -144f), mats);
        PlaceLootChest(tChests, "stage2_z1_gate_chest", "Rương Trạm Nắng", ChestTier.Common,
            GroundPt(-17.5f, -162.5f), 90f,
            new LootPayload { gold = 350, stoneTier1 = 5, herbalPoultice = 2, throwingKunai = 2 });
        // Zone 1 Onboarding Physical Supply Pickups
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z1_Supply_Poultice", WorldLootKind.HerbalPoultice, 1, GroundPt(-7.5f, -158f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z1_Supply_Kunai", WorldLootKind.ThrowingKunai, 2, GroundPt(7.5f, -152f));
        // Return Portal to Dojo Hub (East flank of Zone 1 onboarding yard)
        ZenithEncounterBuilderUtility.PlaceStagePortal(
            tPortals,
            "Portal_S2_ReturnDojo",
            GroundPt(17.5f, -168f),
            yawDeg: -135f,
            targetScene: "ZenithUnity",
            titleKey: "portalDojoTitle",
            subtitleKey: "portalDojoSub",
            actionKey: "portalDojoAct",
            accentColor: new Color(0.90f, 0.72f, 0.34f, 1f),
            stoneMat: mats.Sandstone,
            trimMat: mats.Bronze);

        // ---------------------------------------------------------------------
        // ZONE 2: Abandoned Waystation (-114, -76) — Kunai Canopies & 2 Camps (5 Enemies)
        // ---------------------------------------------------------------------
        PlaceZoneBanner(tPortals, "ZoneBanner_Z2", GroundPt(-114f, -76f), "zoneS2Z2Title", "zoneS2Z2Sub", 28f);
        Transform z2Arch = CreateChild(tLandmarks, "Zone2_DesertWaystation");
        PlaceDesertWaystation(z2Arch, new Vector3(-125f, FootprintMaxY(-125f, -85f, 5f), -85f), 90f, mats);
        PlaceGridCanopy(tSunburn, "Z2_Pergola_South_5x5m", new Vector2(-107.5f, -90.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z2_KunaiCanopy_Center_5x5m", new Vector2(-112.5f, -72.5f), 0f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z2_KunaiCanopy_North_5x5m", new Vector2(-105.0f, -62.5f), 90f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_01", GroundPt(-118f, -76f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_02", GroundPt(-104f, -82f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_03", GroundPt(-112f, -60f), mats);
        PlaceWaterJar(tSunburn, "Z2_WaterJar_04", GroundPt(-124f, -68f), mats);
        PlaceLootChest(tChests, "stage2_z2_waystation_chest", "Rương Dịch Trạm", ChestTier.Common,
            GroundPt(-130f, -72f), 90f,
            new LootPayload { gold = 450, stoneTier1 = 6, focusTea = 1, throwingKunai = 3 });
        LootChest z2HiddenChest = PlaceLootChest(tChests, "stage2_z2_hidden_chest", "Rương Bạch Hổ Hoàng Sa", ChestTier.Rare,
            GroundPt(-136f, -92f), 45f,
            new LootPayload { gold = 700, stoneTier1 = 4, stoneTier2 = 4, ironSkinTonic = 1, unlockAccessoryId = "tiger_beads" },
            locked: true);
        // Camp Z2-A (1 Duelist, 1 Assassin) -> teaches shooting Kunai Canopy mid-fight
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z2_A_Waystation", GroundPt(-112f, -76f), new[]
        {
            (EnemyArchetypeId.SunDuelist,   GroundPt(-114.5f, -77.5f), 145f),
            (EnemyArchetypeId.DuneAssassin, GroundPt(-109.0f, -74.0f), 175f),
        });
        // Camp Z2-B (1 Duelist, 2 Assassins) -> unseals Tiger Beads chest!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z2_B_RuinsGuard", GroundPt(-102f, -64f), new[]
        {
            (EnemyArchetypeId.SunDuelist,   GroundPt(-102.0f, -63.0f), 190f),
            (EnemyArchetypeId.DuneAssassin, GroundPt(-105.5f, -66.0f), 160f),
            (EnemyArchetypeId.DuneAssassin, GroundPt( -98.5f, -65.5f), 210f),
        }, linkedChest: z2HiddenChest);

        // ---------------------------------------------------------------------
        // ZONE 3: Scorched Sand Canyon (-116, 42) — Solar Flare Arches & 2 Camps (5 Enemies)
        // ---------------------------------------------------------------------
        PlaceZoneBanner(tPortals, "ZoneBanner_Z3", GroundPt(-116f, 42f), "zoneS2Z3Title", "zoneS2Z3Sub", 28f);
        Transform z3Arch = CreateChild(tLandmarks, "Zone3_SolarCanyon");
        Vector2[] z3Arches = { new Vector2(-125f, 15f), new Vector2(-120f, 32.5f), new Vector2(-115f, 50f), new Vector2(-97.5f, 52.5f) };
        float[] z3Yaws = { 0f, 0f, 0f, 90f };
        for (int i = 0; i < z3Arches.Length; i++)
        {
            Vector2 p = Stage2ZoneManifest.SnapToKitGrid(z3Arches[i]);
            BuildSandstoneArch(z3Arch, $"Z3_ShadeArch_{i}_4.0x4.2m", GroundPt(p.x, p.y), z3Yaws[i], 4.0f, 4.2f, 3.6f, mats.RedStone, mats.Sandstone, mats.Bronze, flameMat);
        }
        PlaceGridCanopy(tSunburn, "Z3_KunaiCanopy_Mid_5x5m", new Vector2(-110f, 40f), 0f, false, new Vector2(5.5f, 5.5f), 3.7f, GroundY, mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_01", GroundPt(-122f, 22f), mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_02", GroundPt(-112f, 42f), mats);
        PlaceWaterJar(tSunburn, "Z3_WaterJar_03", GroundPt(-104f, 54f), mats);
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z3_Supply_Poultice", WorldLootKind.HerbalPoultice, 2, GroundPt(-123f, 26f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z3_Supply_Kunai", WorldLootKind.ThrowingKunai, 2, GroundPt(-114f, 46f));
        LootChest z3CanyonChest = PlaceLootChest(tChests, "stage2_z3_canyon_chest", "Rương Vô Cực Hẻm Cát", ChestTier.Rare,
            GroundPt(-135f, 52f), 90f,
            new LootPayload { gold = 750, stoneTier2 = 5, herbalPoultice = 2, throwingKunai = 2, unlockAccessoryId = "void_sigil" },
            locked: true);
        // Camp Z3-A (1 Enforcer, 1 Assassin)
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z3_A_CanyonEntry", GroundPt(-118f, 36f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, GroundPt(-118.5f, 37.5f), 180f),
            (EnemyArchetypeId.DuneAssassin,  GroundPt(-115.0f, 35.0f), 165f),
        });
        // Camp Z3-B (1 Enforcer, 2 Duelists) -> unseals Void Sigil chest!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z3_B_CanyonAmbush", GroundPt(-105f, 50f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, GroundPt(-105.0f, 50.5f), 210f),
            (EnemyArchetypeId.SunDuelist,    GroundPt(-108.0f, 48.0f), 190f),
            (EnemyArchetypeId.SunDuelist,    GroundPt(-102.0f, 52.0f), 230f),
        }, linkedChest: z3CanyonChest);

        // ---------------------------------------------------------------------
        // ZONE 4: Bronze Mirror Ruins (0, 46) — Mirror Vault (Jade Sun Fan) & 3 Camps (7 Enemies)
        // ---------------------------------------------------------------------
        PlaceZoneBanner(tPortals, "ZoneBanner_Z4", GroundPt(0f, 46f), "zoneS2Z4Title", "zoneS2Z4Sub", 30f);
        Transform z4Arch = CreateChild(tLandmarks, "Zone4_MirrorRuins");
        BuildDesertPavilion(z4Arch, "Z4_DesertOutpostPavilion", GroundPt(-17.5f, 47.5f), 90f, mats);
        PlaceGridCanopy(tSunburn, "Z4_Pergola_South_5x5m", new Vector2(12.5f, 35.0f), 0f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);
        PlaceGridCanopy(tSunburn, "Z4_Pergola_North_5x5m", new Vector2(-10.0f, 62.5f), 90f, true, new Vector2(5.0f, 5.0f), 3.6f, GroundY, mats);

        // Bronze Sun Mirror Puzzle -> unseals East Treasure Vault alcove containing NEW Jade Sun Fan!
        PlaceBronzeSunMirror(tSunburn, "Z4_BronzeSunMirror_Main", GroundPt(2.5f, 47.5f), sun, startYawDeg: 45f, stepDeg: 45f, maxDist: 36f, mats.Sandstone, mats.Bronze, mats);
        PlaceBronzeSunMirror(tSunburn, "Z4_BronzeSunMirror_Relay", GroundPt(-5.0f, 37.5f), sun, startYawDeg: 315f, stepDeg: 45f, maxDist: 32f, mats.Sandstone, mats.Bronze, mats);

        Vector3 vaultGatePos = GroundPt(20.0f, 47.5f);
        BuildVaultAlcove(z4Arch, "Z4_SolarVaultAlcove", vaultGatePos, mats, flameMat);
        var z4GateGo = new GameObject("Z4_SunSealGate");
        z4GateGo.transform.SetParent(tSunburn, false);
        z4GateGo.transform.position = vaultGatePos;
        z4GateGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var z4Gate = z4GateGo.AddComponent<SunSealGate>();
        z4Gate.Configure(new Vector3(3.6f, 3.6f, 0.7f), 1.2f);
        z4Gate.BuildForEditor(mats.DarkStone, mats.SolarSeal);

        // Vault Chest (Behind SunSealGate) -> unlocks NEW Stage 2 Sunburn Relic: QUẠT NGỌC TỊ HỎA!
        PlaceLootChest(tChests, "stage2_z4_mirror_vault_chest", "Rương Mật Thất Tị Hỏa", ChestTier.Boss,
            GroundPt(24.5f, 47.5f), 270f,
            new LootPayload { gold = 900, stoneTier2 = 6, stoneTier3 = 2, focusTea = 2, unlockAccessoryId = "jade_sun_fan" });

        // North Terrace Chest (Locked by Z4-C) -> unlocks THUNDER RING right before Zone 5 Lakebed!
        LootChest z4ThunderChest = PlaceLootChest(tChests, "stage2_z4_thunder_chest", "Rương Lôi Đình Cổ Trấn", ChestTier.Rare,
            GroundPt(9.5f, 66.0f), 200f,
            new LootPayload { gold = 720, stoneTier1 = 5, stoneTier2 = 4, throwingKunai = 2, unlockAccessoryId = "thunder_ring" },
            locked: true);

        PlaceWaterJar(tSunburn, "Z4_WaterJar_01", GroundPt(6f, 42f), mats);
        PlaceWaterJar(tSunburn, "Z4_WaterJar_02", GroundPt(-6f, 54f), mats);
        PlaceWaterJar(tSunburn, "Z4_WaterJar_03", GroundPt(14f, 56f), mats);
        // Camp Z4-A (2 Duelists) at South Entry
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z4_A_SouthEntry", GroundPt(4f, 28f), new[]
        {
            (EnemyArchetypeId.SunDuelist, GroundPt(1.5f, 28f), 180f),
            (EnemyArchetypeId.SunDuelist, GroundPt(6.5f, 28f), 180f),
        });
        // Camp Z4-B (1 Enforcer, 1 Duelist, 1 Assassin) defending Bronze Sun Mirrors
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z4_B_MirrorPlaza", GroundPt(0f, 46f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, GroundPt( 0.0f, 45.0f), 180f),
            (EnemyArchetypeId.SunDuelist,    GroundPt(-4.0f, 47.5f), 150f),
            (EnemyArchetypeId.DuneAssassin,  GroundPt( 5.0f, 50.5f), 210f),
        });
        // Camp Z4-C (1 Enforcer, 1 Assassin) -> unseals Thunder Ring chest!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z4_C_NorthSteps", GroundPt(0f, 64f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, GroundPt( 1.5f, 64.5f), 190f),
            (EnemyArchetypeId.DuneAssassin,  GroundPt(-3.0f, 63.0f), 160f),
        }, linkedChest: z4ThunderChest);

        // ---------------------------------------------------------------------
        // ZONE 5: Cracked Dry Lakebed (122, 34) — Wind Banner + 2 Camps (6 Enemies)
        // ---------------------------------------------------------------------
        PlaceZoneBanner(tPortals, "ZoneBanner_Z5", GroundPt(122f, 34f), "zoneS2Z5Title", "zoneS2Z5Sub", 30f);
        Transform z5Arch = CreateChild(tLandmarks, "Zone5_DryLakebed");
        Vector3 z5Center = GroundPt(122f, 34f);
        var windTowerGo = new GameObject("Z5_WindBannerShadeTower");
        windTowerGo.transform.SetParent(tSunburn, false);
        windTowerGo.transform.position = z5Center;
        var windTower = windTowerGo.AddComponent<SundialGnomonRotator>();
        windTower.Configure(degPerSec: 22f, length: 15f, width: 3.8f, heightY: 4.2f, obeliskH: 14f, buildGeo: true);
        windTower.BuildForEditor(mats.RedStone, mats.Bronze, mats.CrimsonBanner);

        // Ring of 5 Water Jars around the scorched lakebed (peak Thunder Ring wet AoE showcase!)
        for (int i = 0; i < 5; i++)
        {
            float ang = i * (360f / 5f) * Mathf.Deg2Rad;
            float jx = 122f + Mathf.Cos(ang) * 14.5f;
            float jz = 34f + Mathf.Sin(ang) * 14.5f;
            PlaceWaterJar(tSunburn, $"Z5_LakeWaterJar_{i:00}", GroundPt(jx, jz), mats);
        }
        // Perimeter KayKit-dressed Sandstone Pillars around lakebed shore
        for (int i = 0; i < 4; i++)
        {
            float ang = (45f + i * 90f) * Mathf.Deg2Rad;
            float px = 122f + Mathf.Cos(ang) * 24f;
            float pz = 34f + Mathf.Sin(ang) * 24f;
            CreateSandstonePillar(z5Arch, $"Z5_ShorePillar_{i}", GroundPt(px, pz), 5.5f, mats.RedStone, mats.Bronze, mats.CrimsonBanner, flameMat);
        }
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z5_Supply_FocusTea", WorldLootKind.FocusTea, 2, GroundPt(109f, 32f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z5_Supply_IronTonic", WorldLootKind.IronSkinTonic, 1, GroundPt(132f, 22f));
        LootChest z5LakeChest = PlaceLootChest(tChests, "stage2_z5_lakebed_chest", "Rương Thiết Mộc Lòng Hồ", ChestTier.Rare,
            GroundPt(144f, 44f), 225f,
            new LootPayload { gold = 800, stoneTier2 = 5, stoneTier3 = 1, ironSkinTonic = 2, unlockAccessoryId = "iron_gourd" },
            locked: true);
        // Camp Z5-A (1 Enforcer, 1 Duelist, 2 Assassins) -> unseals Iron Gourd chest!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z5_A_LakebedElite", GroundPt(122f, 24f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, GroundPt(122.0f, 24.5f), 195f),
            (EnemyArchetypeId.SunDuelist,    GroundPt(118.0f, 26.5f), 160f),
            (EnemyArchetypeId.DuneAssassin,  GroundPt(126.5f, 25.0f), 220f),
            (EnemyArchetypeId.DuneAssassin,  GroundPt(121.5f, 20.5f), 180f),
        }, linkedChest: z5LakeChest);
        // Camp Z5-B (2 Duelists) on East Shore
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z5_B_EastShore", GroundPt(136f, 42f), new[]
        {
            (EnemyArchetypeId.SunDuelist, GroundPt(134.0f, 40.5f), 220f),
            (EnemyArchetypeId.SunDuelist, GroundPt(138.0f, 43.5f), 240f),
        });

        // ---------------------------------------------------------------------
        // ZONE 6: Zenith Sundial Arena (0, 170) — Imperial Solar Sanctuary, Vanguard (3 Elites), Solar Crown Ring & Summit Portal!
        // ---------------------------------------------------------------------
        PlaceZoneBanner(tPortals, "ZoneBanner_Z6", GroundPt(0f, 170f), "zoneS2Z6Title", "zoneS2Z6Sub", 32f);
        Transform z6Arch = CreateChild(tLandmarks, "Zone6_SundialSummit");
        float z6RimMaxY = FootprintMaxY(0f, 170f, 18f);
        Vector3 z6Center = new Vector3(0f, z6RimMaxY, 170f);
        BuildSundialArenaDais(z6Arch, z6Center, mats, flameMat);

        Vector3 Z6SurfacePt(float wx, float wz)
        {
            float gy = GroundY(wx, wz);
            float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(z6Center.x, z6Center.z));
            float daisY = dist <= 13.0f ? (z6Center.y + 0.58f)
                : (dist <= 26.0f ? (z6Center.y + 0.40f) : gy);
            return new Vector3(wx, Mathf.Max(gy, daisY), wz);
        }

        // Monumental Rotating Sundial Gnomon + Sculpted 30m Imperial Solar Stele (visible from Spawn!)
        var sundialGo = new GameObject("Z6_ZenithSundialObelisk");
        sundialGo.transform.SetParent(tSunburn, false);
        sundialGo.transform.position = Z6SurfacePt(z6Center.x, z6Center.z);
        var sundial = sundialGo.AddComponent<SundialGnomonRotator>();
        sundial.Configure(
            degPerSec: 18f,
            length: 22f,
            width: 4.4f,
            heightY: 4.6f,
            obeliskH: Stage2ZoneManifest.PrimaryLandmarkObeliskHeight,
            buildGeo: true);
        sundial.BuildForEditor(mats.Sandstone, mats.ImperialGold, mats.CrimsonBanner);
        // Dress Obelisk base with 4 KayKit sculpted temple columns & corner fire braziers + glowing solar core material
        Transform coreOrb = sundialGo.transform.Find("SolarCrownCoreOrb");
        if (coreOrb != null && mats.SolarCoreGlow != null)
        {
            coreOrb.GetComponent<Renderer>().sharedMaterial = mats.SolarCoreGlow;
        }
        for (int b = 0; b < 4; b++)
        {
            float bang = (45f + b * 90f) * Mathf.Deg2Rad;
            Vector3 bLocal = new Vector3(Mathf.Cos(bang) * 2.45f, 0f, Mathf.Sin(bang) * 2.45f);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(sundialGo.transform, $"ObeliskButtress_{b}", "pillar_decorated", mats.RedStone, bLocal, b * 90f, 1.05f, addCollider: false);
            if (flameMat != null)
            {
                ZenithEncounterBuilderUtility.CreateBrazierFlame(sundialGo.transform, $"ObeliskCornerFlame_{b}", bLocal + Vector3.up * 2.35f, flameMat);
            }
        }

        // 4 Grand Corner Solar Brazier Sanctuary Towers + 4 Outer Ruined Monoliths + 4 Water Jars seated flush on the Dais
        for (int i = 0; i < 4; i++)
        {
            float ang = (45f + i * 90f) * Mathf.Deg2Rad;
            float px = z6Center.x + Mathf.Cos(ang) * 21.5f;
            float pz = z6Center.z + Mathf.Sin(ang) * 21.5f;
            CreateZone6SolarTower(z6Arch, $"Z6_SundialPillar_{i}", Z6SurfacePt(px, pz), 45f + i * 90f, mats, flameMat);

            // Outer ruined sandstone colonnade pillars & sculpted rubble framing the summit skyline
            float rAng = (22.5f + i * 90f) * Mathf.Deg2Rad;
            float rx = z6Center.x + Mathf.Cos(rAng) * 23.8f;
            float rz = z6Center.z + Mathf.Sin(rAng) * 23.8f;
            Vector3 ruinPt = Z6SurfacePt(rx, rz);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(z6Arch, $"Z6_PerimeterColumn_{i}", "column", mats.Sandstone, ruinPt, i * 90f, 1.35f, addCollider: true);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(z6Arch, $"Z6_PerimeterRubble_{i}", "rubble_half", mats.RedStone, ruinPt + new Vector3(1.1f, 0f, -0.8f), i * 75f, 0.72f, addCollider: false);

            float jx = z6Center.x + Mathf.Cos(ang + 0.45f) * 16.0f;
            float jz = z6Center.z + Mathf.Sin(ang + 0.45f) * 16.0f;
            PlaceWaterJar(tSunburn, $"Z6_ArenaWaterJar_{i:00}", Z6SurfacePt(jx, jz), mats);
        }

        // Volumetric Sun Shafts framing Zone 1 Gate & Zone 6 Obelisk
        if (mats.SunShaft != null)
        {
            PlaceSunShaft(tAtmos, "SunShaft_Zone1Gate", new Vector3(0f, GroundY(0f, -150f) + 14f, -150f), new Vector3(14f, 34f, 1f), mats.SunShaft);
            PlaceSunShaft(tAtmos, "SunShaft_Zone6Summit", z6Center + new Vector3(0f, 22f, 0f), new Vector3(24f, 52f, 1f), mats.SunShaft);
        }

        // Pre-Vanguard Supply Cache
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z6_Supply_Poultice", WorldLootKind.HerbalPoultice, 2, GroundPt(-8f, 140f));
        ZenithEncounterBuilderUtility.PlaceWorldSupplyPickup(tSupplies, "Z6_Supply_IronTonic", WorldLootKind.IronSkinTonic, 1, GroundPt(8f, 140f));

        // Summit Boss Chest -> unlocks NEW Stage 2 Sunburn Relic: NHẬT LUÂN KHUYÊN!
        LootChest z6SummitChest = PlaceLootChest(tChests, "stage2_z6_summit_chest", "Rương Thiên Đỉnh Nhật Luân", ChestTier.Boss,
            Z6SurfacePt(-21f, 178f), 120f,
            new LootPayload { gold = 1400, stoneTier2 = 6, stoneTier3 = 4, herbalPoultice = 2, focusTea = 2, unlockAccessoryId = "solar_crown_ring" },
            locked: true);

        // Final Summit Gate -> LavaBossArena (sealed until Zone 6 Solar Alignment Ritual converges all 3 Sundial Mirrors!)
        StageTransitionPortal summitBossPortal = ZenithEncounterBuilderUtility.PlaceStagePortal(
            tPortals,
            "Portal_S2_ToLavaBossArena",
            Z6SurfacePt(0f, 198f),
            yawDeg: 180f,
            targetScene: "LavaBossArena",
            titleKey: "portalName",
            subtitleKey: "portalSubtitle",
            actionKey: "portalChallenge",
            accentColor: new Color(0.92f, 0.28f, 0.14f, 1f),
            stoneMat: mats.DarkStone,
            trimMat: mats.Bronze,
            locked: true,
            lockedKey: "portalSolarRitualLocked");

        // Zone 6 Summit Progression Mechanism: Solar Alignment Ritual (Hoi Tu 3 Guong Nhat Quy)
        // 3 rotatable Bronze Sun Mirrors positioned cleanly around the Dais (clear of corner towers, jars & south walk ramp x=0).
        // Each mirror starts 2 [E]-steps off-angle; aligning 1/3 -> 2/3 -> 3/3 accelerates the Sundial Gnomon, triggers Solar Flare pressure,
        // and fires a golden Conduit Beam straight north to break Portal_S2_ToLavaBossArena's seal WITHOUT requiring clearing all enemies!
        BronzeSunMirror z6MirrorWest = PlaceBronzeSunMirror(
            tSunburn, "Z6_SolarMirror_West", Z6SurfacePt(z6Center.x - 17.5f, z6Center.z),
            sun, startYawDeg: 0f, stepDeg: 45f, maxDist: 28f, mats.RedStone, mats.ImperialGold, mats);
        BronzeSunMirror z6MirrorEast = PlaceBronzeSunMirror(
            tSunburn, "Z6_SolarMirror_East", Z6SurfacePt(z6Center.x + 17.5f, z6Center.z),
            sun, startYawDeg: 180f, stepDeg: 45f, maxDist: 28f, mats.RedStone, mats.ImperialGold, mats);
        BronzeSunMirror z6MirrorSE = PlaceBronzeSunMirror(
            tSunburn, "Z6_SolarMirror_SouthEast", Z6SurfacePt(z6Center.x + 11.314f, z6Center.z - 11.314f),
            sun, startYawDeg: 225f, stepDeg: 45f, maxDist: 28f, mats.RedStone, mats.ImperialGold, mats);

        var altarGo = new GameObject("Z6_SolarAlignmentAltar");
        altarGo.transform.SetParent(tSunburn, false);
        altarGo.transform.position = Z6SurfacePt(z6Center.x, z6Center.z);
        var altar = altarGo.AddComponent<SolarAlignmentAltar>();
        altar.Configure(
            new[] { z6MirrorWest, z6MirrorEast, z6MirrorSE },
            summitBossPortal,
            sundial,
            flare,
            chargeSec: 0.45f,
            baseSpeedDeg: 18f,
            speedStepDeg: 6f);
        altar.BuildForEditor(
            mats.ImperialGold,
            mats.SolarSeal,
            mats.SolarCoreGlow,
            mats.SunBeam,
            new[] { z6MirrorWest.transform.position, z6MirrorEast.transform.position, z6MirrorSE.transform.position });

        // Camp Z6-Vanguard (2 Solar Enforcers, 1 Dune Assassin) -> pressures the mirror ritual & unseals optional Solar Crown Ring Boss Chest!
        ZenithEncounterBuilderUtility.BuildEncounterCamp(tEnemyZones, "Z6_Vanguard_Sundial", Z6SurfacePt(0f, 180f), new[]
        {
            (EnemyArchetypeId.SolarEnforcer, Z6SurfacePt(-6.0f, 178.0f), 165f),
            (EnemyArchetypeId.SolarEnforcer, Z6SurfacePt( 6.0f, 178.0f), -165f),
            (EnemyArchetypeId.DuneAssassin,  Z6SurfacePt( 0.0f, 182.5f), 180f),
        }, linkedChest: z6SummitChest);

        // ---------------------------------------------------------------------
        // DESERT ROCK DRESSING (Strict Firewatch 3-rock rule, URP Lit SandyRock mat, never blocking roads)
        // ---------------------------------------------------------------------
        ScatterDesertRocks(tRocks, recipe, GroundY, mats.SandyRock);

        // ---------------------------------------------------------------------
        // PLAYER SPAWN (Zone 1 facing North toward Obelisk, Sunburn active!) & 8-Relic UI Wiring
        // ---------------------------------------------------------------------
        Vector2 spXZ = Stage2ZoneManifest.SpawnXZ;
        Vector3 spawnPos = new Vector3(spXZ.x, GroundY(spXZ.x, spXZ.y) + 0.96f, spXZ.y);
        AttachPlayerForSunburn(scene, spawnPos, Quaternion.LookRotation(Stage2ZoneManifest.SpawnForward, Vector3.up), sun);
        ZenithEncounterBuilderUtility.WireAll8RelicsIntoActiveSceneUI();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Stage2ZoneManifest.Stage2ScenePath);
        Debug.Log($"[Stage2SunburnWorldBuilder] Saved Stage 2: {Stage2ZoneManifest.Stage2ScenePath} (10 camps / 26 enemies, 8 chests, 8 relics, 2 portals).");
    }

    // =========================================================================
    // TERRAIN PERSISTENCE (Persist Asset FIRST -> Splat AFTER!)
    // =========================================================================
    /// <summary>Restores only the generated terrain asset, preserving all scene references and its GUID.</summary>
    public static void RepairTerrainDataOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before repairing terrain data.");

        string path = Stage2ZoneManifest.TerrainDataPath;
        string metaPath = path + ".meta";
        byte[] previousData = File.ReadAllBytes(path);
        byte[] previousMeta = File.ReadAllBytes(metaPath);
        if (previousData.Length >= 48)
        {
            long declaredSize = 0;
            for (int i = 24; i < 32; i++) declaredSize = (declaredSize << 8) | previousData[i];
            if (declaredSize == previousData.LongLength && AssetDatabase.LoadAssetAtPath<TerrainData>(path) != null)
            {
                Debug.Log("[Stage2SunburnWorldBuilder] TerrainData is already readable; repair skipped.");
                return;
            }
        }
        string guid = AssetDatabase.AssetPathToGUID(path);
        if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("TerrainData GUID is missing.");

        var layerNames = new[]
        {
            "Stage2_Layer0_SunSand", "Stage2_Layer1_RedClay",
            "Stage2_Layer2_CanyonRock", "Stage2_Layer3_PackedRoad"
        };
        TerrainLayer[] layers = layerNames.Select(name =>
            AssetDatabase.LoadAssetAtPath<TerrainLayer>($"{MatDir}/{name}.terrainlayer")).ToArray();
        if (layers.Any(layer => layer == null))
            throw new InvalidOperationException("All four existing terrain layers are required for repair.");

        var recipe = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);
        string temporaryPath = AssetDatabase.GenerateUniqueAssetPath($"{MatDir}/_TerrainRepair.asset");
        try
        {
            // Stage a complete persisted asset so height/splat subassets are saved before replacement.
            var staged = CreateAndPersistTerrainData(recipe, temporaryPath, layers);
            staged.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(staged);
            AssetDatabase.SaveAssetIfDirty(staged);
            File.Copy(temporaryPath, path, overwrite: true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

            var repaired = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (repaired == null || repaired.heightmapResolution != recipe.HeightRes ||
                repaired.alphamapResolution != recipe.AlphaRes || repaired.terrainLayers.Length != layers.Length ||
                AssetDatabase.AssetPathToGUID(path) != guid || !File.ReadAllBytes(metaPath).SequenceEqual(previousMeta))
                throw new InvalidDataException("TerrainData repair failed validation or changed its GUID.");

            Debug.Log($"[Stage2SunburnWorldBuilder] Repaired only TerrainData: seed={recipe.Seed}, " +
                $"heightHash=0x{recipe.HeightHash:X16}, GUID={guid}, bytes={new FileInfo(path).Length}");
        }
        catch
        {
            File.WriteAllBytes(path, previousData);
            File.WriteAllBytes(metaPath, previousMeta);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            throw;
        }
        finally
        {
            AssetDatabase.DeleteAsset(temporaryPath);
        }
    }

    private static TerrainData CreateAndPersistTerrainData(Stage2TerrainRecipe.TerrainBuildResult recipe,
        string assetPath = null, TerrainLayer[] existingLayers = null)
    {
        assetPath = assetPath ?? Stage2ZoneManifest.TerrainDataPath;
        TerrainLayer[] layers = existingLayers ?? CreateOrUpdateTerrainLayers();

        // Remove stale asset cleanly so regeneration is 100% deterministic
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath) != null)
        {
            AssetDatabase.DeleteAsset(assetPath);
        }

        var td = new TerrainData();
        // 1. Lock resolutions & world size FIRST (Unity 6 Terrain manual)
        td.heightmapResolution = Stage2ZoneManifest.HeightmapResolution;
        td.alphamapResolution = Stage2ZoneManifest.AlphamapResolution;
        td.SetDetailResolution(Stage2ZoneManifest.DetailResolution, Stage2ZoneManifest.DetailResolutionPerPatch);
        td.size = new Vector3(Stage2ZoneManifest.WorldSize, Stage2ZoneManifest.MaxTerrainHeight, Stage2ZoneManifest.WorldSize);

        // 2. Persist TerrainData asset BEFORE painting splat alphamaps (prevents world.splat_lost!)
        AssetDatabase.CreateAsset(td, assetPath);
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
            "ZenithLootChests", "BossArenaPortal", "ZenithDojoExpeditionPortals",
            "Stage1_MountainForest", "Stage2_SunburnGym", "Stage2_SunburnRidge", "Directional Light"
        };

        var toDestroy = new HashSet<GameObject>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (dojoRootNames.Contains(r.name)) toDestroy.Add(r);
            foreach (var p in r.GetComponentsInChildren<BossArenaPortalInteractable>(true)) toDestroy.Add(p.gameObject);
            foreach (var sp in r.GetComponentsInChildren<StageTransitionPortal>(true)) toDestroy.Add(sp.gameObject);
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
        var sensorSo = new SerializedObject(sensor);
        var sunProp = sensorSo.FindProperty("sunLightOverride");
        if (sunProp != null) sunProp.objectReferenceValue = sunLight;
        var intervalProp = sensorSo.FindProperty("sampleInterval");
        if (intervalProp != null) intervalProp.floatValue = 0.025f;
        var maxDistProp = sensorSo.FindProperty("maxRayDistance");
        if (maxDistProp != null) maxDistProp.floatValue = 420f;
        sensorSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sensor);

        var sunburn = player.GetComponent<PlayerSunburnController>();
        if (sunburn == null) sunburn = player.gameObject.AddComponent<PlayerSunburnController>();
        sunburn.SetSunburnActive(true);
        EditorUtility.SetDirty(sunburn);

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

    private static void BuildSandstoneArch(
        Transform parent, string name, Vector3 pos, float yawDeg, float clearWidth, float clearHeight, float depth,
        Material pillarMat, Material lintelMat, Material trimMat = null, Material flameMat = null)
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

        // AAA KayKit sculpted columns, banners, rubble & mounted fire braziers (all URP Lit + tight shade colliders on columns)
        if (trimMat != null)
        {
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "KayKitCol_L", "pillar_decorated", pillarMat, new Vector3(-halfSpan - 0.55f, 0f, depth * 0.38f), 0f, 1.15f, addCollider: true);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "KayKitCol_R", "pillar_decorated", pillarMat, new Vector3( halfSpan + 0.55f, 0f, depth * 0.38f), 0f, 1.15f, addCollider: true);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "Rubble_L", "rubble_half", pillarMat, new Vector3(-halfSpan - 1.25f, 0f, -depth * 0.25f), 28f, 0.65f);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "Rubble_R", "rubble_half", pillarMat, new Vector3( halfSpan + 1.25f, 0f, -depth * 0.25f), -35f, 0.65f);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "Torch_L", "torch_mounted", trimMat, new Vector3(-halfSpan + 0.52f, 2.35f, -depth * 0.52f), 0f, 1.0f);
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "Torch_R", "torch_mounted", trimMat, new Vector3( halfSpan - 0.52f, 2.35f, -depth * 0.52f), 0f, 1.0f);
            if (flameMat != null)
            {
                ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "Flame_L", new Vector3(-halfSpan + 0.52f, 3.15f, -depth * 0.62f), flameMat);
                ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "Flame_R", new Vector3( halfSpan - 0.52f, 3.15f, -depth * 0.62f), flameMat);
            }
        }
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
                if (r.sharedMaterial == null || r.sharedMaterial.shader == null ||
                    r.sharedMaterial.shader.name.Contains("Error") || r.sharedMaterial.shader.name == "Standard")
                {
                    r.sharedMaterial = mats.Sandstone;
                }
            }
            if (inst.GetComponentInChildren<Collider>() == null)
            {
                ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider(inst);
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

        // Ground-floor flush plinth (0.24m <= 0.30m stepOffset) + 4 razor-flush beveled perimeter ramps + 4 KayKit columns + overhanging Wuxia shade roof
        CreateBlock(root.transform, "StonePlinth_7.5x7.5m", new Vector3(0f, 0.12f, 0f), new Vector3(7.5f, 0.24f, 7.5f), mats.DarkStone);
        for (int side = 0; side < 4; side++)
        {
            float rampYaw = side * 90f;
            var rampGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rampGo.name = $"PlinthRamp_{side}";
            rampGo.transform.SetParent(root.transform, false);
            Quaternion q = Quaternion.Euler(0f, rampYaw, 0f);
            // Inner edge at z=3.65m arrives at topY=+0.25m (razor-flush with plinth top +0.24m), outer toe sinks to -0.52m
            rampGo.transform.localPosition = q * new Vector3(0f, -0.28f, 5.20f);
            rampGo.transform.localRotation = q * Quaternion.Euler(14f, 0f, 0f);
            rampGo.transform.localScale = new Vector3(5.6f, 0.30f, 3.2f);
            rampGo.GetComponent<Renderer>().sharedMaterial = mats.DarkStone;
            rampGo.isStatic = true;
        }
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
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, $"ColPillar_{i}", "column", mats.Sandstone, new Vector3(cols[i].x, 0.24f, cols[i].z), 0f, 0.95f, addCollider: true);
        }
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "PavBanner_L", "banner_red", mats.CrimsonBanner, new Vector3(-3.4f, 2.2f, 0f), 90f, 1.35f);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "PavBanner_R", "banner_red", mats.CrimsonBanner, new Vector3( 3.4f, 2.2f, 0f), -90f, 1.35f);
        CreateBlock(root.transform, "LowerRoof_9.5x9.5m", new Vector3(0f, 4.15f, 0f), new Vector3(9.5f, 0.45f, 9.5f), mats.RedStone);
        CreateBlock(root.transform, "UpperTier_5.5x5.5m", new Vector3(0f, 5.75f, 0f), new Vector3(5.5f, 2.75f, 5.5f), mats.Sandstone);
        CreateBlock(root.transform, "UpperRoof_7.5x7.5m", new Vector3(0f, 7.35f, 0f), new Vector3(7.5f, 0.50f, 7.5f), mats.CrimsonBanner);
    }

    private static void BuildVaultAlcove(Transform parent, string name, Vector3 gatePos, DesertMaterialBank mats, Material flameMat = null)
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
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "VaultPillar_N", "pillar_decorated", mats.Sandstone, new Vector3(-0.35f, 0f,  2.75f), 90f, 1.15f, addCollider: true);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "VaultPillar_S", "pillar_decorated", mats.Sandstone, new Vector3(-0.35f, 0f, -2.75f), 90f, 1.15f, addCollider: true);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "VaultBanner_N", "banner_red", mats.CrimsonBanner, new Vector3(-0.75f, 2.35f,  2.75f), 90f, 1.35f);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "VaultBanner_S", "banner_red", mats.CrimsonBanner, new Vector3(-0.75f, 2.35f, -2.75f), 90f, 1.35f);
        if (flameMat != null)
        {
            ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "VaultFlame_N", new Vector3(-0.65f, 3.2f,  2.2f), flameMat);
            ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "VaultFlame_S", new Vector3(-0.65f, 3.2f, -2.2f), flameMat);
        }
    }

    private static void BuildSundialArenaDais(Transform parent, Vector3 center, DesertMaterialBank mats, Material flameMat)
    {
        var root = new GameObject("Zone6_SundialDais");
        root.transform.SetParent(parent, false);
        root.transform.position = center;
        root.isStatic = true;

        // CRITICAL: Never leave PrimitiveType.Cylinder's default CapsuleCollider on a flattened wide disc!
        // PhysX enforces Capsule half-height >= radius, turning a 52m flat disc into a 52m invisible sphere blocking Zone 6.
        // Replace with an exact flat convex MeshCollider matching the visual disc mesh 1:1.
        var outerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        outerRing.name = "SundialOuterDisc_52m";
        outerRing.transform.SetParent(root.transform, false);
        outerRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        outerRing.transform.localScale = new Vector3(52f, 0.32f, 52f);
        ReplaceCapsuleWithFlatMeshCollider(outerRing);
        outerRing.GetComponent<Renderer>().sharedMaterial = mats.AltarCourtFloor;
        outerRing.isStatic = true;

        var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        innerDisc.name = "SundialBronzeDial_26m";
        innerDisc.transform.SetParent(root.transform, false);
        innerDisc.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        innerDisc.transform.localScale = new Vector3(26f, 0.10f, 26f);
        ReplaceCapsuleWithFlatMeshCollider(innerDisc);
        innerDisc.GetComponent<Renderer>().sharedMaterial = mats.AltarInnerDial;
        innerDisc.isStatic = true;

        // Concentric inlaid Imperial Gold & Terracotta sacred temple rings (purely visual, zero collider bumps!)
        BuildFlushAltarRing(root.transform, "OuterGoldBezelRing", 25.35f, 0.415f, 24, 0.65f, 0.05f, mats.ImperialGold);
        BuildFlushAltarRing(root.transform, "MiddleTerracottaRing", 14.35f, 0.415f, 24, 1.35f, 0.04f, mats.RedStone);
        BuildFlushAltarRing(root.transform, "InnerDialGoldRim", 12.82f, 0.590f, 24, 0.48f, 0.05f, mats.ImperialGold);

        // 8 wide monumental sandstone approach ramps around the 52m dais rim (15 deg slope, razor-flush +0.42m at rim, toe buried at -4.2m)
        for (int r = 0; r < 8; r++)
        {
            float yaw = r * 45f;
            bool cardinal = (r % 2) == 0;
            float rampWidth = cardinal ? 16.0f : 12.0f;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = $"SundialApproachRamp_{yaw:000}";
            ramp.transform.SetParent(root.transform, false);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            // Inner edge at r=25.8m hits topY=+0.42m (exact flush with +0.40m outer disc top); outer toe at r=43.2m sinks to -4.24m
            ramp.transform.localPosition = q * new Vector3(0f, -2.20f, 34.49f);
            ramp.transform.localRotation = q * Quaternion.Euler(15f, 0f, 0f);
            ramp.transform.localScale = new Vector3(rampWidth, 0.60f, 18.0f);
            ramp.GetComponent<Renderer>().sharedMaterial = mats.AltarCourtFloor;
            ramp.isStatic = true;

            // Frame the 4 grand cardinal approach stairways with sculpted red-stone curbs, KayKit gateposts, banners & blazing braziers!
            if (cardinal)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float xOff = side * (rampWidth * 0.5f + 0.45f);
                    var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    curb.name = $"RampCurb_{yaw:000}_{(side < 0 ? "L" : "R")}";
                    curb.transform.SetParent(root.transform, false);
                    curb.transform.localPosition = q * new Vector3(xOff, -1.78f, 34.2f);
                    curb.transform.localRotation = q * Quaternion.Euler(15f, 0f, 0f);
                    curb.transform.localScale = new Vector3(0.85f, 0.95f, 17.2f);
                    Object.DestroyImmediate(curb.GetComponent<Collider>());
                    curb.GetComponent<Renderer>().sharedMaterial = mats.RedStone;
                    curb.isStatic = true;

                    Vector3 postPos = q * new Vector3(xOff, 0.36f, 25.8f);
                    ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, $"RampGatePost_{yaw:000}_{(side < 0 ? "L" : "R")}", "pillar_decorated", mats.Sandstone, postPos, yaw, 0.92f, addCollider: false);
                    ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, $"RampBanner_{yaw:000}_{(side < 0 ? "L" : "R")}", "banner_red", mats.CrimsonBanner, postPos + Vector3.up * 2.15f, yaw, 1.10f, addCollider: false);
                    if (flameMat != null)
                    {
                        ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, $"RampFlame_{yaw:000}_{(side < 0 ? "L" : "R")}", postPos + Vector3.up * 3.35f, flameMat);
                    }
                }
            }
        }

        // 12 radial burnished Imperial Gold hour-lines + sculpted sundial rune pedestals
        for (int h = 0; h < 12; h++)
        {
            float ang = h * 30f;
            Quaternion q = Quaternion.Euler(0f, ang, 0f);
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = $"HourMarker_{h:00}";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localRotation = q;
            marker.transform.localPosition = q * new Vector3(0f, 0.42f, 19.2f);
            marker.transform.localScale = new Vector3(0.58f, 0.05f, 11.4f);
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.GetComponent<Renderer>().sharedMaterial = mats.ImperialGold;
            marker.isStatic = true;

            // Golden sun-ray inlay extending across the dark volcanic-bronze inner dial too!
            var innerRay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            innerRay.name = $"InnerDialRay_{h:00}";
            innerRay.transform.SetParent(root.transform, false);
            innerRay.transform.localRotation = q;
            innerRay.transform.localPosition = q * new Vector3(0f, 0.592f, 7.6f);
            innerRay.transform.localScale = new Vector3(0.28f, 0.03f, 9.6f);
            Object.DestroyImmediate(innerRay.GetComponent<Collider>());
            innerRay.GetComponent<Renderer>().sharedMaterial = mats.ImperialGold;
            innerRay.isStatic = true;

            // Low inlaid bronze glyph stone at the outer tip of each hour line
            var glyph = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glyph.name = $"HourGlyphPlinth_{h:00}";
            glyph.transform.SetParent(root.transform, false);
            glyph.transform.localRotation = q;
            glyph.transform.localPosition = q * new Vector3(0f, 0.46f, 24.4f);
            glyph.transform.localScale = new Vector3(1.15f, 0.14f, 0.85f);
            Object.DestroyImmediate(glyph.GetComponent<Collider>());
            glyph.GetComponent<Renderer>().sharedMaterial = mats.RedStone;
            glyph.isStatic = true;
        }
    }

    private static void BuildFlushAltarRing(Transform parent, string name, float radius, float localY, int segments, float radialWidth, float height, Material mat)
    {
        var ringRoot = new GameObject(name);
        ringRoot.transform.SetParent(parent, false);
        ringRoot.isStatic = true;
        float segLen = (2f * Mathf.PI * radius / segments) * 1.06f;
        for (int i = 0; i < segments; i++)
        {
            float ang = i * (360f / segments);
            Quaternion q = Quaternion.Euler(0f, ang, 0f);
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = $"{name}_{i:00}";
            seg.transform.SetParent(ringRoot.transform, false);
            seg.transform.localRotation = q;
            seg.transform.localPosition = q * new Vector3(0f, localY, radius);
            seg.transform.localScale = new Vector3(segLen, height, radialWidth);
            Object.DestroyImmediate(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;
            seg.isStatic = true;
        }
    }

    private static void CreateZone6SolarTower(Transform parent, string name, Vector3 pos, float yawDeg, DesertMaterialBank mats, Material flameMat)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        root.isStatic = true;

        // Tiered carved sandstone & terracotta Wuxia Solar Brazier Tower (casts bold pillar shade!)
        CreateBlock(root.transform, "TowerBasePlinth", new Vector3(0f, 0.55f, 0f), new Vector3(2.85f, 1.10f, 2.85f), mats.RedStone);
        CreateBlock(root.transform, "TowerShaft", new Vector3(0f, 4.40f, 0f), new Vector3(1.75f, 7.60f, 1.75f), mats.Sandstone);

        // Decorative gold collars, crimson lacquer cornice, and Wuxia upturned tiered roof eave (no extra colliders)
        var goldBandMid = GameObject.CreatePrimitive(PrimitiveType.Cube);
        goldBandMid.name = "GoldCollarMid";
        goldBandMid.transform.SetParent(root.transform, false);
        goldBandMid.transform.localPosition = new Vector3(0f, 4.10f, 0f);
        goldBandMid.transform.localScale = new Vector3(2.15f, 0.34f, 2.15f);
        Object.DestroyImmediate(goldBandMid.GetComponent<Collider>());
        goldBandMid.GetComponent<Renderer>().sharedMaterial = mats.ImperialGold;
        goldBandMid.isStatic = true;

        var eaveLower = GameObject.CreatePrimitive(PrimitiveType.Cube);
        eaveLower.name = "TempleEaveLower";
        eaveLower.transform.SetParent(root.transform, false);
        eaveLower.transform.localPosition = new Vector3(0f, 7.65f, 0f);
        eaveLower.transform.localScale = new Vector3(3.45f, 0.42f, 3.45f);
        Object.DestroyImmediate(eaveLower.GetComponent<Collider>());
        eaveLower.GetComponent<Renderer>().sharedMaterial = mats.RedStone;
        eaveLower.isStatic = true;

        var cauldron = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cauldron.name = "BrazierCauldron";
        cauldron.transform.SetParent(root.transform, false);
        cauldron.transform.localPosition = new Vector3(0f, 8.28f, 0f);
        cauldron.transform.localScale = new Vector3(2.10f, 0.72f, 2.10f);
        Object.DestroyImmediate(cauldron.GetComponent<Collider>());
        cauldron.GetComponent<Renderer>().sharedMaterial = mats.ImperialGold;
        cauldron.isStatic = true;

        // Sculpted KayKit columns, banners & roaring brazier fire + warm amber sanctuary rim light
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "TowerCol_L", "pillar_decorated", mats.Sandstone, new Vector3(-1.15f, 0.95f, 0f), 0f, 1.05f, addCollider: false);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "TowerCol_R", "pillar_decorated", mats.Sandstone, new Vector3( 1.15f, 0.95f, 0f), 180f, 1.05f, addCollider: false);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "TowerBanner_F", "banner_red", mats.CrimsonBanner, new Vector3(0f, 4.6f, 1.05f), 0f, 1.45f, addCollider: false);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "TowerBanner_B", "banner_red", mats.CrimsonBanner, new Vector3(0f, 4.6f, -1.05f), 180f, 1.45f, addCollider: false);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "TowerRubble", "rubble_half", mats.RedStone, new Vector3(1.55f, 0f, 1.35f), 32f, 0.65f, addCollider: false);

        if (flameMat != null)
        {
            ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "BrazierFlame_Main", new Vector3(0f, 8.85f, 0f), flameMat);
        }

        var glowGo = new GameObject("SanctuaryBrazierLight");
        glowGo.transform.SetParent(root.transform, false);
        glowGo.transform.localPosition = new Vector3(0f, 9.2f, 0f);
        var pt = glowGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.64f, 0.22f);
        pt.range = 24f;
        pt.intensity = 5.5f;
        pt.shadows = LightShadows.None;
    }

    private static void ReplaceCapsuleWithFlatMeshCollider(GameObject cylinderGo)
    {
        var cap = cylinderGo.GetComponent<CapsuleCollider>();
        if (cap != null) Object.DestroyImmediate(cap);
        var mf = cylinderGo.GetComponent<MeshFilter>();
        var mc = cylinderGo.AddComponent<MeshCollider>();
        if (mf != null && mf.sharedMesh != null) mc.sharedMesh = mf.sharedMesh;
        mc.convex = true;
    }

    private static void CreateSandstonePillar(
        Transform parent, string name, Vector3 pos, float height, Material stoneMat, Material capMat,
        Material bannerMat = null, Material flameMat = null)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.isStatic = true;

        CreateBlock(root.transform, "Shaft", new Vector3(0f, height * 0.5f, 0f), new Vector3(1.55f, height, 1.55f), stoneMat);
        CreateBlock(root.transform, "Cap", new Vector3(0f, height + 0.25f, 0f), new Vector3(2.15f, 0.50f, 2.15f), capMat);
        ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "BaseRubble", "rubble_half", stoneMat, new Vector3(0.85f, 0f, 0.75f), 25f, 0.55f);
        if (bannerMat != null)
        {
            ZenithEncounterBuilderUtility.PlaceKayKitPropUrp(root.transform, "PillarBanner", "banner_red", bannerMat, new Vector3(0f, Mathf.Min(height * 0.55f, 3.6f), 0.92f), 0f, 1.30f);
        }
        if (flameMat != null)
        {
            ZenithEncounterBuilderUtility.CreateBrazierFlame(root.transform, "BrazierFlame", new Vector3(0f, height + 0.65f, 0f), flameMat);
        }
    }

    private static void PlaceZoneBanner(Transform parent, string name, Vector3 pos, string titleKey, string subtitleKey, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var trig = go.AddComponent<ZoneBannerTrigger>();
        trig.Configure(titleKey, subtitleKey, radius);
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

    private static BronzeSunMirror PlaceBronzeSunMirror(
        Transform parent,
        string name,
        Vector3 pos,
        Light sun,
        float startYawDeg,
        float stepDeg,
        float maxDist,
        Material stoneMat,
        Material bronzeMat,
        DesertMaterialBank mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var mirror = go.AddComponent<BronzeSunMirror>();
        mirror.SetSunLight(sun);
        mirror.Configure(startYawDeg: startYawDeg, stepDeg: stepDeg, maxDist: maxDist);
        mirror.BuildForEditor(stoneMat, bronzeMat, mats.MirrorFace, mats.SunBeam);

        var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        var keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        var skewFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        var skewMask = AssetDatabase.LoadAssetAtPath<Sprite>(ZenithEncounterBuilderUtility.SkewMaskSpritePath);
        mirror.ConfigurePromptAssets(bodyFont, keycap, skewFrame, skewMask);
        return mirror;
    }

    private static LootChest PlaceLootChest(Transform parent, string id, string displayName, ChestTier tier, Vector3 pos, float yawDeg, LootPayload payload, bool locked = false)
    {
        string prefabPath = tier == ChestTier.Common ? CommonChestPrefabPath : RareChestPrefabPath;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject go = prefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : new GameObject($"Chest_{id}");
        go.name = $"Chest_{id}";
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        var chest = go.GetComponent<LootChest>();
        if (chest == null) chest = go.AddComponent<LootChest>();
        string lockedHint = locked ? LocalizationService.Get("campChestLocked") : null;
        chest.Configure(id, displayName, tier, payload, locked: locked, lockedHint: lockedHint);

        var headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        var keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        var skew = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        var div = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerSpritePath);
        var dot = AssetDatabase.LoadAssetAtPath<Sprite>(EmberDotPath);
        chest.ConfigureVisualAssets(headerFont, bodyFont, keycap, skew, div, dot);
        return chest;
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
            // Ensure every desert boulder has a tight convex MeshCollider so standing in boulder shadow grants real shade!
            if (inst.GetComponentInChildren<Collider>(true) == null)
            {
                MeshFilter primaryMf = inst.GetComponentInChildren<MeshFilter>(true);
                if (primaryMf != null && primaryMf.sharedMesh != null)
                {
                    var mc = primaryMf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = primaryMf.sharedMesh;
                    mc.convex = true;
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
            Sandstone = BuildTexturedStoneMat("Stage2_Sandstone.mat", lit, TexRockAlbedoPath, TexRockNormalPath, new Color(0.95f, 0.77f, 0.54f), 0f, 0.24f, new Vector2(3f, 3f)),
            RedStone = BuildTexturedStoneMat("Stage2_RedSandstone.mat", lit, TexClayPath, TexRockNormalPath, new Color(0.84f, 0.42f, 0.24f), 0.04f, 0.26f, new Vector2(3f, 3f)),
            DarkStone = BuildTexturedStoneMat("Stage2_DarkBasalt.mat", lit, TexBasaltFloorPath, TexRockNormalPath, new Color(0.46f, 0.34f, 0.26f), 0.12f, 0.32f, new Vector2(4f, 4f)),
            Bronze = SaveMat("Stage2_AncientBronze.mat", lit, new Color(0.84f, 0.60f, 0.24f), 0.82f, 0.70f, new Color(0.18f, 0.10f, 0.02f)),
            Wood = SaveMat("Stage2_DesertTimber.mat", lit, new Color(0.32f, 0.21f, 0.14f), 0f, 0.22f),
            ClothShade = SaveMat("Stage2_SunCloth.mat", lit, new Color(0.88f, 0.74f, 0.50f), 0f, 0.14f),
            CrimsonBanner = SaveMat("Stage2_CrimsonBanner.mat", lit, new Color(0.76f, 0.16f, 0.10f), 0.05f, 0.24f),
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
            AltarCourtFloor = BuildTexturedStoneMat("Stage2_AltarCourtFloor.mat", lit, TexSandPath, TexRockNormalPath, new Color(1.0f, 0.84f, 0.56f), 0.05f, 0.28f, new Vector2(10f, 10f)),
            AltarInnerDial = BuildAltarInnerDialMaterial(lit),
            ImperialGold = SaveMat("Stage2_ImperialGold.mat", lit, new Color(0.98f, 0.74f, 0.24f), 0.88f, 0.78f, new Color(0.32f, 0.18f, 0.03f)),
            SolarCoreGlow = SaveMat("Stage2_SolarCoreGlow.mat", lit, new Color(1.0f, 0.84f, 0.36f), 0.2f, 0.92f, new Color(1.0f, 0.62f, 0.14f) * 2.4f),
        };
    }

    private static Material BuildTexturedStoneMat(string fileName, Shader lit, string albedoPath, string normalPath, Color tint, float metallic, float smoothness, Vector2 tiling)
    {
        Material m = SaveMat(fileName, lit, tint, metallic, smoothness);
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        if (albedo != null && m.HasProperty("_BaseMap"))
        {
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", tiling);
        }
        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normal);
            m.SetTextureScale("_BumpMap", tiling);
            m.EnableKeyword("_NORMALMAP");
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.85f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildAltarInnerDialMaterial(Shader lit)
    {
        // Rich scorched volcanic-bronze solar mosaic veined with warm golden-ember glow (replaces flat gray disc!)
        Material m = BuildTexturedStoneMat("Stage2_AltarInnerDial.mat", lit, TexBasaltFloorPath, TexRockNormalPath, new Color(0.68f, 0.42f, 0.24f), 0.32f, 0.42f, new Vector2(5f, 5f));
        Texture2D emisTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexLavaEmissivePath);
        if (emisTex != null && m.HasProperty("_EmissionMap"))
        {
            m.SetTexture("_EmissionMap", emisTex);
            m.SetTextureScale("_EmissionMap", new Vector2(4f, 4f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.95f, 0.44f, 0.10f) * 0.78f);
        }
        EditorUtility.SetDirty(m);
        return m;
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
