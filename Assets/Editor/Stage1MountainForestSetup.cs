using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Idempotent V3 builder for Stage 1: Massive 520m x 520m Multi-Zone Wuxia Mountain Valley
/// (Assets/Scenes/Stage1_MountainForest.unity).
/// Architecture inspired by Black Myth: Wukong & Phantom Blade Zero:
/// 6 distinct walled mountain basins ("rooms") separated by towering 34m-52m rock ridges
/// (zero direct room-to-room sightlines), connected via 7 curved dog-leg mountain passes with
/// chokepoint gates & 3 timber bridges, scattered abandoned Chinese structures (walk-in Teahouse,
/// 2-story climbable Wuxia Inn, Watchtower, Moon Gate Temple, Guard Pavilion, Monk Cabin),
/// 8 hidden LootChests, boosted URP wind foliage, and 16 empty EnemyZone camp clearings (0 enemies).
/// Leaves Assets/ZenithUnity.unity and Assets/Scenes/LavaBossArena.unity completely untouched.
/// </summary>
public static class Stage1MountainForestSetup
{
    private const string SourceDojoScenePath = "Assets/ZenithUnity.unity";
    private const string Stage1ScenePath = "Assets/Scenes/Stage1_MountainForest.unity";

    private const string MatDir = "Assets/Materials/Stage1";
    private const string TerrainMeshAssetPath = MatDir + "/Stage1_OpenValleyTerrain.asset";
    private const string SkyboxMatPath = MatDir + "/Stage1_MountainSkybox.mat";
    private const string VolumeProfilePath = MatDir + "/Stage1MountainVolumeProfile.asset";

    private const string LPWPrefabDir = "Assets/MapAssets/Nicrom/Shaders/Wind/Prefabs/";
    private const string LPWTexDir = "Assets/MapAssets/Nicrom/Shaders/Wind/Assets/Textures/";
    private const string SNPPrefabDir = "Assets/MapAssets/SimpleNaturePack/Prefabs/";
    private const string SNPTexPath = "Assets/MapAssets/SimpleNaturePack/Textures/NaturePackLite_Texture_01.png";
    private const string KayKitBossDir = "Assets/Boss/Environment/KayKit/";
    private const string KayKitDungeonDir = "Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/";
    private const string TeahouseDir = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/";
    private const string WuxiaInnDir = "Assets/MapAssets/Wuxia_Inn/Exports/FBX/";

    private const string CommonChestPrefabPath = "Assets/Prefabs/Props/Chest_Common.prefab";
    private const string RareChestPrefabPath = "Assets/Prefabs/Props/Chest_Rare.prefab";
    private const string FlameMatPath = "Assets/VFX/Materials/Rising flame.mat";
    private const string EmberDotPath = "Assets/UI/Art/FX_Ember_SoftDot.png";

    private const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    private const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    private const string SkewFrameSpritePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    private const string SkewMaskSpritePath = "Assets/UI/Art/UI_Button_SkewMask.png";
    private const string KeycapSpritePath = "Assets/UI/Art/UI_Keycap_Frame.png";
    private const string BrushDividerSpritePath = "Assets/UI/Art/UI_Brush_Divider.png";

    private const float TerrainHalfSize = 260.0f;
    private const int TerrainGridCells = 160; // 520m x 520m (~3.25m per cell)

    private struct BasinSpec
    {
        public Vector2 Center;
        public float TargetY;
        public float FlatRadius;
        public float WallRadius;

        public BasinSpec(float x, float z, float y, float flatR, float wallR)
        {
            Center = new Vector2(x, z);
            TargetY = y;
            FlatRadius = flatR;
            WallRadius = wallR;
        }
    }

    private struct PassSpec
    {
        public Vector2 A;
        public Vector2 B;
        public float StartY;
        public float EndY;
        public float FlatHalfW;
        public float WallHalfW;

        public PassSpec(float ax, float az, float bx, float bz, float yA, float yB, float flatW = 5.5f, float wallW = 18.5f)
        {
            A = new Vector2(ax, az);
            B = new Vector2(bx, bz);
            StartY = yA;
            EndY = yB;
            FlatHalfW = flatW;
            WallHalfW = wallW;
        }
    }

    private struct PlateauSpec
    {
        public Vector2 Center;
        public float TargetY;
        public float FlatRadius;
        public float BlendRadius;

        public PlateauSpec(float x, float z, float y, float flatR, float blendR)
        {
            Center = new Vector2(x, z);
            TargetY = y;
            FlatRadius = flatR;
            BlendRadius = blendR;
        }
    }

    // 6 isolated mountain basins (each ~85-110m across), surrounded by mountain walls
    private static readonly BasinSpec[] Basins =
    {
        // Zone 1: Mountain Gate & Master's Hermitage Forest (Spawn)
        new BasinSpec(   0f, -152f,  3.0f, 22f, 38f), // Spawn & Master's House Overlook
        new BasinSpec( -30f, -172f,  3.0f, 12f, 24f), // Back-Garden Relic Hut Alcove (Chest #1)
        new BasinSpec(  18f, -112f,  2.5f, 35f, 52f), // Outer Forest Courtyard
        new BasinSpec(  64f, -102f,  3.0f, 28f, 45f), // East Forest Clearing

        // Zone 2: Abandoned Teahouse Woods (South-West)
        new BasinSpec(-116f, -102f,  2.5f, 34f, 51f), // Teahouse Glade
        new BasinSpec(-142f,  -68f,  2.0f, 26f, 43f), // West Riverside Clearing
        new BasinSpec( -92f,  -66f,  2.0f, 24f, 41f), // North Clearing
        new BasinSpec(-168f,  -74f, -0.3f, 10f, 22f), // West River Grotto Alcove (Chest #3)

        // Zone 3: Abandoned 2-Story Wuxia Inn Valley (Mid-West)
        new BasinSpec(-120f,   36f,  8.0f, 36f, 53f), // Inn Valley Floor
        new BasinSpec(-152f,   66f,  8.5f, 25f, 42f), // Back Orchard
        new BasinSpec( -94f,   58f,  8.5f, 20f, 35f), // East Ruins Yard
        new BasinSpec(-170f,   78f,  8.5f,  9f, 20f), // Hidden West Ravine (Chest #5)

        // Zone 4: Moon Gate Ruined Temple & Bamboo Sanctuary (Central-North Hub)
        new BasinSpec(   0f,   48f, 11.0f, 36f, 53f), // Bamboo Brook Courtyard
        new BasinSpec( -20f,   78f, 11.5f, 24f, 41f), // NW Monk Terrace
        new BasinSpec(  20f,   74f, 11.5f, 25f, 42f), // NE Moon Gate Temple Plaza

        // Zone 5: East Pine Watchtower Terrace (Mid-East)
        new BasinSpec( 126f,   26f, 11.0f, 35f, 52f), // South Pine Clearing
        new BasinSpec( 154f,   54f, 12.5f, 26f, 43f), // Watchtower Upper Clearing
        new BasinSpec( 104f,   56f, 11.5f, 21f, 36f), // West Ridge Overlook

        // Zone 6: Northern Summit Boss Sanctum (Final Room)
        new BasinSpec(   0f,  168f, 22.0f, 30f, 48f), // Summit Boss Altar
        new BasinSpec( -38f,  174f, 21.5f,  9f, 20f), // Hidden Summit Cliff Cleft (Chest #8)
    };

    // 7 curved dog-leg canyon passes connecting rooms without direct line of sight
    // (+ winding back-garden path behind Master's House to the Zone 1 Relic Hut)
    private static readonly PassSpec[] Passes =
    {
        // Zone 1 Back-Garden Bamboo Trail (behind Master's House -> Relic Hut)
        new PassSpec( -10f, -155f,  -22f, -158f,  3.0f,  3.0f, 4.8f, 14.0f),
        new PassSpec( -22f, -158f,  -30f, -172f,  3.0f,  3.0f, 4.8f, 14.0f),

        // Pass 1->2 (South Gorge)
        new PassSpec( -12f, -112f,  -48f, -138f,  2.5f,  2.5f),
        new PassSpec( -48f, -138f,  -86f, -104f,  2.5f,  2.5f),

        // Pass 1->5 (East Creek Gorge)
        new PassSpec(  74f,  -92f,  112f,  -62f,  3.0f,  6.0f),
        new PassSpec( 112f,  -62f,  134f,  -26f,  6.0f,  9.0f),
        new PassSpec( 134f,  -26f,  126f,    2f,  9.0f, 11.0f),

        // Pass 2->3 (West River Bridge Gorge)
        new PassSpec(-118f,  -64f, -146f,  -44f,  2.0f,  3.5f),
        new PassSpec(-146f,  -44f, -146f,  -22f,  3.5f,  5.5f),
        new PassSpec(-146f,  -22f, -122f,    8f,  5.5f,  8.0f),

        // Pass 3->4 (West Canyon Pass)
        new PassSpec( -86f,   52f,  -58f,   12f,  8.5f,  9.8f),
        new PassSpec( -58f,   12f,  -28f,   44f,  9.8f, 11.0f),

        // Pass 5->4 (North-East Pine Pass)
        new PassSpec(  94f,   58f,   64f,   78f, 11.5f, 11.2f),
        new PassSpec(  64f,   78f,   32f,   54f, 11.2f, 11.0f),

        // Pass 4->6 (Grand Curved Ascent)
        new PassSpec(   0f,   82f,  -28f,  118f, 11.5f, 16.5f),
        new PassSpec( -28f,  118f,    0f,  144f, 16.5f, 22.0f),

        // Pass 5->6 (High East Shortcut)
        new PassSpec( 112f,   74f,  112f,  126f, 11.5f, 16.5f),
        new PassSpec( 112f,  126f,   66f,  158f, 16.5f, 19.8f),
        new PassSpec(  66f,  158f,   24f,  168f, 19.8f, 22.0f),
    };

    // Exact flattened pads for buildings, landmarks, and hidden chest coves
    private static readonly PlateauSpec[] Plateaus =
    {
        new PlateauSpec(  -6f, -154f,  3.0f, 15.0f, 22.0f), // Spawn + Master's House Yard (SuFu)
        new PlateauSpec( -30f, -172f,  3.0f,  7.5f, 13.0f), // Zone 1 Back-Garden Relic Hut (Chest #1)
        new PlateauSpec(  54f, -114f,  3.0f,  9.0f, 15.0f), // Zone 1 Guard Pavilion
        new PlateauSpec(-124f, -104f,  2.5f, 10.0f, 16.0f), // Zone 2 Abandoned Teahouse
        new PlateauSpec(-168f,  -74f, -0.3f,  6.5f, 11.0f), // Chest #3 West River Grotto
        new PlateauSpec(-134f,   46f, 11.5f, 15.0f, 24.0f), // Zone 3 Wuxia Inn Hilltop
        new PlateauSpec(-170f,   78f,  8.5f,  6.5f, 11.0f), // Chest #5 West Ravine
        new PlateauSpec(  18f,   70f, 11.5f, 14.0f, 22.0f), // Zone 4 Moon Gate Ruined Temple
        new PlateauSpec( -24f,   78f, 11.5f,  9.5f, 15.0f), // Zone 4 Abandoned Monk Cabin
        new PlateauSpec( 148f,   48f, 15.0f, 11.5f, 20.0f), // Zone 5 East Watchtower Terrace
        new PlateauSpec(   0f,  168f, 22.0f, 20.0f, 30.0f), // Zone 6 Summit Boss Altar
        new PlateauSpec( -38f,  174f, 21.5f,  6.5f, 11.5f), // Chest #8 Summit Cliff Cleft
    };

    private static readonly (Vector2 a, Vector2 b)[] TrailSegments =
    {
        // Zone 1 curved trails, Back-Garden Bamboo Path & Pass 1->2 / Pass 1->5
        (new Vector2(   0f, -162f), new Vector2(   6f, -142f)),
        (new Vector2(   6f, -142f), new Vector2(  18f, -112f)),
        (new Vector2(  -8f, -154f), new Vector2( -22f, -158f)),
        (new Vector2( -22f, -158f), new Vector2( -26f, -165f)),
        (new Vector2( -26f, -165f), new Vector2( -30f, -172f)),
        (new Vector2(  18f, -112f), new Vector2(  42f, -104f)),
        (new Vector2(  42f, -104f), new Vector2(  64f, -102f)),
        (new Vector2(  42f, -104f), new Vector2(  54f, -114f)),
        (new Vector2(  64f, -102f), new Vector2(  74f,  -92f)),
        (new Vector2(  18f, -112f), new Vector2( -12f, -112f)),
        (new Vector2( -12f, -112f), new Vector2( -48f, -138f)),
        (new Vector2( -48f, -138f), new Vector2( -86f, -104f)),
        (new Vector2(  74f,  -92f), new Vector2( 112f,  -62f)),
        (new Vector2( 112f,  -62f), new Vector2( 134f,  -26f)),
        (new Vector2( 134f,  -26f), new Vector2( 126f,    2f)),

        // Zone 2 trails & Pass 2->3
        (new Vector2( -86f, -104f), new Vector2(-116f, -102f)),
        (new Vector2(-116f, -102f), new Vector2(-142f,  -68f)),
        (new Vector2(-116f, -102f), new Vector2( -92f,  -66f)),
        (new Vector2( -92f,  -66f), new Vector2(-118f,  -64f)),
        (new Vector2(-118f,  -64f), new Vector2(-146f,  -44f)),
        (new Vector2(-146f,  -44f), new Vector2(-146f,  -22f)),
        (new Vector2(-146f,  -22f), new Vector2(-122f,    8f)),

        // Zone 3 trails & Pass 3->4
        (new Vector2(-122f,    8f), new Vector2(-120f,   36f)),
        (new Vector2(-120f,   36f), new Vector2(-130f,   38f)),
        (new Vector2(-120f,   36f), new Vector2(-152f,   66f)),
        (new Vector2(-120f,   36f), new Vector2( -94f,   58f)),
        (new Vector2( -94f,   58f), new Vector2( -86f,   52f)),
        (new Vector2( -86f,   52f), new Vector2( -58f,   12f)),
        (new Vector2( -58f,   12f), new Vector2( -28f,   44f)),

        // Zone 4 trails & Pass 4->6 / Pass 5->4
        (new Vector2( -28f,   44f), new Vector2(   0f,   48f)),
        (new Vector2(   0f,   20f), new Vector2(   0f,   82f)),
        (new Vector2(   0f,   58f), new Vector2(  18f,   70f)),
        (new Vector2(   0f,   58f), new Vector2( -20f,   78f)),
        (new Vector2(  32f,   54f), new Vector2(  64f,   78f)),
        (new Vector2(  64f,   78f), new Vector2(  94f,   58f)),
        (new Vector2(   0f,   82f), new Vector2( -28f,  118f)),
        (new Vector2( -28f,  118f), new Vector2(   0f,  144f)),
        (new Vector2(   0f,  144f), new Vector2(   0f,  168f)),

        // Zone 5 trails & Pass 5->6
        (new Vector2( 126f,    2f), new Vector2( 126f,   26f)),
        (new Vector2( 126f,   26f), new Vector2( 104f,   56f)),
        (new Vector2( 126f,   26f), new Vector2( 148f,   48f)),
        (new Vector2( 112f,   74f), new Vector2( 112f,  126f)),
        (new Vector2( 112f,  126f), new Vector2(  66f,  158f)),
        (new Vector2(  66f,  158f), new Vector2(  24f,  168f)),
    };

    private sealed class MaterialBank
    {
        public Material Terrain;
        public Material StonePath;
        public Material StoneTrim;
        public Material AncientStone;
        public Material CrimsonBanner;
        public Material TorchIron;
        public Material WoodBridge;
        public Material StreamWater;
        public Material LpwSolid;
        public Material SnpSolid;
        public Material LpwTreeWind;
        public Material SnpTreeWind;
        public Material SnpFoliageWind;
        public Material LpwGrassWind;
        public Material LpwGrassCutoutWind;
        public Material LavaCrust;
        public Material EmberParticle;
        public Material MistParticle;
        public Material FlameParticle;
        public Material Skybox;
    }

    [MenuItem("Zenith/Open Stage 1 - Mountain Forest")]
    public static void Open()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(Stage1ScenePath))
        {
            Run();
            return;
        }
        EditorSceneManager.OpenScene(Stage1ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Zenith/Setup Stage 1 - Mountain Forest")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder("Assets/Scenes");
        EnsureFolder("Assets/Materials");
        EnsureFolder(MatDir);

        ConfigureKayKitImports();
        MaterialBank mats = BuildAllMaterials();

        Scene dojo = EditorSceneManager.OpenScene(SourceDojoScenePath, OpenSceneMode.Single);
        if (!EditorSceneManager.SaveScene(dojo, Stage1ScenePath, true))
        {
            throw new IOException("Failed to clone scene to " + Stage1ScenePath);
        }

        Scene stage1 = EditorSceneManager.OpenScene(Stage1ScenePath, OpenSceneMode.Single);
        StripDojoOnlyObjects(stage1);

        GameObject oldRoot = GameObject.Find("Stage1_MountainForest");
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        GameObject root = new GameObject("Stage1_MountainForest");
        Transform tTerrain = CreateChild(root.transform, "01_TerrainAndPaths");
        Transform tCliffs = CreateChild(root.transform, "02_CliffsAndBoundaries");
        Transform tArch = CreateChild(root.transform, "03_ArchitectureAndLandmarks");
        Transform tFoliage = CreateChild(root.transform, "04_FoliageAndTrees");
        Transform tChests = CreateChild(root.transform, "05_HiddenChests");
        Transform tEnemyZones = CreateChild(root.transform, "06_EnemyZones");
        Transform tAtmos = CreateChild(root.transform, "07_LightingAndAtmosphere");

        MeshCollider terrainCol = BuildTerrainAndRiver(tTerrain, mats);
        Physics.SyncTransforms();

        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) throw new InvalidOperationException("PlayerController missing in cloned Stage 1 scene.");

        float spawnGroundY = SampleGroundY(terrainCol, 0f, -162f);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(new Vector3(0f, spawnGroundY + 0.97f, -162f), Quaternion.identity);
        if (cc != null) cc.enabled = true;

        if (player.GetComponent<PlayerHealth>() == null) player.gameObject.AddComponent<PlayerHealth>();
        ZenithAudioSetup.WirePlayer(player);

        // Place Master NPC (RiggedSuFu) in front of Master's Hermitage facing the Spawn path
        GameObject sufuGo = GameObject.Find("RiggedSuFu");
        if (sufuGo == null) throw new InvalidOperationException("RiggedSuFu missing in cloned Stage 1 scene.");
        Vector2 sufuXZ = new Vector2(-8.9f, -153.1f);
        float sufuGroundY = SampleGroundY(terrainCol, sufuXZ.x, sufuXZ.y);
        sufuGo.transform.SetPositionAndRotation(new Vector3(sufuXZ.x, sufuGroundY, sufuXZ.y), Quaternion.Euler(0f, 135f, 0f));
        MasterNpcSetup.SetupInOpenScene();

        if (Camera.main != null)
        {
            Camera.main.transform.SetPositionAndRotation(new Vector3(-2.5f, spawnGroundY + 3.4f, -167.2f), Quaternion.Euler(12f, 14f, 0f));
        }

        BuildCliffsAndBoundaries(tCliffs, terrainCol, mats);
        Physics.SyncTransforms();
        BuildArchitectureAndLandmarks(tArch, tChests, terrainCol, mats);
        BuildFoliageAndTrees(tFoliage, terrainCol, mats);
        BuildRemainingTerrainChests(tChests, terrainCol);
        BuildEnemyZones(tEnemyZones, terrainCol);
        BuildLightingAndAtmosphere(tAtmos, mats);

        EnsureStage1InBuildSettings();

        EditorSceneManager.MarkSceneDirty(stage1);
        if (!EditorSceneManager.SaveScene(stage1)) throw new IOException("Failed to save " + Stage1ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Stage1MountainForestSetup] V3 6-Zone Wuxia Mountain Valley built and saved cleanly.");
    }

    // -------------------------------------------------------------------------
    // V3 Carved Mountain Basin & Pass Heightfield (Isolated 6-Room World)
    // -------------------------------------------------------------------------

    public static bool IsInsidePlayableValley(Vector2 pt, float minCarveMask = 0.75f)
    {
        return EvaluateCarveField(pt, out _) >= minCarveMask;
    }

    private static float EvaluateCarveField(Vector2 pt, out float floorY)
    {
        float carveMask = 0f;
        float sumW = 0f;
        float sumWY = 0f;

        for (int i = 0; i < Basins.Length; i++)
        {
            BasinSpec b = Basins[i];
            float d = Vector2.Distance(pt, b.Center);
            if (d >= b.WallRadius) continue;
            float w = 1f - Smooth01(Mathf.Clamp01((d - b.FlatRadius) / Mathf.Max(0.1f, b.WallRadius - b.FlatRadius)));
            if (w > carveMask) carveMask = w;
            float w2 = w * w + 0.0001f;
            sumW += w2;
            sumWY += w2 * b.TargetY;
        }

        for (int i = 0; i < Passes.Length; i++)
        {
            PassSpec p = Passes[i];
            float d = DistancePointToSegment(pt, p.A, p.B, out float t);
            if (d >= p.WallHalfW) continue;
            float w = 1f - Smooth01(Mathf.Clamp01((d - p.FlatHalfW) / Mathf.Max(0.1f, p.WallHalfW - p.FlatHalfW)));
            if (w > carveMask) carveMask = w;
            float passY = Mathf.Lerp(p.StartY, p.EndY, Smooth01(t));
            float w2 = w * w + 0.0001f;
            sumW += w2;
            sumWY += w2 * passY;
        }

        floorY = sumW > 0.0001f ? sumWY / sumW : 12.0f;
        return carveMask;
    }

    private static Vector2 SampleCarveGradient(Vector2 pt)
    {
        const float eps = 2.0f;
        float gx = EvaluateCarveField(pt + new Vector2(eps, 0f), out _) - EvaluateCarveField(pt - new Vector2(eps, 0f), out _);
        float gz = EvaluateCarveField(pt + new Vector2(0f, eps), out _) - EvaluateCarveField(pt - new Vector2(0f, eps), out _);
        return new Vector2(gx, gz);
    }

    private static float SampleTerrainHeight(float x, float z)
    {
        Vector2 pt = new Vector2(x, z);
        float carveMask = EvaluateCarveField(pt, out float floorY);

        // Gentle organic roll inside flat basin clearings
        if (carveMask > 0.7f)
        {
            float roll = 0.42f * Mathf.Sin(x * 0.055f) * Mathf.Cos(z * 0.052f)
                       + 0.25f * Mathf.Sin((x - z) * 0.04f);
            floorY += roll * Mathf.Clamp01((carveMask - 0.7f) / 0.3f);
        }

        // Smooth climbable access hills to elevated landmarks inside Zone 3 & Zone 5
        floorY = ApplyCorridorRamp(floorY, pt, new Vector2(-122f, 26f), new Vector2(-130f, 38f), 8.0f, 11.5f, 5.5f, 11.0f);
        floorY = ApplyCorridorRamp(floorY, pt, new Vector2(136f, 30f), new Vector2(144f, 40f), 11.0f, 15.0f, 5.5f, 11.0f);

        // Gentle forested mounds inside Zone 1 to veil long sightlines (before Plateaus flatten pads)
        floorY += SampleHillBump(pt, new Vector2(26f, -136f), 13.5f, 4.2f);
        floorY += SampleHillBump(pt, new Vector2(-4f, -126f), 11.0f, 3.6f);

        // Exact landmark plateaus
        for (int i = 0; i < Plateaus.Length; i++)
        {
            PlateauSpec p = Plateaus[i];
            float d = Vector2.Distance(pt, p.Center);
            if (d < p.BlendRadius)
            {
                float w = 1f - Smooth01(Mathf.Clamp01((d - p.FlatRadius) / Mathf.Max(0.1f, p.BlendRadius - p.FlatRadius)));
                floorY = Mathf.Lerp(floorY, p.TargetY, w);
            }
        }

        // Natural rolling forested hills enclosing basins (no sheer "cage" wall!)
        float ridgeNoise = 15.5f
            + 5.5f * Mathf.Sin(x * 0.025f) * Mathf.Cos(z * 0.023f)
            + 3.8f * Mathf.Sin(x * 0.041f - z * 0.037f)
            + 2.5f * Mathf.Cos(x * 0.068f + z * 0.061f);
        float outerBoost = Smooth01(Mathf.Clamp01((pt.magnitude - 195f) / 65f)) * 10f;
        float wallH = Mathf.Max(floorY + 9.0f, ridgeNoise + outerBoost);

        // Open scenic North-East Horizon Saddle north of Zone 1 (x in [-30..95], z in [-78..-25])
        // so the player sees rolling hills, God Rays, and the Distant Mountain Vista Ring
        if (x >= -35f && x <= 98f && z >= -82f && z <= -20f)
        {
            float sx = 1f - Smooth01(Mathf.Clamp01((Mathf.Abs(x - 30f) - 28f) / 36f));
            float sz = 1f - Smooth01(Mathf.Clamp01((Mathf.Abs(z + 52f) - 14f) / 18f));
            float saddleW = sx * sz;
            float lowSaddleH = 12.5f + 2.5f * Mathf.Sin(x * 0.04f) * Mathf.Cos(z * 0.04f);
            wallH = Mathf.Lerp(wallH, Mathf.Max(floorY + 5.0f, lowSaddleH), saddleW * 0.85f);
        }

        float h = Mathf.Lerp(wallH, floorY, Smooth01(carveMask));

        // 3 localized mountain creeks + Zone 1 Jade Pond & Brook (only carved inside walkable ground)
        if (carveMask > 0.65f)
        {
            // 0. Zone 1 Jade Pond (-5, -94) & Winding Brook (-5,-94)->(-4.5,-112)->(-16,-124)
            Vector2 pondRel = new Vector2((x + 5.0f) / 11.5f, (z + 94.0f) / 8.0f);
            float pondNorm = pondRel.magnitude;
            if (pondNorm < 1.32f)
            {
                float ptMask = 1f - Smooth01(Mathf.Clamp01((pondNorm - 0.72f) / 0.60f));
                h = Mathf.Lerp(h, 0.75f, ptMask * 0.94f);
            }

            float dZ1Brook = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-5.0f, -94.0f), new Vector2(-4.5f, -112.0f), out _),
                DistancePointToSegment(pt, new Vector2(-4.5f, -112.0f), new Vector2(-16.0f, -124.0f), out _));
            if (dZ1Brook < 5.5f)
            {
                float bt = 1f - Smooth01(Mathf.Clamp01((dZ1Brook - 1.9f) / 3.6f));
                h = Mathf.Lerp(h, 0.90f, bt * 0.94f);
            }

            // 1. West Grotto & Pass 2->3 Gorge Creek (-174,-74)->(-152,-34)->(-128,-34)
            float dCreek1 = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-174f, -74f), new Vector2(-152f, -34f), out _),
                DistancePointToSegment(pt, new Vector2(-152f, -34f), new Vector2(-128f, -34f), out _));
            if (dCreek1 < 8.5f)
            {
                float ct = 1f - Smooth01(Mathf.Clamp01((dCreek1 - 2.2f) / 6.3f));
                h = Mathf.Lerp(h, -1.6f, ct * 0.92f);
            }

            // 2. East Gorge Creek crossing perpendicular to Pass 1->5: (96,-48)->(128,-76)
            float dCreek2 = DistancePointToSegment(pt, new Vector2(96f, -48f), new Vector2(128f, -76f), out _);
            if (dCreek2 < 7.2f)
            {
                float ct = 1f - Smooth01(Mathf.Clamp01((dCreek2 - 2.0f) / 5.2f));
                h = Mathf.Lerp(h, 1.8f, ct * 0.92f);
            }

            // 3. Zone 4 Bamboo Brook across X [-32, 32] around Z = 44 + 2.8*sin(x*0.09)
            if (x >= -34f && x <= 34f)
            {
                float brookZ = 44.0f + 2.8f * Mathf.Sin(x * 0.09f);
                float dCreek3 = Mathf.Abs(z - brookZ);
                float endFade = Mathf.Clamp01((34f - Mathf.Abs(x)) / 5f);
                if (dCreek3 < 6.8f && endFade > 0f)
                {
                    float ct = (1f - Smooth01(Mathf.Clamp01((dCreek3 - 1.8f) / 5.0f))) * endFade;
                    h = Mathf.Lerp(h, 8.2f, ct * 0.92f);
                }
            }
        }

        return h;
    }

    private static float SampleHillBump(Vector2 pt, Vector2 center, float radius, float height)
    {
        float d = Vector2.Distance(pt, center);
        if (d >= radius) return 0f;
        return height * Smooth01(1f - d / radius);
    }

    private static float ApplyCorridorRamp(float currentH, Vector2 pt, Vector2 start, Vector2 end, float startY, float endY, float flatHalfW, float blendHalfW)
    {
        float d = DistancePointToSegment(pt, start, end, out float t);
        if (d >= blendHalfW) return currentH;
        float rampY = Mathf.Lerp(startY, endY, Smooth01(t));
        float w = 1f - Smooth01(Mathf.Clamp01((d - flatHalfW) / Mathf.Max(0.1f, blendHalfW - flatHalfW)));
        return Mathf.Lerp(currentH, rampY, w);
    }

    private static Color SampleTerrainColor(float x, float z, float h, Vector3 normal, int triSeed)
    {
        Vector2 pt = new Vector2(x, z);
        float carveMask = EvaluateCarveField(pt, out float floorY);

        Color grassA = Hex("#658848");
        Color grassB = Hex("#53743B");
        Color highMoss = Hex("#4B6B3B");
        Color dirtColor = Hex("#907C5D");
        Color stoneColor = Hex("#7A8082");
        Color riverbedColor = Hex("#384D54");
        Color cliffLow = Hex("#4A535B");
        Color cliffHigh = Hex("#626C74");

        float jitter = ((triSeed % 17) / 16f - 0.5f) * 0.045f;
        Color col = Color.Lerp(grassA, grassB, (triSeed % 7) / 6f);
        if (floorY > 8.0f) col = Color.Lerp(col, highMoss, Mathf.Clamp01((floorY - 8.0f) / 10f) * 0.5f);

        // Rocky granite canyon walls wherever terrain exits walkable carve field or tilts steeply
        float slopeCos = Mathf.Clamp01(normal.y);
        if (carveMask < 0.72f || slopeCos < 0.84f || h > 23.5f)
        {
            float rockWall = Mathf.Clamp01((0.72f - carveMask) / 0.45f);
            float rockSlope = Mathf.Clamp01((0.86f - slopeCos) / 0.24f);
            float rockPeak = h > 23.5f ? Mathf.Clamp01((h - 23.5f) / 8f) : 0f;
            float rockT = Mathf.Max(rockWall, Mathf.Max(rockSlope, rockPeak));
            Color rock = Color.Lerp(cliffLow, cliffHigh, Mathf.Clamp01((h - 14f) / 36f));
            col = Color.Lerp(col, rock, rockT);
        }

        // Mossy forested mountain crests on flatter ridge tops
        if (carveMask < 0.20f && slopeCos > 0.78f)
        {
            col = Color.Lerp(col, Hex("#456138"), 0.65f);
        }

        // Creek beds
        float dC1 = Mathf.Min(
            DistancePointToSegment(pt, new Vector2(-174f, -74f), new Vector2(-152f, -34f), out _),
            DistancePointToSegment(pt, new Vector2(-152f, -34f), new Vector2(-128f, -34f), out _));
        float dC2 = DistancePointToSegment(pt, new Vector2(96f, -48f), new Vector2(128f, -76f), out _);
        float dC3 = (x >= -34f && x <= 34f) ? Mathf.Abs(z - (44.0f + 2.8f * Mathf.Sin(x * 0.09f))) : 99f;
        if ((dC1 < 4.5f && h < -0.2f) || (dC2 < 4.2f && h < 3.4f) || (dC3 < 4.0f && h < 9.5f))
        {
            col = Color.Lerp(col, riverbedColor, 0.75f);
        }

        // Dirt trails across all zones & curved passes
        float minTrailDist = 999f;
        for (int i = 0; i < TrailSegments.Length; i++)
        {
            float d = DistancePointToSegment(pt, TrailSegments[i].a, TrailSegments[i].b, out _);
            if (d < minTrailDist) minTrailDist = d;
        }
        if (minTrailDist < 3.8f && carveMask > 0.65f)
        {
            float trailT = 1f - Smooth01(Mathf.Clamp01((minTrailDist - 1.7f) / 2.1f));
            col = Color.Lerp(col, dirtColor, trailT * 0.80f);
        }

        // Stone courtyards at Spawn Gate, Zone 1 Guard Pavilion, Moon Gate Temple & Summit Altar
        float dTemple = Vector2.Distance(pt, new Vector2(18f, 70f));
        if (dTemple < 13.5f) col = Color.Lerp(col, stoneColor, (1f - Smooth01(Mathf.Clamp01((dTemple - 9f) / 4.5f))) * 0.86f);
        float dAltar = Vector2.Distance(pt, new Vector2(0f, 168f));
        if (dAltar < 20.0f) col = Color.Lerp(col, stoneColor, (1f - Smooth01(Mathf.Clamp01((dAltar - 14f) / 6.0f))) * 0.90f);

        col.r = Mathf.Clamp01(col.r + jitter);
        col.g = Mathf.Clamp01(col.g + jitter);
        col.b = Mathf.Clamp01(col.b + jitter);
        col.a = 1f;
        return col;
    }

    private static bool IsNearAnyFlatOrTrail(float x, float z)
    {
        Vector2 pt = new Vector2(x, z);
        for (int i = 0; i < Plateaus.Length; i++)
        {
            if (Vector2.Distance(pt, Plateaus[i].Center) <= Plateaus[i].FlatRadius + 2.5f) return true;
        }
        for (int i = 0; i < TrailSegments.Length; i++)
        {
            if (DistancePointToSegment(pt, TrailSegments[i].a, TrailSegments[i].b, out _) <= 4.5f) return true;
        }
        return false;
    }

    private static Mesh BuildOpenWorldTerrainMesh()
    {
        int n = TerrainGridCells;
        float cellSize = (TerrainHalfSize * 2f) / n;

        var gridPos = new Vector3[n + 1, n + 1];
        for (int iz = 0; iz <= n; iz++)
        {
            for (int ix = 0; ix <= n; ix++)
            {
                float x = -TerrainHalfSize + ix * cellSize;
                float z = -TerrainHalfSize + iz * cellSize;

                if (ix > 0 && ix < n && iz > 0 && iz < n && !IsNearAnyFlatOrTrail(x, z))
                {
                    int h1 = (ix * 73856093) ^ (iz * 19349663);
                    x += (((h1 & 255) / 255f) - 0.5f) * 0.72f;
                    z += ((((h1 >> 8) & 255) / 255f) - 0.5f) * 0.72f;
                }

                float y = SampleTerrainHeight(x, z);
                gridPos[ix, iz] = new Vector3(x, y, z);
            }
        }

        int triCount = n * n * 2;
        int vertCount = triCount * 3;
        var verts = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var colors = new Color[vertCount];
        var indices = new int[vertCount];

        int v = 0;
        int triIdx = 0;
        for (int iz = 0; iz < n; iz++)
        {
            for (int ix = 0; ix < n; ix++)
            {
                Vector3 p00 = gridPos[ix, iz];
                Vector3 p10 = gridPos[ix + 1, iz];
                Vector3 p01 = gridPos[ix, iz + 1];
                Vector3 p11 = gridPos[ix + 1, iz + 1];

                if (((ix + iz) & 1) == 0)
                {
                    AddFacetTriangle(p00, p01, p11, ref v, triIdx++, verts, normals, colors, indices);
                    AddFacetTriangle(p00, p11, p10, ref v, triIdx++, verts, normals, colors, indices);
                }
                else
                {
                    AddFacetTriangle(p00, p01, p10, ref v, triIdx++, verts, normals, colors, indices);
                    AddFacetTriangle(p10, p01, p11, ref v, triIdx++, verts, normals, colors, indices);
                }
            }
        }

        Mesh mesh = new Mesh
        {
            name = "Stage1_OpenValleyTerrain",
            indexFormat = IndexFormat.UInt32
        };
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.colors = colors;
        mesh.triangles = indices;
        mesh.RecalculateBounds();

        if (AssetDatabase.LoadAssetAtPath<Mesh>(TerrainMeshAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(TerrainMeshAssetPath);
        }
        AssetDatabase.CreateAsset(mesh, TerrainMeshAssetPath);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    public static float SampleTerrainHeightPublic(float x, float z) => SampleTerrainHeight(x, z);
    public static float EvaluateCarveMaskPublic(float x, float z) => EvaluateCarveField(new Vector2(x, z), out _);

    public static Mesh BuildSmoothDarkWuxiaTerrainMesh(int gridCells = 240)
    {
        int n = Mathf.Max(64, gridCells);
        float cellSize = (TerrainHalfSize * 2f) / n;
        int stride = n + 1;
        int vertCount = stride * stride;

        var verts = new Vector3[vertCount];
        var colors = new Color[vertCount];

        for (int iz = 0; iz <= n; iz++)
        {
            for (int ix = 0; ix <= n; ix++)
            {
                float x = -TerrainHalfSize + ix * cellSize;
                float z = -TerrainHalfSize + iz * cellSize;
                float y = SampleTerrainHeight(x, z);
                int idx = iz * stride + ix;
                verts[idx] = new Vector3(x, y, z);
            }
        }

        int[] triangles = new int[n * n * 6];
        int ti = 0;
        for (int iz = 0; iz < n; iz++)
        {
            for (int ix = 0; ix < n; ix++)
            {
                int i00 = iz * stride + ix;
                int i10 = i00 + 1;
                int i01 = i00 + stride;
                int i11 = i01 + 1;

                if (((ix + iz) & 1) == 0)
                {
                    triangles[ti++] = i00; triangles[ti++] = i01; triangles[ti++] = i11;
                    triangles[ti++] = i00; triangles[ti++] = i11; triangles[ti++] = i10;
                }
                else
                {
                    triangles[ti++] = i00; triangles[ti++] = i01; triangles[ti++] = i10;
                    triangles[ti++] = i10; triangles[ti++] = i01; triangles[ti++] = i11;
                }
            }
        }

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(TerrainMeshAssetPath);
        bool isNewAsset = mesh == null;
        if (isNewAsset)
        {
            mesh = new Mesh { name = "Stage1_OpenValleyTerrain" };
        }
        else
        {
            mesh.Clear();
        }

        mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();

        Vector3[] normals = mesh.normals;
        Vector2 vistaStart = new Vector2(14f, -136f);
        Vector2 vistaEnd = new Vector2(26f, -136f);

        for (int i = 0; i < vertCount; i++)
        {
            Vector3 p = verts[i];
            Vector3 nrm = normals[i];
            Vector2 pt = new Vector2(p.x, p.z);
            float carveMask = EvaluateCarveField(pt, out _);

            // R: smooth dirt trail weight
            float minTrailDist = 999f;
            for (int s = 0; s < TrailSegments.Length; s++)
            {
                float d = DistancePointToSegment(pt, TrailSegments[s].a, TrailSegments[s].b, out _);
                if (d < minTrailDist) minTrailDist = d;
            }
            float dVista = DistancePointToSegment(pt, vistaStart, vistaEnd, out _);
            if (dVista < minTrailDist) minTrailDist = dVista;

            float trailW = 0f;
            if (minTrailDist < 4.4f && carveMask > 0.60f)
            {
                trailW = 1f - Smooth01(Mathf.Clamp01((minTrailDist - 1.5f) / 2.9f));
            }

            // G: courtyard flagstone weight (Master Hermitage, Guard Pavilion, Moon Gate Temple, Boss Altar)
            float stoneW = 0f;
            float dMaster = Vector2.Distance(pt, new Vector2(-8f, -154f));
            if (dMaster < 13.0f) stoneW = Mathf.Max(stoneW, 1f - Smooth01(Mathf.Clamp01((dMaster - 8.0f) / 5.0f)));
            float dGuard = Vector2.Distance(pt, new Vector2(54f, -114f));
            if (dGuard < 8.5f) stoneW = Mathf.Max(stoneW, (1f - Smooth01(Mathf.Clamp01((dGuard - 4.5f) / 4.0f))) * 0.90f);
            float dTemple = Vector2.Distance(pt, new Vector2(18f, 70f));
            if (dTemple < 13.5f) stoneW = Mathf.Max(stoneW, 1f - Smooth01(Mathf.Clamp01((dTemple - 9.0f) / 4.5f)));
            float dAltar = Vector2.Distance(pt, new Vector2(0f, 168f));
            if (dAltar < 20.0f) stoneW = Mathf.Max(stoneW, 1f - Smooth01(Mathf.Clamp01((dAltar - 14.0f) / 6.0f)));

            // B: cliff & steep rock weight
            float slopeCos = Mathf.Clamp01(nrm.y);
            float rockWall = Mathf.Clamp01((0.72f - carveMask) / 0.45f);
            float rockSlope = Mathf.Clamp01((0.86f - slopeCos) / 0.24f);
            float rockPeak = p.y > 23.5f ? Mathf.Clamp01((p.y - 23.5f) / 8f) : 0f;
            float cliffW = Mathf.Clamp01(Mathf.Max(rockWall, Mathf.Max(rockSlope, rockPeak)));

            // A: creek riverbed dampness weight (includes Zone 1 Jade Pond & Brook)
            Vector2 z1PondRel = new Vector2((p.x + 5.0f) / 11.5f, (p.z + 94.0f) / 8.0f);
            float z1PondNorm = z1PondRel.magnitude;
            float dZ1Brook = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-5.0f, -94.0f), new Vector2(-4.5f, -112.0f), out _),
                DistancePointToSegment(pt, new Vector2(-4.5f, -112.0f), new Vector2(-16.0f, -124.0f), out _));

            float dC1 = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-174f, -74f), new Vector2(-152f, -34f), out _),
                DistancePointToSegment(pt, new Vector2(-152f, -34f), new Vector2(-128f, -34f), out _));
            float dC2 = DistancePointToSegment(pt, new Vector2(96f, -48f), new Vector2(128f, -76f), out _);
            float dC3 = (p.x >= -34f && p.x <= 34f) ? Mathf.Abs(p.z - (44.0f + 2.8f * Mathf.Sin(p.x * 0.09f))) : 99f;
            float riverW = 0f;
            if (z1PondNorm < 1.25f && p.y < 2.35f)
            {
                riverW = Mathf.Max(riverW, 1f - Smooth01(Mathf.Clamp01((z1PondNorm - 0.72f) / 0.53f)));
                trailW *= Mathf.Clamp01((z1PondNorm - 0.85f) / 0.40f);
            }
            if (dZ1Brook < 5.0f && p.y < 2.35f)
            {
                riverW = Mathf.Max(riverW, 1f - Smooth01(Mathf.Clamp01((dZ1Brook - 1.8f) / 3.2f)));
                trailW *= Mathf.Clamp01((dZ1Brook - 2.2f) / 2.8f);
            }
            if (dC1 < 5.0f && p.y < 0.1f) riverW = Mathf.Max(riverW, 1f - Smooth01(Mathf.Clamp01((dC1 - 2.0f) / 3.0f)));
            if (dC2 < 4.6f && p.y < 3.6f) riverW = Mathf.Max(riverW, 1f - Smooth01(Mathf.Clamp01((dC2 - 1.8f) / 2.8f)));
            if (dC3 < 4.5f && p.y < 9.7f) riverW = Mathf.Max(riverW, 1f - Smooth01(Mathf.Clamp01((dC3 - 1.8f) / 2.7f)));

            colors[i] = new Color(trailW, stoneW, cliffW, riverW);
        }

        mesh.colors = colors;
        mesh.RecalculateBounds();

        if (isNewAsset)
        {
            AssetDatabase.CreateAsset(mesh, TerrainMeshAssetPath);
        }
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static void AddFacetTriangle(
        Vector3 a, Vector3 b, Vector3 c, ref int v, int triIdx,
        Vector3[] verts, Vector3[] normals, Color[] colors, int[] indices)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        if (normal.y < 0f) normal = -normal;
        Vector3 center = (a + b + c) / 3f;
        Color col = SampleTerrainColor(center.x, center.z, center.y, normal, triIdx);

        verts[v] = a; normals[v] = normal; colors[v] = col; indices[v] = v; v++;
        verts[v] = b; normals[v] = normal; colors[v] = col; indices[v] = v; v++;
        verts[v] = c; normals[v] = normal; colors[v] = col; indices[v] = v; v++;
    }

    private static float SampleGroundY(MeshCollider terrainCol, float x, float z)
    {
        if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 220f))
        {
            return hit.point.y;
        }
        return SampleTerrainHeight(x, z);
    }

    // -------------------------------------------------------------------------
    // 01_TerrainAndPaths (3 Localized Mountain Creeks, 3 Timber Bridges & Grand Stairs)
    // -------------------------------------------------------------------------

    private static MeshCollider BuildTerrainAndRiver(Transform parent, MaterialBank mats)
    {
        Mesh terrainMesh = BuildOpenWorldTerrainMesh();

        var terrainGo = new GameObject("OpenWorldValleyTerrain");
        terrainGo.transform.SetParent(parent, false);
        terrainGo.isStatic = true;
        terrainGo.AddComponent<MeshFilter>().sharedMesh = terrainMesh;
        terrainGo.AddComponent<MeshRenderer>().sharedMaterial = mats.Terrain;
        var terrainCol = terrainGo.AddComponent<MeshCollider>();
        terrainCol.sharedMesh = terrainMesh;

        // 1. West Gorge & Grotto Creek water (below -0.95m, tightly bounded)
        CreateVisualBox(parent, "WestCreekWater_A", new Vector3(-163f, -0.95f, -54f), new Vector3(14f, 0.2f, 48f), Quaternion.Euler(0f, -29f, 0f), mats.StreamWater);
        CreateVisualBox(parent, "WestCreekWater_B", new Vector3(-142f, -0.95f, -34f), new Vector3(32f, 0.2f, 13f), Quaternion.identity, mats.StreamWater);

        // Bridge 1: West Gorge Bridge along Pass 2->3 (X=-146, Z=-43..-25)
        float b1SouthY = Mathf.Max(3.6f, SampleGroundY(terrainCol, -146f, -43.5f));
        float b1NorthY = Mathf.Max(5.2f, SampleGroundY(terrainCol, -146f, -24.5f));
        BuildTimberBridgeWithRamps(parent, "WestGorgeBridge",
            new Vector3(-146f, 4.6f, -40.5f), new Vector3(-146f, 4.6f, -27.5f),
            new Vector3(-146f, b1SouthY, -44.2f), new Vector3(-146f, b1NorthY, -23.8f), 6.0f, mats);

        // 2. East Gorge Creek water crossing Pass 1->5 perpendicularly ((96,-48)->(128,-76))
        CreateVisualBox(parent, "EastGorgeWater", new Vector3(112f, 2.55f, -62f), new Vector3(12f, 0.2f, 44f), Quaternion.Euler(0f, 131f, 0f), mats.StreamWater);

        // Bridge 2: East Gorge Bridge along Pass 1->5 ((105,-67.5) -> (118,-55))
        float b2StartY = SampleGroundY(terrainCol, 102f, -70f);
        float b2EndY = SampleGroundY(terrainCol, 121f, -52f);
        BuildTimberBridgeWithRamps(parent, "EastGorgeBridge",
            new Vector3(105.5f, 5.8f, -67.0f), new Vector3(117.5f, 6.4f, -55.5f),
            new Vector3(102f, b2StartY, -70f), new Vector3(121f, b2EndY, -52f), 5.6f, mats);

        // 3. Zone 4 Bamboo Brook water & Bridge 3
        CreateVisualBox(parent, "BambooBrookWater", new Vector3(0f, 9.25f, 44f), new Vector3(68f, 0.2f, 12f), Quaternion.identity, mats.StreamWater);

        float b3SouthY = SampleGroundY(terrainCol, 0f, 34f);
        float b3NorthY = SampleGroundY(terrainCol, 0f, 54f);
        BuildTimberBridgeWithRamps(parent, "BambooSanctuaryBridge",
            new Vector3(0f, 11.4f, 37.5f), new Vector3(0f, 11.4f, 50.5f),
            new Vector3(0f, b3SouthY, 34.0f), new Vector3(0f, b3NorthY, 54.0f), 6.4f, mats);

        // Decorative stone stair treads along Grand Curved Ascent (Pass 4->6: (0,82)->(-28,118)->(0,144))
        var stairsRoot = CreateChild(parent, "GrandSummitStairTreads");
        PlaceStairTreadsAlongSegment(stairsRoot, terrainCol, new Vector2(0f, 84f), new Vector2(-28f, 118f), 1.35f, 7.2f, mats.StonePath, "Lower");
        PlaceStairTreadsAlongSegment(stairsRoot, terrainCol, new Vector2(-28f, 118f), new Vector2(0f, 144f), 1.35f, 7.2f, mats.StonePath, "Upper");

        return terrainCol;
    }

    private static void PlaceStairTreadsAlongSegment(
        Transform parent, MeshCollider terrainCol, Vector2 a, Vector2 b, float spacing, float width, Material mat, string prefix)
    {
        Vector2 delta = b - a;
        float len = delta.magnitude;
        int count = Mathf.Max(2, Mathf.FloorToInt(len / spacing));
        Quaternion rot = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.y).normalized, Vector3.up);
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector2 pt = Vector2.Lerp(a, b, t);
            float y = SampleGroundY(terrainCol, pt.x, pt.y);
            CreateVisualBox(parent, $"Tread_{prefix}_{i:00}", new Vector3(pt.x, y - 0.02f, pt.y),
                new Vector3(width, 0.12f, 0.85f), rot, mat);
        }
    }

    private static void BuildTimberBridgeWithRamps(
        Transform parent, string name, Vector3 startTop, Vector3 endTop, Vector3 southAnchor, Vector3 northAnchor, float width, MaterialBank mats)
    {
        var root = CreateChild(parent, name);
        Vector3 dir = endTop - startTop;
        float len = dir.magnitude;
        Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        Vector3 mid = (startTop + endTop) * 0.5f;

        CreateWalkableRotatedBox(root, "BridgeDeck", mid - (rot * Vector3.up) * 0.25f, new Vector3(width, 0.5f, len), rot, mats.WoodBridge);

        BuildSlopedRamp(root, "ApproachSouth", southAnchor - Vector3.up * 0.12f, startTop, width, 0.5f, mats.WoodBridge);
        BuildSlopedRamp(root, "ApproachNorth", endTop, northAnchor - Vector3.up * 0.12f, width, 0.5f, mats.WoodBridge);

        int plankCount = Mathf.Max(10, Mathf.RoundToInt(len * 1.25f));
        for (int i = 0; i < plankCount; i++)
        {
            float t = (i + 0.5f) / plankCount;
            Vector3 p = Vector3.Lerp(startTop, endTop, t);
            CreateVisualBox(root, $"Plank_{i:00}", p + (rot * Vector3.up) * 0.02f, new Vector3(width + 0.2f, 0.04f, 0.65f), rot, mats.WoodBridge);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 sideOffset = rot * Vector3.right * (side * (width * 0.5f - 0.15f));
            CreateWalkableRotatedBox(root, $"RailBeam_{(side < 0 ? "L" : "R")}", mid + sideOffset + Vector3.up * 0.72f,
                new Vector3(0.18f, 0.14f, len + 0.4f), rot, mats.WoodBridge);

            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                Vector3 p = Vector3.Lerp(startTop, endTop, t) + sideOffset;
                CreateWalkableRotatedBox(root, $"Post_{(side < 0 ? "L" : "R")}_{i}", p + Vector3.up * 0.45f,
                    new Vector3(0.24f, 0.95f, 0.24f), rot, mats.WoodBridge);
            }
        }
    }

    // -------------------------------------------------------------------------
    // 02_CliffsAndBoundaries (Automated Ridge & Rim Canyon Cliffs + Boulders)
    // -------------------------------------------------------------------------

    private static void BuildCliffsAndBoundaries(Transform parent, MeshCollider terrainCol, MaterialBank mats)
    {
        GameObject lpwBoulderPrefab = Load<GameObject>(LPWPrefabDir + "LPW_Rock_Boulder_A1_01.prefab");
        GameObject snpRock5 = Load<GameObject>(SNPPrefabDir + "Rock_05.prefab");
        GameObject snpRock4 = Load<GameObject>(SNPPrefabDir + "Rock_04.prefab");
        GameObject wallBroken = Load<GameObject>(KayKitDungeonDir + "wall_broken.fbx");
        GameObject wallEndBroken = Load<GameObject>(KayKitDungeonDir + "wall_end_broken.fbx");

        var rng = new System.Random(5042);

        // Boulders framing hidden chest alcoves & rustic Zone 1 waysides
        (Vector2 xz, float yaw, float scale, bool useLpw)[] boulders =
        {
            // Zone 1 Back-Garden Bamboo Trail flanking boulders
            (new Vector2(-17.5f, -162.5f),  40f, 1.25f, true),
            (new Vector2(-24.0f, -152.0f), 155f, 1.35f, false),
            (new Vector2(  8.5f, -148.0f),  35f, 1.30f, true),
            // Zone 2 West River Grotto (Chest #3)
            (new Vector2(-164.0f,  -71.0f),  35f, 1.45f, true),
            (new Vector2(-172.0f,  -77.5f), 150f, 1.55f, false),
            // Zone 3 Hidden West Ravine (Chest #5)
            (new Vector2(-166.5f,   74.5f),  80f, 1.40f, true),
            (new Vector2(-174.0f,   81.0f), 205f, 1.50f, false),
            // Zone 6 Summit West Cleft (Chest #8)
            (new Vector2( -34.5f,  171.0f),  65f, 1.40f, true),
            (new Vector2( -41.5f,  177.5f), 190f, 1.50f, false),
        };

        // Low ruined stone walls along Zone 1 bamboo trails (Phantom Blade Zero vibe)
        (float x, float z, float yaw, bool endPiece)[] z1Walls =
        {
            (  7.2f, -149.0f, 108f, false),
            ( -3.6f, -141.5f,  72f, true),
            ( 13.8f, -129.0f, 115f, false),
            (-19.2f, -162.8f,  35f, false),
            (-24.8f, -163.0f, 128f, true),
        };
        for (int i = 0; i < z1Walls.Length; i++)
        {
            var w = z1Walls[i];
            float wy = SampleGroundY(terrainCol, w.x, w.z);
            InstantiateProp(w.endPiece ? wallEndBroken : wallBroken, parent, $"Zone1_LowStoneWall_{i:00}",
                new Vector3(w.x, wy - 0.1f, w.z), Quaternion.Euler(0f, w.yaw, 0f), new Vector3(0.85f, 0.45f, 0.85f), null, keepColliders: true);
        }

        for (int i = 0; i < boulders.Length; i++)
        {
            var b = boulders[i];
            float y = SampleGroundY(terrainCol, b.xz.x, b.xz.y);
            if (b.useLpw)
            {
                InstantiateProp(lpwBoulderPrefab, parent, $"Boulder_LPW_{i:00}", new Vector3(b.xz.x, y - 0.15f, b.xz.y),
                    Quaternion.Euler(0f, b.yaw, 0f), Vector3.one * b.scale, mats.LpwSolid, keepColliders: true);
            }
            else
            {
                InstantiateProp(snpRock5, parent, $"Boulder_SNP_{i:00}", new Vector3(b.xz.x, y + 0.55f * b.scale, b.xz.y),
                    Quaternion.Euler(0f, b.yaw, 0f), Vector3.one * b.scale, mats.SnpSolid, keepColliders: true);
            }
        }

        Vector2[] detailRocks =
        {
            new Vector2(-6f, -135f), new Vector2(36f, -110f), new Vector2(-102f, -88f),
            new Vector2(-132f, -54f), new Vector2(-106f, 22f), new Vector2(-10f, 64f),
            new Vector2(138f, 22f), new Vector2(18f, 152f)
        };
        for (int i = 0; i < detailRocks.Length; i++)
        {
            float y = SampleGroundY(terrainCol, detailRocks[i].x, detailRocks[i].y);
            InstantiateProp(snpRock4, parent, $"Rock_Detail_{i:00}", new Vector3(detailRocks[i].x, y - 0.05f, detailRocks[i].y),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * 1.2f, mats.SnpSolid, keepColliders: false);
        }
    }

    // -------------------------------------------------------------------------
    // 03_ArchitectureAndLandmarks (Chokepoint Gates, Abandoned Structures, Boss Sanctum)
    // -------------------------------------------------------------------------

    private static void BuildArchitectureAndLandmarks(Transform parent, Transform chestsParent, MeshCollider terrainCol, MaterialBank mats)
    {
        GameObject commonChestPrefab = Load<GameObject>(CommonChestPrefabPath);
        GameObject rareChestPrefab = Load<GameObject>(RareChestPrefabPath);

        // 1. 5 Pass Chokepoint Gates (no TrailheadGate at Spawn so Master's House opens onto the forest)
        (string name, float x, float z, float yaw, float span)[] gates =
        {
            ("Gate_Pass1To2",    -48f, -138f,  -72f, 5.8f),
            ("Gate_Pass1To5",    134f,  -26f,    8f, 5.8f),
            ("Gate_Pass3To4",    -58f,   12f,  104f, 5.8f),
            ("Gate_Pass5To4",     64f,   78f, -108f, 5.8f),
            ("Gate_Pass5To6",    112f,  126f,    0f, 5.8f),
        };
        foreach (var g in gates)
        {
            float gy = SampleGroundY(terrainCol, g.x, g.z);
            BuildStoneGate(CreateChild(parent, g.name), new Vector3(g.x, gy, g.z), g.yaw, g.span, 4.6f, mats);
        }

        // 2. Waystone Shrines in Zone Courtyards
        (string name, float x, float z, float yaw)[] waystones =
        {
            ("Waystone_Zone1Plaza",   14.0f, -116.0f, -135f),
            ("Waystone_Zone2Woods", -112.0f,  -92.0f,   45f),
            ("Waystone_Zone4Brook",   -6.0f,   32.0f,   25f),
            ("Waystone_Zone5Ridge",  122.0f,   22.0f, -120f),
        };
        foreach (var w in waystones)
        {
            float wy = SampleGroundY(terrainCol, w.x, w.z);
            var wg = CreateChild(parent, w.name);
            PlaceKayKitProp(wg, "Pillar", "pillar_decorated", mats.AncientStone, new Vector3(w.x, wy, w.z), 3.1f, w.yaw, addCollider: true);
            PlaceKayKitProp(wg, "Rubble", "rubble_half", mats.AncientStone, new Vector3(w.x + 1.1f, wy, w.z - 0.7f), 0.75f, w.yaw + 40f, addCollider: true);
            PlaceTorchWithFlame(wg, "Torch", new Vector3(w.x, wy + 1.65f, w.z) + Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward * 0.55f, w.yaw, mats, 3.6f);
        }

        // 3. Bridge Torch Columns (placed cleanly outside bridge edge railings)
        PlaceBridgeTorchColumn(parent, "Bridge1_SL", new Vector3(-149.4f, 4.6f, -40.2f), 0f, mats);
        PlaceBridgeTorchColumn(parent, "Bridge1_NR", new Vector3(-142.6f, 4.6f, -27.8f), 180f, mats);
        PlaceBridgeTorchColumn(parent, "Bridge2_SL", new Vector3(103.0f, 5.8f, -64.5f), 45f, mats);
        PlaceBridgeTorchColumn(parent, "Bridge2_NR", new Vector3(120.0f, 6.4f, -58.0f), 225f, mats);
        PlaceBridgeTorchColumn(parent, "Bridge3_SL", new Vector3(-3.6f, 11.4f, 37.8f), 0f, mats);
        PlaceBridgeTorchColumn(parent, "Bridge3_NR", new Vector3(3.6f, 11.4f, 50.2f), 180f, mats);

        // 4. Abandoned Structures & Zone 1 Master Hermitage across Zones 1 - 5:
        // Zone 1: Closed Master's House (-12, 3.0, -150) + Walk-in Relic Hut (-30, 3.0, -172) + Guard Pavilion (54, 3.0, -114)
        BuildMasterHermitage(parent, new Vector3(-12f, 3.0f, -150f), 135f);
        BuildZone1RelicHut(parent, chestsParent, commonChestPrefab, new Vector3(-30f, 3.0f, -172f), 45f);
        BuildAbandonedOpenPavilion(parent, "Zone1_GuardPavilion", new Vector3(54f, 3.0f, -114f), 210f, withWeaponRack: true);

        // Zone 2: Abandoned Forest Teahouse (-124, 2.5, -104) + Chest #2 INSIDE
        BuildAbandonedTeahouse(parent, chestsParent, commonChestPrefab, new Vector3(-124f, 2.5f, -104f), 45f);

        // Zone 3: Abandoned 2-Story Wuxia Inn (-134, 11.5, 46) + Climbable Stairs + Chest #4 UPSTAIRS
        BuildAbandonedWuxiaInn(parent, chestsParent, rareChestPrefab, terrainCol, new Vector3(-134f, 11.5f, 46f), 135f);

        // Zone 4: Moon Gate Ruined Temple (18, 11.5, 70) + Chest #7 + Abandoned Monk Cabin (-24, 11.5, 78)
        BuildMoonGateRuinedTemple(parent, chestsParent, rareChestPrefab, new Vector3(18f, 11.5f, 70f), mats);
        BuildAbandonedOpenPavilion(parent, "Zone4_MonkCabin", new Vector3(-24f, 11.5f, 78f), 135f, withWeaponRack: false);

        // Zone 5: East Pine Cliff Watchtower (148, 15.0, 48) + Chest #6 ON DECK
        BuildEastCliffWatchtower(parent, chestsParent, commonChestPrefab, terrainCol, new Vector3(148f, 15.0f, 48f), -135f);

        // 5. Grand Curved Ascent Colonnade along Pass 4->6 ((0,82) -> (-28,118) -> (0,144))
        var grandColonnade = CreateChild(parent, "GrandSummitColonnade");
        PlaceColonnadeAlongSegment(grandColonnade, terrainCol, new Vector2(0f, 86f), new Vector2(-28f, 118f), 4, 4.6f, mats, "Lower");
        PlaceColonnadeAlongSegment(grandColonnade, terrainCol, new Vector2(-24f, 122f), new Vector2(0f, 145f), 4, 4.6f, mats, "Upper");

        // 6. Zone 6: Northern Summit Boss Sanctum (0, 22.0, 168) + BossArenaPortal at (0, 22.0, 188)
        var summitAltar = CreateChild(parent, "Zone6_SummitBossAltar");
        Vector3 altarCenter = new Vector3(0f, 22.0f, 168f);
        CreateVisualBox(summitAltar, "SummitAltarDais", altarCenter + Vector3.up * 0.015f, new Vector3(22.0f, 0.03f, 22.0f), Quaternion.identity, mats.StonePath);
        CreateVisualBox(summitAltar, "SummitAltarInnerRing", altarCenter + Vector3.up * 0.025f, new Vector3(15.0f, 0.02f, 15.0f), Quaternion.Euler(0f, 45f, 0f), mats.StoneTrim);

        for (int i = 0; i < 8; i++)
        {
            if (i == 2 || i == 6) continue;
            float angle = i * 45f * Mathf.Deg2Rad;
            Vector3 p = altarCenter + new Vector3(Mathf.Cos(angle) * 15.5f, 0f, Mathf.Sin(angle) * 15.5f);
            float yaw = Quaternion.LookRotation((altarCenter - p).normalized).eulerAngles.y;
            PlaceKayKitProp(summitAltar, $"AltarPillar_{i}", "pillar_decorated", mats.AncientStone, p, 4.8f, yaw, addCollider: true);
            PlaceKayKitProp(summitAltar, $"AltarBanner_{i}", "banner_red", mats.CrimsonBanner,
                p + Vector3.up * 1.85f + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.55f, 2.05f, yaw, addCollider: false);
            PlaceTorchWithFlame(summitAltar, $"AltarTorch_{i}",
                p + Vector3.up * 2.4f + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.62f, yaw, mats, 4.5f);
        }

        BuildSummitBossPortal(summitAltar, new Vector3(0f, 22.0f, 188f), mats);
    }

    private static void PlaceColonnadeAlongSegment(
        Transform parent, MeshCollider terrainCol, Vector2 a, Vector2 b, int pairs, float halfOffset, MaterialBank mats, string tag)
    {
        Vector2 dir = (b - a).normalized;
        Vector2 right = new Vector2(dir.y, -dir.x);
        float baseYaw = Mathf.Atan2(right.x, right.y) * Mathf.Rad2Deg;

        for (int i = 0; i < pairs; i++)
        {
            float t = (i + 0.5f) / pairs;
            Vector2 mid = Vector2.Lerp(a, b, t);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 p = mid + right * (side * halfOffset);
                float py = SampleGroundY(terrainCol, p.x, p.y);
                float yaw = side < 0 ? baseYaw : baseYaw + 180f;
                Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                PlaceKayKitProp(parent, $"SummitCol_{tag}_{i}_{(side < 0 ? "L" : "R")}",
                    i % 2 == 0 ? "pillar_decorated" : "column", mats.AncientStone, new Vector3(p.x, py, p.y), 3.8f, yaw, addCollider: true);
                PlaceTorchWithFlame(parent, $"SummitTorch_{tag}_{i}_{(side < 0 ? "L" : "R")}",
                    new Vector3(p.x, py + 2.05f, p.y) + fwd * 0.45f, yaw, mats, 3.8f);
            }
        }
    }

    private static void BuildAbandonedOpenPavilion(Transform parent, string name, Vector3 worldPos, float yaw, bool withWeaponRack)
    {
        var pavilion = CreateChild(parent, name);
        pavilion.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        GameObject brickFloor = Load<GameObject>(TeahouseDir + "A13_Brick_Floor_Module.fbx");
        GameObject timberCol = Load<GameObject>(TeahouseDir + "A07_Timber_Column.fbx");
        GameObject ceilingPanel = Load<GameObject>(TeahouseDir + "A15_Ceiling_Panel.fbx");
        GameObject roofSlope = Load<GameObject>(TeahouseDir + "A16_Straight_Tiled_Roof_Slope.fbx");
        GameObject roofRidge = Load<GameObject>(TeahouseDir + "A18_Roof_Ridge_Cap.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject lantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
        GameObject table = Load<GameObject>(TeahouseDir + "B01_Square_Tea_Table.fbx");
        GameObject weaponRack = Load<GameObject>(KayKitDungeonDir + "weaponRack.fbx");
        GameObject bamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");

        AddLocalBoxCollider(pavilion, "PavilionFloorCol", Vector3.zero, new Vector3(4.2f, 0.24f, 4.2f), Quaternion.identity);
        for (int ix = 0; ix < 2; ix++)
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(brickFloor, pavilion, $"Floor_{ix}_{iz}", pavilion.TransformPoint(new Vector3(-1f + ix * 2f, 0f, -1f + iz * 2f)), pavilion.rotation, Vector3.one, null, false);

        Vector3[] cols = { new Vector3(-1.85f, 0.12f, -1.85f), new Vector3(1.85f, 0.12f, -1.85f), new Vector3(-1.85f, 0.12f, 1.85f), new Vector3(1.85f, 0.12f, 1.85f) };
        for (int i = 0; i < cols.Length; i++)
            InstantiateProp(timberCol, pavilion, $"Col_{i}", pavilion.TransformPoint(cols[i]), pavilion.rotation, Vector3.one, null, true);

        for (int ix = 0; ix < 2; ix++)
        {
            float px = -1.1f + ix * 2.2f;
            InstantiateProp(roofSlope, pavilion, $"RoofF_{ix}", pavilion.TransformPoint(new Vector3(px, 3.1f, 0f)), pavilion.rotation, new Vector3(1.15f, 1.05f, 1.05f), null, false);
            InstantiateProp(roofSlope, pavilion, $"RoofB_{ix}", pavilion.TransformPoint(new Vector3(px, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1.15f, 1.05f, 1.05f), null, false);
            InstantiateProp(roofRidge, pavilion, $"Ridge_{ix}", pavilion.TransformPoint(new Vector3(px, 4.52f, 0f)), pavilion.rotation, new Vector3(1.15f, 1f, 1f), null, false);
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(ceilingPanel, pavilion, $"Ceiling_{ix}_{iz}", pavilion.TransformPoint(new Vector3(-1f + ix * 2f, 3.02f, -1f + iz * 2f)), pavilion.rotation, Vector3.one, null, false);
        }
        InstantiateProp(gableWall, pavilion, "Gable_L", pavilion.TransformPoint(new Vector3(-1.95f, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.41f, 0.71f, 1f), null, false);
        InstantiateProp(gableWall, pavilion, "Gable_R", pavilion.TransformPoint(new Vector3( 1.95f, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.41f, 0.71f, 1f), null, false);

        PlaceLanternWithLight(pavilion, "Lantern", new Vector3(0f, 2.7f, 0f), lantern, 4.0f);
        if (withWeaponRack)
            InstantiateProp(weaponRack, pavilion, "WeaponRack", pavilion.TransformPoint(new Vector3(-1.1f, 0.12f, -1.1f)), pavilion.rotation * Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.25f, null, false);
        else
            InstantiateProp(table, pavilion, "MonkTable", pavilion.TransformPoint(new Vector3(-0.9f, 0.12f, -0.9f)), pavilion.rotation * Quaternion.Euler(0f, 15f, 0f), Vector3.one, null, false);

        InstantiateProp(bamboo, pavilion, "BambooSide", pavilion.TransformPoint(new Vector3(2.8f, 0f, -1.5f)), pavilion.rotation, Vector3.one * 1.25f, null, false);
    }

    private static void BuildMasterHermitage(Transform archParent, Vector3 worldPos, float yaw)
    {
        var root = CreateChild(archParent, "Zone1_MasterHermitage");
        root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        GameObject solidWall = Load<GameObject>(TeahouseDir + "A01_Solid_Wall.fbx");
        GameObject winWall = Load<GameObject>(TeahouseDir + "A02_Lattice_Window_Wall.fbx");
        GameObject doorFrame = Load<GameObject>(TeahouseDir + "A03_Entrance_Door_Frame.fbx");
        GameObject closedDoors = Load<GameObject>(TeahouseDir + "A04_Double_Wooden_Doors.fbx");
        GameObject woodFloor = Load<GameObject>(TeahouseDir + "A14_Wood_Floor_Module.fbx");
        GameObject ceilingPanel = Load<GameObject>(TeahouseDir + "A15_Ceiling_Panel.fbx");
        GameObject roofSlope = Load<GameObject>(TeahouseDir + "A16_Straight_Tiled_Roof_Slope.fbx");
        GameObject roofRidge = Load<GameObject>(TeahouseDir + "A18_Roof_Ridge_Cap.fbx");
        GameObject steps = Load<GameObject>(TeahouseDir + "A19_Entrance_Steps.fbx");
        GameObject plaque = Load<GameObject>(TeahouseDir + "E01_Teahouse_Horizontal_Plaque.fbx");
        GameObject couplets = Load<GameObject>(TeahouseDir + "E10_Paired_Couplets.fbx");
        GameObject roundLantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
        GameObject longLantern = Load<GameObject>(TeahouseDir + "E06_Long_Lantern.fbx");
        GameObject hangingPaint = Load<GameObject>(TeahouseDir + "E09_Ink_Bamboo_Hanging_Painting.fbx");
        GameObject pottedPlant = Load<GameObject>(TeahouseDir + "E16_Potted_Plant.fbx");
        GameObject bamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");
        GameObject teaTableRound = Load<GameObject>(TeahouseDir + "B02_Round_Tea_Table.fbx");
        GameObject armChair = Load<GameObject>(TeahouseDir + "B06_Armchair.fbx");
        GameObject cabinetTall = Load<GameObject>(TeahouseDir + "B10_Tea_Display_Cabinet.fbx");
        GameObject cabinetLow = Load<GameObject>(TeahouseDir + "B11_Low_Storage_Cabinet.fbx");
        GameObject screen = Load<GameObject>(TeahouseDir + "B12_Folding_Screen.fbx");
        GameObject teapot = Load<GameObject>(TeahouseDir + "C01_Teapot.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject courtyardGate = Load<GameObject>(WuxiaInnDir + "CourtyardGate.fbx");
        GameObject stonePaving = Load<GameObject>(WuxiaInnDir + "StonePaving.fbx");
        GameObject stoneWell = Load<GameObject>(WuxiaInnDir + "StoneWell.fbx");
        GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");

        // Solid exterior-only collider for Master's House
        AddLocalBoxCollider(root, "HermitageSolidCol", new Vector3(0f, 1.6f, 0f), new Vector3(6.3f, 3.2f, 4.3f), Quaternion.identity);

        // 3x2 floor base + front courtyard stone paving under SuFu
        for (int ix = -1; ix <= 1; ix++)
            for (int iz = 0; iz <= 1; iz++)
                InstantiateProp(woodFloor, root, $"Floor_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 2f, 0f, -1f + iz * 2f)), root.rotation, Vector3.one, null, false);

        InstantiateProp(stonePaving, root, "FrontCourtPaving_L", root.TransformPoint(new Vector3(-1.5f, 0.08f, 3.65f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(stonePaving, root, "FrontCourtPaving_R", root.TransformPoint(new Vector3( 1.5f, 0.08f, 3.65f)), root.rotation, Vector3.one, null, false);

        // Entrance steps + closed front facade (windows at +/-2, closed Double_Wooden_Doors at 0)
        InstantiateProp(steps, root, "EntranceSteps", root.TransformPoint(new Vector3(0f, 0f, 2.17f)),
            root.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1f, 0.35f, 1f), null, false);
        InstantiateProp(winWall, root, "WallFront_L", root.TransformPoint(new Vector3(-2f, 0.12f, 2f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(doorFrame, root, "DoorFront_Frame", root.TransformPoint(new Vector3(0f, 0.12f, 2f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(closedDoors, root, "DoorFront_Closed", root.TransformPoint(new Vector3(0f, 0.12f, 2.02f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(winWall, root, "WallFront_R", root.TransformPoint(new Vector3(2f, 0.12f, 2f)), root.rotation, Vector3.one, null, false);

        // Back & side walls
        for (int ix = -1; ix <= 1; ix++)
            InstantiateProp(solidWall, root, $"WallBack_{ix}", root.TransformPoint(new Vector3(ix * 2f, 0.12f, -2f)), root.rotation, Vector3.one, null, false);
        for (int iz = 0; iz <= 1; iz++)
        {
            GameObject wPiece = (iz == 1) ? winWall : solidWall;
            InstantiateProp(wPiece, root, $"WallLeft_{iz}", root.TransformPoint(new Vector3(-3f, 0.12f, -1f + iz * 2f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
            InstantiateProp(wPiece, root, $"WallRight_{iz}", root.TransformPoint(new Vector3(3f, 0.12f, -1f + iz * 2f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one, null, false);
        }

        // Plaque, paired red couplets, warm lanterns & yard props
        InstantiateProp(plaque, root, "HermitagePlaque", root.TransformPoint(new Vector3(0f, 2.75f, 2.18f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(couplets, root, "HermitageCouplets", root.TransformPoint(new Vector3(0f, 0.95f, 2.16f)), root.rotation, Vector3.one, null, false);
        PlaceLanternWithLight(root, "Lantern_L", new Vector3(-1.35f, 2.15f, 2.35f), longLantern, 3.8f);
        PlaceLanternWithLight(root, "Lantern_R", new Vector3( 1.35f, 2.15f, 2.35f), longLantern, 3.8f);
        InstantiateProp(pottedPlant, root, "PottedPlant_L", root.TransformPoint(new Vector3(-2.35f, 0.05f, 2.65f)), root.rotation, Vector3.one * 1.15f, null, false);
        InstantiateProp(pottedPlant, root, "PottedPlant_R", root.TransformPoint(new Vector3( 2.35f, 0.05f, 2.65f)), root.rotation, Vector3.one * 1.15f, null, false);
        InstantiateProp(stoneWell, root, "MasterYardWell", root.TransformPoint(new Vector3(-4.4f, 0f, 2.2f)), root.rotation, Vector3.one, null, true);
        InstantiateProp(woodpile, root, "MasterWoodpile", root.TransformPoint(new Vector3(4.1f, 0f, -1.2f)), root.rotation, Vector3.one, null, false);

        // Sealed ceiling & triangular gable end walls + pitched tiled roof spanning Z: -2..+2
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = 0; iz <= 1; iz++)
                InstantiateProp(ceilingPanel, root, $"Ceiling_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 2f, 3.05f, -1f + iz * 2f)), root.rotation, Vector3.one, null, false);

            Vector3 roofScale = new Vector3(1.18f, 1.15f, 1.15f);
            InstantiateProp(roofSlope, root, $"RoofFront_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 3.12f, 0f)), root.rotation, roofScale, null, false);
            InstantiateProp(roofSlope, root, $"RoofBack_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 3.12f, 0f)), root.rotation * Quaternion.Euler(0f, 180f, 0f), roofScale, null, false);
            InstantiateProp(roofRidge, root, $"RoofRidge_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 4.68f, 0f)), root.rotation, new Vector3(1.18f, 1f, 1f), null, false);
        }
        InstantiateProp(gableWall, root, "Gable_L", root.TransformPoint(new Vector3(-2.98f, 3.00f, 0f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.50f, 0.82f, 1f), null, false);
        InstantiateProp(gableWall, root, "Gable_R", root.TransformPoint(new Vector3( 2.98f, 3.00f, 0f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.50f, 0.82f, 1f), null, false);

        // Furnished cozy Wuxia study interior visible through lattice windows
        InstantiateProp(teaTableRound, root, "StudyTeaTable", root.TransformPoint(new Vector3(0.35f, 0.12f, 0.25f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(teapot, root, "StudyTeapot", root.TransformPoint(new Vector3(0.35f, 0.89f, 0.25f)), root.rotation * Quaternion.Euler(0f, 35f, 0f), Vector3.one, null, false);
        InstantiateProp(armChair, root, "StudyChair_L", root.TransformPoint(new Vector3(-0.55f, 0.12f, 0.25f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
        InstantiateProp(armChair, root, "StudyChair_R", root.TransformPoint(new Vector3( 1.25f, 0.12f, 0.25f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one, null, false);
        InstantiateProp(cabinetTall, root, "StudyCabinetTall", root.TransformPoint(new Vector3(-1.65f, 0.12f, -1.62f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(cabinetLow, root, "StudyCabinetLow", root.TransformPoint(new Vector3( 1.65f, 0.12f, -1.62f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(hangingPaint, root, "StudyPainting", root.TransformPoint(new Vector3(0f, 1.35f, -1.84f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(screen, root, "StudyScreen", root.TransformPoint(new Vector3(-2.15f, 0.12f, -0.35f)), root.rotation * Quaternion.Euler(0f, 28f, 0f), Vector3.one, null, false);
        PlaceLanternWithLight(root, "StudyWarmLantern", new Vector3(0f, 2.30f, 0f), roundLantern, 4.5f);

        // Open CourtyardGate on the SW garden side framing the back-garden bamboo path to the Relic Hut
        InstantiateProp(courtyardGate, root, "BackGardenGate", root.TransformPoint(new Vector3(4.65f, 0f, 1.0f)),
            root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
        AddLocalBoxCollider(root, "GatePostCol_L", new Vector3(4.65f, 1.3f, -0.2f), new Vector3(0.4f, 2.6f, 0.45f), Quaternion.identity);
        AddLocalBoxCollider(root, "GatePostCol_R", new Vector3(4.65f, 1.3f,  2.2f), new Vector3(0.4f, 2.6f, 0.45f), Quaternion.identity);
        InstantiateProp(bamboo, root, "GateBamboo_L", root.TransformPoint(new Vector3(4.9f, 0f, -0.9f)), root.rotation, Vector3.one * 1.55f, null, false);
        InstantiateProp(bamboo, root, "GateBamboo_R", root.TransformPoint(new Vector3(4.9f, 0f,  2.8f)), root.rotation * Quaternion.Euler(0f, 40f, 0f), Vector3.one * 1.65f, null, false);
    }

    private static void BuildZone1RelicHut(Transform archParent, Transform chestsParent, GameObject commonChestPrefab, Vector3 worldPos, float yaw)
    {
        var root = CreateChild(archParent, "Zone1_BackGardenRelicHut");
        root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        GameObject solidWall = Load<GameObject>(TeahouseDir + "A01_Solid_Wall.fbx");
        GameObject winWall = Load<GameObject>(TeahouseDir + "A02_Lattice_Window_Wall.fbx");
        GameObject doorFrame = Load<GameObject>(TeahouseDir + "A03_Entrance_Door_Frame.fbx");
        GameObject woodFloor = Load<GameObject>(TeahouseDir + "A14_Wood_Floor_Module.fbx");
        GameObject ceilingPanel = Load<GameObject>(TeahouseDir + "A15_Ceiling_Panel.fbx");
        GameObject roofSlope = Load<GameObject>(TeahouseDir + "A16_Straight_Tiled_Roof_Slope.fbx");
        GameObject roofRidge = Load<GameObject>(TeahouseDir + "A18_Roof_Ridge_Cap.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject steps = Load<GameObject>(TeahouseDir + "A19_Entrance_Steps.fbx");
        GameObject cabinetTall = Load<GameObject>(TeahouseDir + "B10_Tea_Display_Cabinet.fbx");
        GameObject cabinetLow = Load<GameObject>(TeahouseDir + "B11_Low_Storage_Cabinet.fbx");
        GameObject lantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
        GameObject bamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");

        AddLocalBoxCollider(root, "RelicHutFloorCol", Vector3.zero, new Vector3(4.2f, 0.24f, 4.2f), Quaternion.identity);
        for (int ix = 0; ix < 2; ix++)
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(woodFloor, root, $"Floor_{ix}_{iz}", root.TransformPoint(new Vector3(-1f + ix * 2f, 0f, -1f + iz * 2f)), root.rotation, Vector3.one, null, false);

        InstantiateProp(steps, root, "EntranceSteps", root.TransformPoint(new Vector3(0f, 0f, 2.17f)),
            root.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1f, 0.35f, 1f), null, false);
        AddLocalBoxCollider(root, "EntranceStepsRamp", new Vector3(0f, 0.08f, 2.45f), new Vector3(2.0f, 0.24f, 1.0f), Quaternion.Euler(14f, 0f, 0f));

        // Back & Side walls (4m x 4m)
        for (int ix = 0; ix < 2; ix++)
            InstantiateProp(solidWall, root, $"WallBack_{ix}", root.TransformPoint(new Vector3(-1f + ix * 2f, 0.12f, -2f)), root.rotation, Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_Back", new Vector3(0f, 1.62f, -2f), new Vector3(4.2f, 3.0f, 0.28f), Quaternion.identity);

        for (int iz = 0; iz < 2; iz++)
        {
            GameObject sideW = (iz == 1) ? winWall : solidWall;
            InstantiateProp(sideW, root, $"WallLeft_{iz}", root.TransformPoint(new Vector3(-2f, 0.12f, -1f + iz * 2f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
            InstantiateProp(sideW, root, $"WallRight_{iz}", root.TransformPoint(new Vector3(2f, 0.12f, -1f + iz * 2f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one, null, false);
        }
        AddLocalBoxCollider(root, "Col_Left", new Vector3(-2f, 1.62f, 0f), new Vector3(0.28f, 3.0f, 4.2f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_Right", new Vector3(2f, 1.62f, 0f), new Vector3(0.28f, 3.0f, 4.2f), Quaternion.identity);

        // Front wall: open doorway center + 1m solid wing strips each side
        InstantiateProp(solidWall, root, "FrontWing_L", root.TransformPoint(new Vector3(-1.5f, 0.12f, 2f)), root.rotation, new Vector3(0.5f, 1f, 1f), null, false);
        InstantiateProp(doorFrame, root, "DoorFront_Open", root.TransformPoint(new Vector3(0f, 0.12f, 2f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(solidWall, root, "FrontWing_R", root.TransformPoint(new Vector3(1.5f, 0.12f, 2f)), root.rotation, new Vector3(0.5f, 1f, 1f), null, false);
        AddLocalBoxCollider(root, "Col_FrontL", new Vector3(-1.5f, 1.62f, 2f), new Vector3(1.0f, 3.0f, 0.28f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_FrontR", new Vector3(1.5f, 1.62f, 2f), new Vector3(1.0f, 3.0f, 0.28f), Quaternion.identity);

        for (int ix = 0; ix < 2; ix++)
        {
            float px = -1.1f + ix * 2.2f;
            InstantiateProp(roofSlope, root, $"RoofF_{ix}", root.TransformPoint(new Vector3(px, 3.12f, 0f)), root.rotation, new Vector3(1.15f, 1.05f, 1.15f), null, false);
            InstantiateProp(roofSlope, root, $"RoofB_{ix}", root.TransformPoint(new Vector3(px, 3.12f, 0f)), root.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1.15f, 1.05f, 1.15f), null, false);
            InstantiateProp(roofRidge, root, $"Ridge_{ix}", root.TransformPoint(new Vector3(px, 4.52f, 0f)), root.rotation, new Vector3(1.15f, 1f, 1f), null, false);
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(ceilingPanel, root, $"Ceiling_{ix}_{iz}", root.TransformPoint(new Vector3(-1f + ix * 2f, 3.05f, -1f + iz * 2f)), root.rotation, Vector3.one, null, false);
        }
        InstantiateProp(gableWall, root, "Gable_L", root.TransformPoint(new Vector3(-1.98f, 3.02f, 0f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.48f, 0.78f, 1f), null, false);
        InstantiateProp(gableWall, root, "Gable_R", root.TransformPoint(new Vector3( 1.98f, 3.02f, 0f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.48f, 0.78f, 1f), null, false);

        InstantiateProp(cabinetTall, root, "RelicCabinet", root.TransformPoint(new Vector3(-1.25f, 0.12f, -1.35f)), root.rotation * Quaternion.Euler(0f, 15f, 0f), Vector3.one, null, false);
        InstantiateProp(cabinetLow, root, "RelicSideTable", root.TransformPoint(new Vector3(1.15f, 0.12f, 0.85f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one, null, false);
        PlaceLanternWithLight(root, "HutLantern", new Vector3(0f, 2.55f, -0.2f), lantern, 4.2f);
        InstantiateProp(bamboo, root, "HutBamboo_L", root.TransformPoint(new Vector3(-2.8f, 0f, 1.4f)), root.rotation, Vector3.one * 1.45f, null, false);
        InstantiateProp(bamboo, root, "HutBamboo_R", root.TransformPoint(new Vector3(2.8f, 0f, -1.2f)), root.rotation * Quaternion.Euler(0f, 45f, 0f), Vector3.one * 1.5f, null, false);

        // Hidden Chest #1 INSIDE the Walk-In Relic Hut behind Master's House
        Vector3 chestWorld = root.TransformPoint(new Vector3(0.65f, 0.12f, -1.0f));
        SpawnChestAt(commonChestPrefab, chestsParent,
            "Chest_S1_Z1_BackHut", "stage1_v3_chest_z1_backhut", "Rương Am Cổ Sau Núi",
            ChestTier.Common, chestWorld, root.rotation * Quaternion.Euler(0f, -25f, 0f),
            new LootPayload { gold = 900, stoneTier1 = 10, stoneTier2 = 3, herbalPoultice = 2 });
    }

    private static void BuildAbandonedTeahouse(Transform archParent, Transform chestsParent, GameObject commonChestPrefab, Vector3 worldPos, float yaw)
    {
        var root = CreateChild(archParent, "AbandonedTeahouse");
        root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        GameObject solidWall = Load<GameObject>(TeahouseDir + "A01_Solid_Wall.fbx");
        GameObject winWall = Load<GameObject>(TeahouseDir + "A02_Lattice_Window_Wall.fbx");
        GameObject doorFrame = Load<GameObject>(TeahouseDir + "A03_Entrance_Door_Frame.fbx");
        GameObject woodFloor = Load<GameObject>(TeahouseDir + "A14_Wood_Floor_Module.fbx");
        GameObject ceilingPanel = Load<GameObject>(TeahouseDir + "A15_Ceiling_Panel.fbx");
        GameObject roofSlope = Load<GameObject>(TeahouseDir + "A16_Straight_Tiled_Roof_Slope.fbx");
        GameObject roofRidge = Load<GameObject>(TeahouseDir + "A18_Roof_Ridge_Cap.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject steps = Load<GameObject>(TeahouseDir + "A19_Entrance_Steps.fbx");
        GameObject plaque = Load<GameObject>(TeahouseDir + "E01_Teahouse_Horizontal_Plaque.fbx");
        GameObject lantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
        GameObject bamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");
        GameObject teaTable = Load<GameObject>(TeahouseDir + "B01_Square_Tea_Table.fbx");
        GameObject bench = Load<GameObject>(TeahouseDir + "B04_Long_Bench.fbx");
        GameObject screen = Load<GameObject>(TeahouseDir + "B12_Folding_Screen.fbx");

        var floorColGo = new GameObject("TeahouseFloorCollider");
        floorColGo.transform.SetParent(root, false);
        var fc = floorColGo.AddComponent<BoxCollider>();
        fc.size = new Vector3(6.2f, 0.24f, 6.2f);

        for (int ix = -1; ix <= 1; ix++)
            for (int iz = -1; iz <= 1; iz++)
                InstantiateProp(woodFloor, root, $"Floor_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 2f, 0f, iz * 2f)), root.rotation, Vector3.one, null, false);

        InstantiateProp(steps, root, "EntranceSteps", root.TransformPoint(new Vector3(0f, 0f, 3.17f)),
            root.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1f, 0.35f, 1f), null, false);
        AddLocalBoxCollider(root, "EntranceStepsRamp", new Vector3(0f, 0.08f, 3.45f), new Vector3(2.2f, 0.24f, 1.1f), Quaternion.Euler(14f, 0f, 0f));

        for (int ix = -1; ix <= 1; ix++)
            InstantiateProp(solidWall, root, $"WallBack_{ix}", root.TransformPoint(new Vector3(ix * 2f, 0.12f, -3f)), root.rotation, Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_WallBack", new Vector3(0f, 1.62f, -3f), new Vector3(6.2f, 3.0f, 0.30f), Quaternion.identity);

        for (int iz = -1; iz <= 1; iz++)
        {
            GameObject wPiece = (iz == 0) ? winWall : solidWall;
            InstantiateProp(wPiece, root, $"WallLeft_{iz}", root.TransformPoint(new Vector3(-3f, 0.12f, iz * 2f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
            InstantiateProp(wPiece, root, $"WallRight_{iz}", root.TransformPoint(new Vector3(3f, 0.12f, iz * 2f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one, null, false);
        }
        AddLocalBoxCollider(root, "Col_WallLeft", new Vector3(-3f, 1.62f, 0f), new Vector3(0.30f, 3.0f, 6.2f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_WallRight", new Vector3(3f, 1.62f, 0f), new Vector3(0.30f, 3.0f, 6.2f), Quaternion.identity);

        InstantiateProp(winWall, root, "WallFront_L", root.TransformPoint(new Vector3(-2f, 0.12f, 3f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(doorFrame, root, "DoorFront_Open", root.TransformPoint(new Vector3(0f, 0.12f, 3f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(winWall, root, "WallFront_R", root.TransformPoint(new Vector3(2f, 0.12f, 3f)), root.rotation, Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_FrontL", new Vector3(-2f, 1.62f, 3f), new Vector3(2.0f, 3.0f, 0.30f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_FrontR", new Vector3(2f, 1.62f, 3f), new Vector3(2.0f, 3.0f, 0.30f), Quaternion.identity);

        InstantiateProp(plaque, root, "TeahousePlaque", root.TransformPoint(new Vector3(0f, 2.75f, 3.18f)), root.rotation, Vector3.one, null, false);

        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = -1; iz <= 1; iz++)
                InstantiateProp(ceilingPanel, root, $"Ceiling_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 2f, 3.05f, iz * 2f)), root.rotation, Vector3.one, null, false);

            Vector3 roofScale = new Vector3(1.18f, 1.15f, 1.48f);
            InstantiateProp(roofSlope, root, $"RoofFront_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 3.12f, 0f)), root.rotation, roofScale, null, false);
            InstantiateProp(roofSlope, root, $"RoofBack_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 3.12f, 0f)), root.rotation * Quaternion.Euler(0f, 180f, 0f), roofScale, null, false);
            InstantiateProp(roofRidge, root, $"RoofRidge_{ix}", root.TransformPoint(new Vector3(ix * 2.25f, 4.68f, 0f)), root.rotation, new Vector3(1.18f, 1f, 1f), null, false);
        }
        InstantiateProp(gableWall, root, "Gable_L", root.TransformPoint(new Vector3(-2.98f, 3.12f, 0f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.62f, 0.77f, 1f), null, false);
        InstantiateProp(gableWall, root, "Gable_R", root.TransformPoint(new Vector3( 2.98f, 3.12f, 0f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.62f, 0.77f, 1f), null, false);

        InstantiateProp(teaTable, root, "TeaTable", root.TransformPoint(new Vector3(1.55f, 0.12f, -0.55f)), root.rotation * Quaternion.Euler(0f, 12f, 0f), Vector3.one, null, false);
        InstantiateProp(bench, root, "TeaBench", root.TransformPoint(new Vector3(1.55f, 0.12f, 0.75f)), root.rotation * Quaternion.Euler(0f, 8f, 0f), Vector3.one, null, false);
        InstantiateProp(screen, root, "FoldingScreen", root.TransformPoint(new Vector3(-1.2f, 0.12f, -0.85f)), root.rotation * Quaternion.Euler(0f, 22f, 0f), Vector3.one * 1.15f, null, false);

        PlaceLanternWithLight(root, "Lantern_FrontL", new Vector3(-1.35f, 2.35f, 3.35f), lantern, 3.5f);
        PlaceLanternWithLight(root, "Lantern_Inside", new Vector3(0.0f, 2.60f, -0.2f), lantern, 4.5f);

        InstantiateProp(bamboo, root, "Bamboo_OuterL", root.TransformPoint(new Vector3(-3.8f, 0f, 2.2f)), root.rotation, Vector3.one * 1.25f, null, false);
        InstantiateProp(bamboo, root, "Bamboo_OuterR", root.TransformPoint(new Vector3(3.8f, 0f, -1.8f)), root.rotation * Quaternion.Euler(0f, 50f, 0f), Vector3.one * 1.3f, null, false);

        // Chest #2 INSIDE Abandoned Teahouse
        Vector3 chestWorld = root.TransformPoint(new Vector3(-1.9f, 0.12f, -1.95f));
        SpawnChestAt(commonChestPrefab, chestsParent,
            "Chest_S1_Z2_TeahouseInterior", "stage1_v3_chest_teahouse", "Rương Trà Quán Hoang",
            ChestTier.Common, chestWorld, root.rotation * Quaternion.Euler(0f, 30f, 0f),
            new LootPayload { gold = 1100, stoneTier1 = 10, stoneTier2 = 3, herbalPoultice = 2, throwingKunai = 2 });
    }

    private static void BuildAbandonedWuxiaInn(Transform archParent, Transform chestsParent, GameObject rareChestPrefab, MeshCollider terrainCol, Vector3 worldPos, float yaw)
    {
        // Wide stone approach stairs climbing up from (-122, 27) -> (-129, 37) to Inn hilltop
        var approachSteps = CreateChild(archParent, "WuxiaInnApproachStairs");
        GameObject wideStairs = Load<GameObject>(KayKitDungeonDir + "stairs_wide.fbx");
        Vector3 stBase = new Vector3(-123.0f, SampleGroundY(terrainCol, -123.0f, 27.5f), 27.5f);
        Vector3 stTop = new Vector3(-129.0f, SampleGroundY(terrainCol, -129.0f, 36.5f), 36.5f);
        Vector3 stDir = (stTop - stBase).normalized;
        float stYaw = Quaternion.LookRotation(new Vector3(stDir.x, 0f, stDir.z)).eulerAngles.y + 180f;
        InstantiateProp(wideStairs, approachSteps, "HillStairs_01", Vector3.Lerp(stBase, stTop, 0.40f) - Vector3.up * 0.35f,
            Quaternion.Euler(0f, stYaw, 0f), new Vector3(1.1f, 0.78f, 1.2f), null, false);

        var root = CreateChild(archParent, "AbandonedWuxiaInn");
        root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        GameObject wall = Load<GameObject>(WuxiaInnDir + "Wall.fbx");
        GameObject winBay = Load<GameObject>(WuxiaInnDir + "WindowBay.fbx");
        GameObject streetPortal = Load<GameObject>(WuxiaInnDir + "StreetPortal.fbx");
        GameObject plankFloor = Load<GameObject>(WuxiaInnDir + "PlankFloor.fbx");
        GameObject porch = Load<GameObject>(WuxiaInnDir + "Porch.fbx");
        GameObject stairFlight = Load<GameObject>(WuxiaInnDir + "StairFlight.fbx");
        GameObject balustrade = Load<GameObject>(WuxiaInnDir + "Balustrade.fbx");
        GameObject tileSlope = Load<GameObject>(WuxiaInnDir + "TileSlope.fbx");
        GameObject ridge = Load<GameObject>(WuxiaInnDir + "Ridge.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject innPlaque = Load<GameObject>(WuxiaInnDir + "InnPlaque.fbx");
        GameObject banner = Load<GameObject>(WuxiaInnDir + "TavernBanner.fbx");
        GameObject lantern = Load<GameObject>(WuxiaInnDir + "Lantern.fbx");
        GameObject stoneWell = Load<GameObject>(WuxiaInnDir + "StoneWell.fbx");
        GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
        GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
        GameObject diningTable = Load<GameObject>(WuxiaInnDir + "DiningTable.fbx");
        GameObject longBench = Load<GameObject>(WuxiaInnDir + "LongBench.fbx");
        GameObject bamboo = Load<GameObject>(WuxiaInnDir + "Bamboo.fbx");

        AddLocalBoxCollider(root, "InnGroundFloorCol", new Vector3(0f, -0.11f, 0.4f), new Vector3(9.6f, 0.32f, 9.6f), Quaternion.identity);
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = -1; iz <= 1; iz++)
                InstantiateProp(plankFloor, root, $"GroundPlank_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 3f, 0.05f, iz * 2.5f)), root.rotation, Vector3.one, null, false);
            InstantiateProp(porch, root, $"FrontPorch_{ix}", root.TransformPoint(new Vector3(ix * 3f, 0.05f, 4.55f)), root.rotation, Vector3.one, null, false);
        }

        for (int ix = -1; ix <= 1; ix++)
            InstantiateProp(wall, root, $"G_WallBack_{ix}", root.TransformPoint(new Vector3(ix * 3f, 0.05f, -3.75f)), root.rotation, Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_GBack", new Vector3(0f, 1.71f, -3.75f), new Vector3(9.2f, 3.32f, 0.28f), Quaternion.identity);

        for (int iz = -1; iz <= 1; iz++)
        {
            GameObject sidePiece = (iz == 0) ? winBay : wall;
            Vector3 sideScale = new Vector3(0.84f, 1f, 1f);
            InstantiateProp(sidePiece, root, $"G_WallL_{iz}", root.TransformPoint(new Vector3(-4.5f, 0.05f, iz * 2.5f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), sideScale, null, false);
            InstantiateProp(sidePiece, root, $"G_WallR_{iz}", root.TransformPoint(new Vector3(4.5f, 0.05f, iz * 2.5f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), sideScale, null, false);
        }
        AddLocalBoxCollider(root, "Col_GLeft", new Vector3(-4.5f, 1.71f, 0f), new Vector3(0.28f, 3.32f, 7.6f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_GRight", new Vector3(4.5f, 1.71f, 0f), new Vector3(0.28f, 3.32f, 7.6f), Quaternion.identity);

        InstantiateProp(winBay, root, "G_FrontL", root.TransformPoint(new Vector3(-3f, 0.05f, 3.75f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(streetPortal, root, "G_FrontDoor_Open", root.TransformPoint(new Vector3(0f, 0.05f, 3.75f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(winBay, root, "G_FrontR", root.TransformPoint(new Vector3(3f, 0.05f, 3.75f)), root.rotation, Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_GFrontL", new Vector3(-3f, 1.71f, 3.75f), new Vector3(3.0f, 3.32f, 0.28f), Quaternion.identity);
        AddLocalBoxCollider(root, "Col_GFrontR", new Vector3(3f, 1.71f, 3.75f), new Vector3(3.0f, 3.32f, 0.28f), Quaternion.identity);

        InstantiateProp(innPlaque, root, "InnPlaque", root.TransformPoint(new Vector3(0f, 3.1f, 3.95f)), root.rotation, Vector3.one * 1.15f, null, false);
        InstantiateProp(banner, root, "TavernBanner", root.TransformPoint(new Vector3(2.2f, 0.05f, 5.2f)), root.rotation, Vector3.one, null, false);

        // Climbable interior StairFlight to 2nd Floor Loft
        InstantiateProp(stairFlight, root, "InnStairFlight", root.TransformPoint(new Vector3(3.85f, 0.05f, -1.9f)),
            root.rotation, new Vector3(1.25f, 1.0f, 1.15f), null, false);
        BuildLocalRampCollider(root, "InnStairSmoothRamp",
            new Vector3(3.95f, 0.05f, -1.9f), new Vector3(0.05f, 2.73f, -1.9f), 1.6f, 0.35f);

        AddLocalBoxCollider(root, "SecondFloorDeckCol", new Vector3(-2.05f, 2.57f, 0f), new Vector3(4.9f, 0.32f, 7.5f), Quaternion.identity);
        for (int iz = -1; iz <= 1; iz++)
        {
            InstantiateProp(plankFloor, root, $"Floor2_L_{iz}", root.TransformPoint(new Vector3(-3.0f, 2.73f, iz * 2.5f)), root.rotation, Vector3.one, null, false);
            InstantiateProp(plankFloor, root, $"Floor2_M_{iz}", root.TransformPoint(new Vector3(-0.7f, 2.73f, iz * 2.5f)), root.rotation, new Vector3(0.65f, 1f, 1f), null, false);
        }

        InstantiateProp(balustrade, root, "LoftRail_1", root.TransformPoint(new Vector3(0.25f, 2.73f, 0.3f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
        InstantiateProp(balustrade, root, "LoftRail_2", root.TransformPoint(new Vector3(0.25f, 2.73f, 2.3f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one, null, false);
        AddLocalBoxCollider(root, "Col_LoftRail", new Vector3(0.25f, 3.25f, 1.3f), new Vector3(0.16f, 1.05f, 4.0f), Quaternion.identity);

        for (int ix = -1; ix <= 1; ix++)
        {
            InstantiateProp(wall, root, $"U_WallBack_{ix}", root.TransformPoint(new Vector3(ix * 3f, 2.73f, -3.75f)), root.rotation, Vector3.one, null, false);
            InstantiateProp(winBay, root, $"U_WallFront_{ix}", root.TransformPoint(new Vector3(ix * 3f, 2.73f, 3.75f)), root.rotation, Vector3.one, null, false);
        }
        for (int iz = -1; iz <= 1; iz++)
        {
            InstantiateProp(winBay, root, $"U_WallL_{iz}", root.TransformPoint(new Vector3(-4.5f, 2.73f, iz * 2.5f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.84f, 1f, 1f), null, false);
            InstantiateProp(winBay, root, $"U_WallR_{iz}", root.TransformPoint(new Vector3(4.5f, 2.73f, iz * 2.5f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.84f, 1f, 1f), null, false);
        }

        for (int ix = -1; ix <= 1; ix++)
        {
            Vector3 roofScale = new Vector3(1.16f, 1f, 1f);
            InstantiateProp(tileSlope, root, $"InnRoofFront_{ix}", root.TransformPoint(new Vector3(ix * 3.2f, 6.05f, 5.15f)), root.rotation, roofScale, null, false);
            InstantiateProp(tileSlope, root, $"InnRoofBack_{ix}", root.TransformPoint(new Vector3(ix * 3.2f, 6.05f, -5.15f)), root.rotation * Quaternion.Euler(0f, 180f, 0f), roofScale, null, false);
            InstantiateProp(ridge, root, $"InnRidge_{ix}", root.TransformPoint(new Vector3(ix * 3.2f, 8.28f, 0f)), root.rotation, roofScale, null, false);
        }
        InstantiateProp(gableWall, root, "InnGable_L", root.TransformPoint(new Vector3(-4.48f, 6.05f, 0f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.77f, 1.09f, 1f), null, false);
        InstantiateProp(gableWall, root, "InnGable_R", root.TransformPoint(new Vector3( 4.48f, 6.05f, 0f)), root.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.77f, 1.09f, 1f), null, false);

        InstantiateProp(stoneWell, root, "InnYardWell", root.TransformPoint(new Vector3(-6.4f, 0f, 4.2f)), root.rotation, Vector3.one, null, true);
        InstantiateProp(woodpile, root, "InnWoodpile", root.TransformPoint(new Vector3(5.6f, 0f, 1.5f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(wineUrn, root, "InnWineUrn_1", root.TransformPoint(new Vector3(3.4f, 0.05f, 2.4f)), root.rotation, Vector3.one * 1.2f, null, false);
        InstantiateProp(diningTable, root, "InnGroundTable", root.TransformPoint(new Vector3(-2.4f, 0.05f, 1.2f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(longBench, root, "InnGroundBench", root.TransformPoint(new Vector3(-2.4f, 0.05f, 2.1f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(bamboo, root, "InnBamboo_L", root.TransformPoint(new Vector3(-5.6f, 0f, -1.5f)), root.rotation, Vector3.one * 1.35f, null, false);

        PlaceLanternWithLight(root, "InnLantern_DoorL", new Vector3(-1.45f, 2.45f, 4.15f), lantern, 4.0f);
        PlaceLanternWithLight(root, "InnLantern_DoorR", new Vector3(1.45f, 2.45f, 4.15f), lantern, 4.0f);
        PlaceLanternWithLight(root, "InnLantern_Upstairs", new Vector3(-2.2f, 5.2f, 0.5f), lantern, 4.5f);

        // Chest #4 UPSTAIRS on 2nd-floor loft
        Vector3 upstairsChestPos = root.TransformPoint(new Vector3(-2.8f, 2.73f, 1.2f));
        SpawnChestAt(rareChestPrefab, chestsParent,
            "Chest_S1_Z3_WuxiaInnUpperFloor", "stage1_v3_chest_wuxia_inn_2f", "Rương Lầu Thượng Khách Điếm",
            ChestTier.Rare, upstairsChestPos, root.rotation * Quaternion.Euler(0f, 90f, 0f),
            new LootPayload { gold = 2600, stoneTier1 = 14, stoneTier2 = 8, stoneTier3 = 4, ironSkinTonic = 2, herbalPoultice = 1, unlockAccessoryId = "tiger_beads" });
    }

    private static void BuildEastCliffWatchtower(Transform archParent, Transform chestsParent, GameObject commonChestPrefab, MeshCollider terrainCol, Vector3 worldPos, float yaw)
    {
        GameObject scaffoldStairs = Load<GameObject>(KayKitDungeonDir + "scaffold_stairs.fbx");
        GameObject cratePlatform = Load<GameObject>(KayKitDungeonDir + "cratePlatform_large.fbx");
        GameObject barrel = Load<GameObject>(KayKitDungeonDir + "barrel.fbx");
        GameObject crate = Load<GameObject>(KayKitDungeonDir + "crate.fbx");
        GameObject plankFloor = Load<GameObject>(WuxiaInnDir + "PlankFloor.fbx");
        GameObject timberPost = Load<GameObject>(WuxiaInnDir + "TimberPost.fbx");
        GameObject balustrade = Load<GameObject>(WuxiaInnDir + "Balustrade.fbx");
        GameObject lantern = Load<GameObject>(WuxiaInnDir + "Lantern.fbx");

        var root = CreateChild(archParent, "EastCliffWatchtower");
        root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        AddLocalBoxCollider(root, "WatchtowerGroundCol", new Vector3(0f, -0.11f, 0f), new Vector3(6.2f, 0.32f, 5.2f), Quaternion.identity);
        for (int ix = -1; ix <= 0; ix++)
            for (int iz = -1; iz <= 0; iz++)
                InstantiateProp(plankFloor, root, $"WT_Ground_{ix}_{iz}", root.TransformPoint(new Vector3(ix * 3f + 1.5f, 0.05f, iz * 2.5f + 1.25f)), root.rotation, Vector3.one, null, false);

        AddLocalBoxCollider(root, "WatchtowerUpperDeckCol", new Vector3(-0.2f, 2.00f, 0.0f), new Vector3(4.8f, 0.30f, 4.8f), Quaternion.identity);
        for (int ix = 0; ix < 2; ix++)
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(plankFloor, root, $"WT_Upper_{ix}_{iz}", root.TransformPoint(new Vector3(-1.35f + ix * 2.3f, 2.15f, -1.2f + iz * 2.4f)),
                    root.rotation, new Vector3(0.8f, 1f, 0.96f), null, false);

        Vector3[] posts = { new Vector3(-2.4f, 0.05f, -2.2f), new Vector3(2.0f, 0.05f, -2.2f), new Vector3(-2.4f, 0.05f, 2.2f), new Vector3(2.0f, 0.05f, 2.2f) };
        for (int i = 0; i < posts.Length; i++)
            InstantiateProp(timberPost, root, $"WT_Post_{i}", root.TransformPoint(posts[i]), root.rotation, new Vector3(1f, 0.72f, 1f), null, false);

        InstantiateProp(balustrade, root, "WT_Rail_Front", root.TransformPoint(new Vector3(-0.2f, 2.15f, 2.3f)), root.rotation, new Vector3(2.2f, 1f, 1f), null, false);
        InstantiateProp(balustrade, root, "WT_Rail_Back", root.TransformPoint(new Vector3(-0.2f, 2.15f, -2.3f)), root.rotation, new Vector3(2.2f, 1f, 1f), null, false);
        InstantiateProp(balustrade, root, "WT_Rail_West", root.TransformPoint(new Vector3(-2.5f, 2.15f, 0f)), root.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(2.2f, 1f, 1f), null, false);

        InstantiateProp(scaffoldStairs, root, "WatchtowerStairs", root.TransformPoint(new Vector3(3.15f, 0.05f, 1.5f)),
            root.rotation, new Vector3(1.0f, 1.02f, 1.35f), null, false);
        BuildLocalRampCollider(root, "WatchtowerStairRamp", new Vector3(3.15f, 0.05f, 3.0f), new Vector3(3.15f, 2.15f, 0.0f), 1.9f, 0.3f);

        InstantiateProp(cratePlatform, root, "WT_CratePlat", root.TransformPoint(new Vector3(-3.6f, 0f, -2.8f)), root.rotation, Vector3.one, null, true);
        InstantiateProp(barrel, root, "WT_Barrel", root.TransformPoint(new Vector3(-1.8f, 2.15f, 1.6f)), root.rotation, Vector3.one, null, false);
        InstantiateProp(crate, root, "WT_Crate", root.TransformPoint(new Vector3(1.2f, 2.15f, 1.6f)), root.rotation, Vector3.one, null, false);
        PlaceLanternWithLight(root, "WT_Lantern", new Vector3(-2.2f, 3.05f, 2.1f), lantern, 3.8f);

        // Chest #6 ON ELEVATED WATCHTOWER DECK
        Vector3 chestPos = root.TransformPoint(new Vector3(-0.8f, 2.15f, -1.0f));
        SpawnChestAt(commonChestPrefab, chestsParent,
            "Chest_S1_Z5_WatchtowerDeck", "stage1_v3_chest_watchtower", "Rương Lầu Canh Rừng Thông",
            ChestTier.Common, chestPos, root.rotation * Quaternion.Euler(0f, 180f, 0f),
            new LootPayload { gold = 1800, stoneTier1 = 14, stoneTier2 = 6, stoneTier3 = 3, focusTea = 2, throwingKunai = 2, unlockAccessoryId = "thunder_ring" });
    }

    private static void BuildMoonGateRuinedTemple(Transform archParent, Transform chestsParent, GameObject rareChestPrefab, Vector3 centerPos, MaterialBank mats)
    {
        var root = CreateChild(archParent, "Zone4_MoonGateRuinedTemple");
        root.position = centerPos;

        GameObject moonGate = Load<GameObject>(TeahouseDir + "A05_Moon_Gate_Partition.fbx");
        GameObject wallBroken = Load<GameObject>(KayKitDungeonDir + "wall_broken.fbx");
        GameObject pillarBroken = Load<GameObject>(KayKitDungeonDir + "pillar_broken.fbx");
        GameObject weaponRack = Load<GameObject>(KayKitDungeonDir + "weaponRack.fbx");
        GameObject barrel = Load<GameObject>(KayKitDungeonDir + "barrel.fbx");
        GameObject timberCol = Load<GameObject>(TeahouseDir + "A07_Timber_Column.fbx");
        GameObject brickFloor = Load<GameObject>(TeahouseDir + "A13_Brick_Floor_Module.fbx");
        GameObject ceilingPanel = Load<GameObject>(TeahouseDir + "A15_Ceiling_Panel.fbx");
        GameObject roofSlope = Load<GameObject>(TeahouseDir + "A16_Straight_Tiled_Roof_Slope.fbx");
        GameObject roofRidge = Load<GameObject>(TeahouseDir + "A18_Roof_Ridge_Cap.fbx");
        GameObject gableWall = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
        GameObject lantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
        GameObject bamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");

        // Circular Moon Gate rotated +45f so arch faces SW-to-NE trail directly
        Vector3 gatePos = centerPos + new Vector3(-6.5f, 0f, -6.5f);
        Quaternion gateRot = Quaternion.Euler(0f, 45f, 0f);
        InstantiateProp(moonGate, root, "TempleMoonGate", gatePos, gateRot, Vector3.one * 1.45f, null, false);

        InstantiateProp(wallBroken, root, "RuinedWall_S", centerPos + new Vector3(-2.2f, 0f, -8.8f), Quaternion.Euler(0f, 12f, 0f), Vector3.one, null, true);
        InstantiateProp(wallBroken, root, "RuinedWall_W", centerPos + new Vector3(-8.8f, 0f, -2.2f), Quaternion.Euler(0f, 82f, 0f), Vector3.one, null, true);
        InstantiateProp(pillarBroken, root, "RuinedPillar_NW", centerPos + new Vector3(-7.5f, 0f, 7.0f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.15f, null, true);
        InstantiateProp(pillarBroken, root, "RuinedPillar_SE", centerPos + new Vector3(7.0f, 0f, -7.0f), Quaternion.Euler(0f, -30f, 0f), Vector3.one * 1.15f, null, true);

        InstantiateProp(weaponRack, root, "TempleWeaponRack", centerPos + new Vector3(-7.0f, 0f, 3.2f), Quaternion.Euler(0f, 80f, 0f), Vector3.one * 1.35f, null, false);
        InstantiateProp(barrel, root, "TempleBarrel", centerPos + new Vector3(6.0f, 0f, -5.0f), Quaternion.identity, Vector3.one * 1.2f, null, false);
        InstantiateProp(bamboo, root, "TempleBamboo_1", centerPos + new Vector3(-9.2f, 0f, -4.2f), Quaternion.identity, Vector3.one * 1.3f, null, false);
        InstantiateProp(bamboo, root, "TempleBamboo_2", centerPos + new Vector3(8.8f, 0f, 2.2f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 1.35f, null, false);

        var pavilion = CreateChild(root, "AbandonedShrinePavilion");
        Vector3 pavCenter = centerPos + new Vector3(5.0f, 0f, 5.5f);
        pavilion.SetPositionAndRotation(pavCenter, Quaternion.Euler(0f, -135f, 0f));

        AddLocalBoxCollider(pavilion, "PavilionFloorCol", Vector3.zero, new Vector3(4.2f, 0.24f, 4.2f), Quaternion.identity);
        for (int ix = 0; ix < 2; ix++)
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(brickFloor, pavilion, $"PavFloor_{ix}_{iz}", pavilion.TransformPoint(new Vector3(-1f + ix * 2f, 0f, -1f + iz * 2f)), pavilion.rotation, Vector3.one, null, false);

        Vector3[] cols = { new Vector3(-1.85f, 0.12f, -1.85f), new Vector3(1.85f, 0.12f, -1.85f), new Vector3(-1.85f, 0.12f, 1.85f), new Vector3(1.85f, 0.12f, 1.85f) };
        for (int i = 0; i < cols.Length; i++)
            InstantiateProp(timberCol, pavilion, $"PavCol_{i}", pavilion.TransformPoint(cols[i]), pavilion.rotation, Vector3.one, null, true);

        for (int ix = 0; ix < 2; ix++)
        {
            float px = -1.1f + ix * 2.2f;
            InstantiateProp(roofSlope, pavilion, $"PavRoofF_{ix}", pavilion.TransformPoint(new Vector3(px, 3.1f, 0f)), pavilion.rotation, new Vector3(1.15f, 1.05f, 1.05f), null, false);
            InstantiateProp(roofSlope, pavilion, $"PavRoofB_{ix}", pavilion.TransformPoint(new Vector3(px, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, 180f, 0f), new Vector3(1.15f, 1.05f, 1.05f), null, false);
            InstantiateProp(roofRidge, pavilion, $"PavRidge_{ix}", pavilion.TransformPoint(new Vector3(px, 4.52f, 0f)), pavilion.rotation, new Vector3(1.15f, 1f, 1f), null, false);
            for (int iz = 0; iz < 2; iz++)
                InstantiateProp(ceilingPanel, pavilion, $"PavCeiling_{ix}_{iz}", pavilion.TransformPoint(new Vector3(-1f + ix * 2f, 3.02f, -1f + iz * 2f)), pavilion.rotation, Vector3.one, null, false);
        }
        InstantiateProp(gableWall, pavilion, "PavGable_L", pavilion.TransformPoint(new Vector3(-1.95f, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.41f, 0.71f, 1f), null, false);
        InstantiateProp(gableWall, pavilion, "PavGable_R", pavilion.TransformPoint(new Vector3( 1.95f, 3.1f, 0f)), pavilion.rotation * Quaternion.Euler(0f, -90f, 0f), new Vector3(0.41f, 0.71f, 1f), null, false);
        PlaceLanternWithLight(pavilion, "PavLantern", new Vector3(0f, 2.7f, 0f), lantern, 4.2f);

        // Chest #7 INSIDE Moon Gate Shrine Pavilion
        Vector3 chestPos = pavilion.TransformPoint(new Vector3(0f, 0.12f, -0.5f));
        SpawnChestAt(rareChestPrefab, chestsParent,
            "Chest_S1_Z4_MoonGateShrine", "stage1_v3_chest_moongate_shrine", "Rương Cổ Tự Nguyệt Môn",
            ChestTier.Rare, chestPos, pavilion.rotation,
            new LootPayload { gold = 3000, stoneTier1 = 16, stoneTier2 = 10, stoneTier3 = 6, ironSkinTonic = 2, herbalPoultice = 2, unlockAccessoryId = "iron_gourd" });
    }

    // -------------------------------------------------------------------------
    // 04_FoliageAndTrees (Walkable Basin Forests, Ridge Silhouette Pines & Bamboo Sanctuary)
    // -------------------------------------------------------------------------

    private static void BuildFoliageAndTrees(Transform parent, MeshCollider terrainCol, MaterialBank mats)
    {
        GameObject lpwTreeA = Load<GameObject>(LPWPrefabDir + "LPW_Tree_A1_6.5m_01.prefab");
        GameObject lpwTreeB1 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_B1_9m_01.prefab");
        GameObject lpwTreeB2 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_B1_9m_02.prefab");
        GameObject lpwTreeC1 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_C1_9m_01.prefab");
        GameObject lpwTreeC2 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_C1_11m_01.prefab");
        GameObject lpwGrassA1 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_A1_40cm_01.prefab");
        GameObject lpwGrassA2 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_A1_50cm_01.prefab");
        GameObject lpwGrassB1 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_B1_40cm_01.prefab");
        GameObject lpwFlower = Load<GameObject>(LPWPrefabDir + "LPW_Flower_A1_H70cm_01.prefab");

        GameObject snpTree1 = Load<GameObject>(SNPPrefabDir + "Tree_01.prefab");
        GameObject snpTree2 = Load<GameObject>(SNPPrefabDir + "Tree_02.prefab");
        GameObject snpTree3 = Load<GameObject>(SNPPrefabDir + "Tree_03.prefab");
        GameObject snpTree4 = Load<GameObject>(SNPPrefabDir + "Tree_04.prefab");
        GameObject snpTree5 = Load<GameObject>(SNPPrefabDir + "Tree_05.prefab");
        GameObject snpBush1 = Load<GameObject>(SNPPrefabDir + "Bush_01.prefab");
        GameObject snpBush2 = Load<GameObject>(SNPPrefabDir + "Bush_02.prefab");
        GameObject snpBush3 = Load<GameObject>(SNPPrefabDir + "Bush_03.prefab");
        GameObject snpGrass1 = Load<GameObject>(SNPPrefabDir + "Grass_01.prefab");
        GameObject snpGrass2 = Load<GameObject>(SNPPrefabDir + "Grass_02.prefab");
        GameObject snpFlower1 = Load<GameObject>(SNPPrefabDir + "Flowers_01.prefab");
        GameObject snpFlower2 = Load<GameObject>(SNPPrefabDir + "Flowers_02.prefab");
        GameObject snpMushroom1 = Load<GameObject>(SNPPrefabDir + "Mushroom_01.prefab");
        GameObject snpMushroom2 = Load<GameObject>(SNPPrefabDir + "Mushroom_02.prefab");
        GameObject snpStump = Load<GameObject>(SNPPrefabDir + "Stump_01.prefab");
        GameObject snpBranch = Load<GameObject>(SNPPrefabDir + "Branch_01.prefab");
        GameObject thBamboo = Load<GameObject>(TeahouseDir + "E17_Bamboo_Cluster.fbx");

        Transform treesRoot = CreateChild(parent, "Trees");
        Transform bushesRoot = CreateChild(parent, "BushesBambooAndStumps");
        Transform grassRoot = CreateChild(parent, "GrassAndDetails");

        var rng = new System.Random(6042);

        bool IsClearInBasin(float x, float z, float trailClear = 5.0f)
        {
            Vector2 pt = new Vector2(x, z);
            if (EvaluateCarveField(pt, out _) < 0.90f) return false;
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 240f) && hit.normal.y < 0.88f) return false;

            // Keep building pads, gates & hidden chest nooks clear
            for (int i = 0; i < Plateaus.Length; i++)
            {
                if (Vector2.Distance(pt, Plateaus[i].Center) < Plateaus[i].FlatRadius) return false;
            }
            for (int i = 0; i < TrailSegments.Length; i++)
            {
                if (DistancePointToSegment(pt, TrailSegments[i].a, TrailSegments[i].b, out _) < trailClear) return false;
            }
            // Keep creek channels clear
            float dC1 = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-174f, -74f), new Vector2(-152f, -34f), out _),
                DistancePointToSegment(pt, new Vector2(-152f, -34f), new Vector2(-128f, -34f), out _));
            if (dC1 < 9.5f) return false;
            if (DistancePointToSegment(pt, new Vector2(96f, -48f), new Vector2(128f, -76f), out _) < 9.0f) return false;
            if (x >= -36f && x <= 36f && Mathf.Abs(z - 44f) < 10.5f) return false;

            return true;
        }

        // 1. ~880 trees strictly inside the 6 playable mountain basins
        GameObject[] pineChoices = { lpwTreeA, lpwTreeB1, lpwTreeB2 };
        GameObject[] snpChoices = { snpTree1, snpTree2, snpTree3, snpTree4, snpTree5 };
        var placedTreePositions = new List<Vector2>();

        int attempts = 0;
        while (placedTreePositions.Count < 880 && attempts < 14000)
        {
            attempts++;
            float x = ((float)rng.NextDouble() * 2f - 1f) * 185f;
            float z = ((float)rng.NextDouble() * 2f - 1f) * 195f;
            if (!IsClearInBasin(x, z, 4.6f)) continue;

            Vector2 cand = new Vector2(x, z);
            bool tooClose = false;
            for (int j = 0; j < placedTreePositions.Count; j++)
            {
                if (Vector2.SqrMagnitude(cand - placedTreePositions[j]) < 9.0f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            float y = SampleGroundY(terrainCol, x, z);

            placedTreePositions.Add(cand);
            Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            float scale = 0.92f + (float)rng.NextDouble() * 0.42f;

            bool isCypressZone = (x > 80f && z > -20f) || (Mathf.Abs(x) < 42f && z > 25f && z < 105f);
            GameObject prefab;
            Material mat;
            if (isCypressZone && (attempts % 3 != 0))
            {
                prefab = (attempts % 2 == 0) ? lpwTreeC2 : lpwTreeC1;
                mat = mats.LpwTreeWind;
            }
            else if (attempts % 3 == 0)
            {
                prefab = snpChoices[attempts % snpChoices.Length];
                mat = mats.SnpTreeWind;
            }
            else
            {
                prefab = pineChoices[attempts % pineChoices.Length];
                mat = mats.LpwTreeWind;
            }

            var inst = InstantiateProp(prefab, treesRoot, prefab.name, new Vector3(x, y, z), rot, Vector3.one * scale, mat, false);
            var col = inst.AddComponent<CapsuleCollider>();
            col.radius = 0.36f;
            col.height = 3.6f;
            col.center = new Vector3(0f, 1.8f, 0f);
        }

        // 2. ~130 Bamboo clusters (50 dense in Zone 4 Bamboo Sanctuary + 80 across the other zones)
        int bambooSpawned = 0;
        for (int i = 0; i < 1200 && bambooSpawned < 130; i++)
        {
            bool targetZone4 = bambooSpawned < 50;
            float x = targetZone4 ? ((float)rng.NextDouble() * 2f - 1f) * 44f : ((float)rng.NextDouble() * 2f - 1f) * 180f;
            float z = targetZone4 ? (24f + (float)rng.NextDouble() * 68f) : ((float)rng.NextDouble() * 2f - 1f) * 185f;
            if (!IsClearInBasin(x, z, 4.2f)) continue;
            float y = SampleGroundY(terrainCol, x, z);
            InstantiateProp(thBamboo, bushesRoot, $"WildBamboo_{bambooSpawned:000}", new Vector3(x, y, z),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                Vector3.one * (1.15f + (float)rng.NextDouble() * 0.55f), null, false);
            bambooSpawned++;
        }

        // 3. Dedicated Zone 1 Dense Forest & Tall Bamboo Veil (Phantom Blade Zero forest enclosure)
        GameObject wxBamboo = Load<GameObject>(WuxiaInnDir + "Bamboo.fbx");
        bool IsClearInZone1Veil(float x, float z, float minTrailDist)
        {
            Vector2 pt = new Vector2(x, z);
            if (EvaluateCarveField(pt, out _) < 0.90f) return false;
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 240f) && hit.normal.y < 0.88f) return false;
            if (Vector2.Distance(pt, new Vector2(0f, -162f)) < 5.5f) return false;      // Player Spawn
            if (Vector2.Distance(pt, new Vector2(-8.9f, -153.1f)) < 3.5f) return false;  // SuFu NPC
            if (DistancePointToSegment(pt, new Vector2(0f, -162f), new Vector2(-8.9f, -153.1f), out _) < 4.0f) return false; // Clear Spawn->SuFu view
            if (Vector2.Distance(pt, new Vector2(-12f, -150f)) < 7.8f) return false;     // Master's Hermitage & courtyard
            if (Vector2.Distance(pt, new Vector2(-30f, -172f)) < 5.2f) return false;     // Relic Hut
            if (Vector2.Distance(pt, new Vector2(54f, -114f)) < 5.5f) return false;      // Guard Pavilion
            if (Vector2.Distance(pt, new Vector2(18f, -112f)) < 6.5f) return false;      // Z1 Camp 1
            if (Vector2.Distance(pt, new Vector2(40f, -106f)) < 6.5f) return false;      // Z1 Camp 3
            if (Vector2.Distance(pt, new Vector2(64f, -102f)) < 6.5f) return false;      // Z1 Camp 2
            for (int i = 0; i < TrailSegments.Length; i++)
            {
                if (DistancePointToSegment(pt, TrailSegments[i].a, TrailSegments[i].b, out _) < minTrailDist) return false;
            }
            return true;
        }

        int z1ExtraTrees = 0;
        for (int i = 0; i < 4200 && z1ExtraTrees < 190; i++)
        {
            float x = -44f + (float)rng.NextDouble() * 136f;
            float z = -188f + (float)rng.NextDouble() * 116f;
            if (!IsClearInZone1Veil(x, z, 3.1f)) continue;

            Vector2 cand = new Vector2(x, z);
            bool tooClose = false;
            for (int j = 0; j < placedTreePositions.Count; j++)
            {
                if (Vector2.SqrMagnitude(cand - placedTreePositions[j]) < 4.6f) { tooClose = true; break; } // >= 2.15m
            }
            if (tooClose) continue;

            placedTreePositions.Add(cand);
            float y = SampleGroundY(terrainCol, x, z);
            bool useBroad = (i % 3 == 0);
            GameObject prefab = useBroad ? snpChoices[i % snpChoices.Length] : pineChoices[i % pineChoices.Length];
            Material mat = useBroad ? mats.SnpTreeWind : mats.LpwTreeWind;
            var inst = InstantiateProp(prefab, treesRoot, $"Z1Veil_{prefab.name}", new Vector3(x, y, z),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                Vector3.one * (0.95f + (float)rng.NextDouble() * 0.45f), mat, false);
            var col = inst.AddComponent<CapsuleCollider>();
            col.radius = 0.36f;
            col.height = 3.6f;
            col.center = new Vector3(0f, 1.8f, 0f);
            z1ExtraTrees++;
        }

        int z1Bamboo = 0;
        for (int i = 0; i < 2400 && z1Bamboo < 110; i++)
        {
            float x = -42f + (float)rng.NextDouble() * 128f;
            float z = -186f + (float)rng.NextDouble() * 110f;
            if (!IsClearInZone1Veil(x, z, 2.4f)) continue;

            Vector2 pt = new Vector2(x, z);
            float minTrail = 999f;
            for (int t = 0; t < TrailSegments.Length; t++)
            {
                float d = DistancePointToSegment(pt, TrailSegments[t].a, TrailSegments[t].b, out _);
                if (d < minTrail) minTrail = d;
            }
            if (minTrail > 8.2f) continue; // Hugging trail edges closely like Phantom Blade Zero bamboo forest

            float y = SampleGroundY(terrainCol, x, z);
            float xzS = 1.35f + (float)rng.NextDouble() * 0.55f;
            float yS = 1.85f + (float)rng.NextDouble() * 0.90f;
            GameObject bPrefab = (i % 2 == 0) ? wxBamboo : thBamboo;
            InstantiateProp(bPrefab, bushesRoot, $"Z1BambooVeil_{z1Bamboo:000}", new Vector3(x, y, z),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), new Vector3(xzS, yS, xzS), null, false);
            z1Bamboo++;
        }

        // 4. ~335 Bushes (including ~95 extra Zone 1 trailside bushes) & hidden alcove mushroom/stump clues
        GameObject[] bushChoices = { snpBush1, snpBush2, snpBush3 };
        int bushCount = 0;
        for (int i = 0; i < 1200 && bushCount < 240; i++)
        {
            float x = ((float)rng.NextDouble() * 2f - 1f) * 182f;
            float z = ((float)rng.NextDouble() * 2f - 1f) * 190f;
            if (!IsClearInBasin(x, z, 4.2f)) continue;
            float y = SampleGroundY(terrainCol, x, z);
            InstantiateProp(bushChoices[bushCount % bushChoices.Length], bushesRoot, $"Bush_{bushCount:000}", new Vector3(x, y, z),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                Vector3.one * (1.05f + (float)rng.NextDouble() * 0.45f), mats.SnpFoliageWind, false);
            bushCount++;
        }
        int z1Bushes = 0;
        for (int i = 0; i < 1200 && z1Bushes < 95; i++)
        {
            float x = -40f + (float)rng.NextDouble() * 124f;
            float z = -184f + (float)rng.NextDouble() * 108f;
            if (!IsClearInZone1Veil(x, z, 2.2f)) continue;
            float y = SampleGroundY(terrainCol, x, z);
            InstantiateProp(bushChoices[z1Bushes % bushChoices.Length], bushesRoot, $"Z1Bush_{z1Bushes:00}", new Vector3(x, y, z),
                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                Vector3.one * (1.15f + (float)rng.NextDouble() * 0.50f), mats.SnpFoliageWind, false);
            z1Bushes++;
        }

        Vector2[] outdoorClues = { new Vector2(-26.5f, -168f), new Vector2(-165f, -72f), new Vector2(-167f, 76f), new Vector2(-36f, 172f) };
        for (int i = 0; i < outdoorClues.Length; i++)
        {
            Vector2 c = outdoorClues[i];
            InstantiateProp(i % 2 == 0 ? snpMushroom1 : snpMushroom2, grassRoot, $"ClueMushroom_{i:00}",
                new Vector3(c.x, SampleGroundY(terrainCol, c.x, c.y), c.y), Quaternion.Euler(0f, i * 45f, 0f), Vector3.one * 1.35f, mats.SnpSolid, false);
            InstantiateProp(snpStump, bushesRoot, $"ClueStump_{i:00}",
                new Vector3(c.x + 1.1f, SampleGroundY(terrainCol, c.x + 1.1f, c.y - 0.8f), c.y - 0.8f),
                Quaternion.Euler(0f, i * 40f, 0f), Vector3.one * 1.1f, mats.SnpSolid, false);
        }

        // 5. ~750 wind-animated grass & flower tufts across walkable basins
        int grassSpawned = 0;
        for (int i = 0; i < 3600 && grassSpawned < 750; i++)
        {
            float x = ((float)rng.NextDouble() * 2f - 1f) * 185f;
            float z = ((float)rng.NextDouble() * 2f - 1f) * 195f;
            if (!IsClearInBasin(x, z, 2.2f)) continue;

            float y = SampleGroundY(terrainCol, x, z);
            Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            float sc = 1.0f + (float)rng.NextDouble() * 0.55f;
            int pick = grassSpawned % 5;

            if (pick == 0) InstantiateProp(lpwGrassA1, grassRoot, $"Grass_{grassSpawned:000}", new Vector3(x, y, z), rot, Vector3.one * sc, mats.LpwGrassWind, false);
            else if (pick == 1) InstantiateProp(lpwGrassA2, grassRoot, $"Grass_{grassSpawned:000}", new Vector3(x, y, z), rot, Vector3.one * sc, mats.LpwGrassWind, false);
            else if (pick == 2) InstantiateProp(lpwGrassB1, grassRoot, $"Grass_{grassSpawned:000}", new Vector3(x, y, z), rot, Vector3.one * sc, mats.LpwGrassCutoutWind, false);
            else if (pick == 3) InstantiateProp(grassSpawned % 2 == 0 ? snpGrass1 : snpGrass2, grassRoot, $"Grass_{grassSpawned:000}", new Vector3(x, y, z), rot, Vector3.one * sc, mats.SnpFoliageWind, false);
            else InstantiateProp(grassSpawned % 2 == 0 ? lpwFlower : (grassSpawned % 4 == 0 ? snpFlower1 : snpFlower2),
                grassRoot, $"Flower_{grassSpawned:000}", new Vector3(x, y, z), rot, Vector3.one * sc,
                grassSpawned % 2 == 0 ? mats.LpwGrassWind : mats.SnpFoliageWind, false);

            grassSpawned++;
        }

        Vector2[] branches = { new Vector2(12f, -124f), new Vector2(-104f, -74f), new Vector2(-106f, 44f), new Vector2(114f, 42f) };
        for (int i = 0; i < branches.Length; i++)
        {
            float by = SampleGroundY(terrainCol, branches[i].x, branches[i].y);
            InstantiateProp(snpBranch, grassRoot, $"Branch_{i:00}", new Vector3(branches[i].x, by + 0.05f, branches[i].y),
                Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * 1.25f, mats.SnpSolid, false);
        }
    }

    // -------------------------------------------------------------------------
    // Remaining 4 Outdoor Hidden Chests (Total 8 LootChests across 6 Zones)
    // -------------------------------------------------------------------------

    private static void BuildRemainingTerrainChests(Transform chestsParent, MeshCollider terrainCol)
    {
        GameObject commonPrefab = Load<GameObject>(CommonChestPrefabPath);
        GameObject rarePrefab = Load<GameObject>(RareChestPrefabPath);

        // Chest #3: Zone 2 West River Grotto
        float y3 = SampleGroundY(terrainCol, -168f, -74f);
        SpawnChestAt(commonPrefab, chestsParent,
            "Chest_S1_Z2_WestGrotto", "stage1_v3_chest_z2_grotto", "Rương Hang Suối Tây",
            ChestTier.Common, new Vector3(-168f, y3, -74f), Quaternion.Euler(0f, 65f, 0f),
            new LootPayload { gold = 1350, stoneTier1 = 12, stoneTier2 = 4, focusTea = 2, throwingKunai = 2 });

        // Chest #5: Zone 3 Hidden West Ravine
        float y5 = SampleGroundY(terrainCol, -170f, 78f);
        SpawnChestAt(rarePrefab, chestsParent,
            "Chest_S1_Z3_InnRavine", "stage1_v3_chest_z3_ravine", "Rương Khe Núi Khách Điếm",
            ChestTier.Rare, new Vector3(-170f, y5, 78f), Quaternion.Euler(0f, 125f, 0f),
            new LootPayload { gold = 2400, stoneTier1 = 14, stoneTier2 = 8, stoneTier3 = 4, ironSkinTonic = 1, throwingKunai = 3 });

        // Chest #8: Zone 6 Summit West Cleft
        float y8 = SampleGroundY(terrainCol, -38f, 174f);
        SpawnChestAt(rarePrefab, chestsParent,
            "Chest_S1_Z6_SummitCleft", "stage1_v3_chest_z6_summit_cleft", "Rương Khe Đỉnh Phong",
            ChestTier.Rare, new Vector3(-38f, y8, 174f), Quaternion.Euler(0f, 110f, 0f),
            new LootPayload { gold = 4200, stoneTier1 = 20, stoneTier2 = 14, stoneTier3 = 8, herbalPoultice = 2, ironSkinTonic = 2, throwingKunai = 3, unlockAccessoryId = "void_sigil" });
    }

    // -------------------------------------------------------------------------
    // 06_EnemyZones (6 Zones / 16 Empty Camp Groups — ZERO enemies spawned)
    // -------------------------------------------------------------------------

    private static void BuildEnemyZones(Transform parent, MeshCollider terrainCol)
    {
        Transform z1 = CreateChild(parent, "Zone1_MountainGateForest");
        CreateZoneMarkers(z1, terrainCol, "Z1_Camp1_GateRoad", new Vector2(18f, -112f), new[]
        {
            ("Spawn_Scout_01", 15f, -115f, 180f), ("Spawn_Scout_02", 21f, -115f, 180f), ("Spawn_Scout_03", 18f, -108f, 195f)
        });
        CreateZoneMarkers(z1, terrainCol, "Z1_Camp2_EastThicket", new Vector2(64f, -102f), new[]
        {
            ("Spawn_Bandit_01", 61f, -105f, -120f), ("Spawn_Bandit_02", 67f, -105f, -150f), ("Spawn_BanditLeader_01", 64f, -99f, -135f)
        });
        CreateZoneMarkers(z1, terrainCol, "Z1_Camp3_BambooFork", new Vector2(40f, -106f), new[]
        {
            ("Spawn_Spearman_01", 37f, -109f, -90f), ("Spawn_Spearman_02", 43f, -103f, 220f), ("Spawn_Crossbow_01", 41f, -100f, 180f)
        });

        Transform z2 = CreateChild(parent, "Zone2_TeahouseWoods");
        CreateZoneMarkers(z2, terrainCol, "Z2_Camp1_TeahouseYard", new Vector2(-114f, -96f), new[]
        {
            ("Spawn_Thug_01", -117f, -99f, 45f), ("Spawn_Thug_02", -111f, -99f, -45f), ("Spawn_Thug_03", -114f, -92f, 120f)
        });
        CreateZoneMarkers(z2, terrainCol, "Z2_Camp2_RiversideClearing", new Vector2(-142f, -68f), new[]
        {
            ("Spawn_Hunter_01", -145f, -71f, 30f), ("Spawn_Hunter_02", -139f, -71f, -30f), ("Spawn_HunterHeavy_01", -142f, -64f, 160f)
        });
        CreateZoneMarkers(z2, terrainCol, "Z2_Camp3_NorthPassAmbush", new Vector2(-92f, -66f), new[]
        {
            ("Spawn_Assassin_01", -95f, -69f, -140f), ("Spawn_Assassin_02", -89f, -63f, 200f), ("Spawn_Scout_04", -91f, -70f, 170f)
        });

        Transform z3 = CreateChild(parent, "Zone3_WuxiaInnValley");
        CreateZoneMarkers(z3, terrainCol, "Z3_Camp1_InnCourtyard", new Vector2(-120f, 36f), new[]
        {
            ("Spawn_Guard_01", -124f, 33f, 135f), ("Spawn_Guard_02", -116f, 33f, 135f), ("Spawn_InnMaster_01", -120f, 40f, 145f)
        });
        CreateZoneMarkers(z3, terrainCol, "Z3_Camp2_EastRuins", new Vector2(-94f, 58f), new[]
        {
            ("Spawn_Swordsman_01", -97f, 55f, -90f), ("Spawn_Swordsman_02", -91f, 55f, 90f), ("Spawn_Swordsman_03", -94f, 62f, 180f)
        });
        CreateZoneMarkers(z3, terrainCol, "Z3_Camp3_BackOrchard", new Vector2(-152f, 66f), new[]
        {
            ("Spawn_Brute_01", -155f, 63f, 60f), ("Spawn_Brute_02", -149f, 69f, -120f), ("Spawn_Archer_01", -154f, 70f, 110f)
        });

        Transform z4 = CreateChild(parent, "Zone4_MoonGateSanctuary");
        CreateZoneMarkers(z4, terrainCol, "Z4_Camp1_SouthCourtyard", new Vector2(0f, 30f), new[]
        {
            ("Spawn_Disciple_01", -4f, 28f, 180f), ("Spawn_Disciple_02", 4f, 28f, 180f), ("Spawn_StaffMonk_01", 0f, 33f, 180f)
        });
        CreateZoneMarkers(z4, terrainCol, "Z4_Camp2_MoonGatePlaza", new Vector2(18f, 68f), new[]
        {
            ("Spawn_Monk_01", 14f, 65f, -135f), ("Spawn_Monk_02", 22f, 65f, -145f), ("Spawn_TempleCaptain_01", 18f, 71f, -135f)
        });
        CreateZoneMarkers(z4, terrainCol, "Z4_Camp3_BambooTerrace", new Vector2(-20f, 76f), new[]
        {
            ("Spawn_Hermit_01", -23f, 73f, 135f), ("Spawn_Hermit_02", -17f, 79f, -45f), ("Spawn_BladeMonk_01", -18f, 73f, 160f)
        });

        Transform z5 = CreateChild(parent, "Zone5_EastWatchtowerTerrace");
        CreateZoneMarkers(z5, terrainCol, "Z5_Camp1_SouthPineClearing", new Vector2(126f, 26f), new[]
        {
            ("Spawn_Ranger_01", 123f, 23f, 180f), ("Spawn_Ranger_02", 129f, 23f, 180f), ("Spawn_Ranger_03", 126f, 30f, -140f)
        });
        CreateZoneMarkers(z5, terrainCol, "Z5_Camp2_WatchtowerBase", new Vector2(148f, 54f), new[]
        {
            ("Spawn_Lookout_01", 144f, 52f, -135f), ("Spawn_Lookout_02", 152f, 58f, -135f), ("Spawn_Warden_01", 154f, 52f, -120f)
        });
        CreateZoneMarkers(z5, terrainCol, "Z5_Camp3_WestRidgeOverlook", new Vector2(104f, 56f), new[]
        {
            ("Spawn_Duellist_01", 101f, 53f, 90f), ("Spawn_Duellist_02", 107f, 59f, -90f), ("Spawn_Crossbow_02", 104f, 60f, 45f)
        });

        Transform z6 = CreateChild(parent, "Zone6_SummitBossSanctum");
        CreateZoneMarkers(z6, terrainCol, "Z6_Boss_SummitAltar", new Vector2(0f, 168f), new[]
        {
            ("Spawn_Stage1Boss", 0f, 174f, 180f)
        });
    }

    private static void CreateZoneMarkers(Transform parent, MeshCollider terrainCol, string zoneName, Vector2 centerXZ, (string name, float x, float z, float yaw)[] markers)
    {
        Transform zoneRoot = CreateChild(parent, zoneName);
        zoneRoot.position = new Vector3(centerXZ.x, SampleGroundY(terrainCol, centerXZ.x, centerXZ.y), centerXZ.y);
        foreach (var m in markers)
        {
            var marker = new GameObject(m.name);
            marker.transform.SetParent(zoneRoot, true);
            marker.transform.SetPositionAndRotation(
                new Vector3(m.x, SampleGroundY(terrainCol, m.x, m.z), m.z),
                Quaternion.Euler(0f, m.yaw, 0f));
        }
    }

    // -------------------------------------------------------------------------
    // 07_LightingAndAtmosphere
    // -------------------------------------------------------------------------

    private static void BuildLightingAndAtmosphere(Transform parent, MaterialBank mats)
    {
        Light keyLight = Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
            .FirstOrDefault(l => l.type == LightType.Directional && l.name == "Directional Light");

        if (keyLight == null)
        {
            keyLight = new GameObject("Directional Light").AddComponent<Light>();
            keyLight.type = LightType.Directional;
        }
        keyLight.transform.SetPositionAndRotation(new Vector3(0f, 70f, 0f), Quaternion.Euler(44f, -38f, 0f));
        keyLight.color = Hex("#FFF1D4");
        keyLight.intensity = 2.25f;
        keyLight.shadows = LightShadows.Soft;
        keyLight.shadowStrength = 0.56f;

        var fillGo = new GameObject("MountainSkyFillLight");
        fillGo.transform.SetParent(parent, true);
        fillGo.transform.rotation = Quaternion.Euler(38f, 142f, 0f);
        var fillLight = fillGo.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.color = Hex("#9BC0E8");
        fillLight.intensity = 0.65f;
        fillLight.shadows = LightShadows.None;

        RenderSettings.skybox = mats.Skybox;
        RenderSettings.sun = keyLight;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#8FB4DB");
        RenderSettings.ambientEquatorColor = Hex("#7E97A6");
        RenderSettings.ambientGroundColor = Hex("#4A5644");

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex("#A8C0D0");
        RenderSettings.fogDensity = 0.0022f;

        DynamicGI.UpdateEnvironment();

        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.Skybox;
            var camData = Camera.main.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.requiresColorOption = CameraOverrideOption.On;
            }
        }

        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
        {
            AssetDatabase.DeleteAsset(VolumeProfilePath);
        }

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Stage1MountainVolumeProfile";
        AssetDatabase.CreateAsset(profile, VolumeProfilePath);

        var bloom = profile.Add<Bloom>(true);
        bloom.name = "Bloom";
        bloom.hideFlags = HideFlags.HideInHierarchy;
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.38f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1.0f, 0.95f, 0.88f));
        AssetDatabase.AddObjectToAsset(bloom, profile);

        var tone = profile.Add<Tonemapping>(true);
        tone.name = "Tonemapping";
        tone.hideFlags = HideFlags.HideInHierarchy;
        tone.mode.Override(TonemappingMode.ACES);
        AssetDatabase.AddObjectToAsset(tone, profile);

        var vig = profile.Add<Vignette>(true);
        vig.name = "Vignette";
        vig.hideFlags = HideFlags.HideInHierarchy;
        vig.intensity.Override(0.14f);
        vig.smoothness.Override(0.45f);
        vig.color.Override(new Color(0.05f, 0.07f, 0.09f));
        AssetDatabase.AddObjectToAsset(vig, profile);

        var colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.name = "ColorAdjustments";
        colorAdj.hideFlags = HideFlags.HideInHierarchy;
        colorAdj.postExposure.Override(0.15f);
        colorAdj.contrast.Override(6f);
        colorAdj.saturation.Override(6f);
        AssetDatabase.AddObjectToAsset(colorAdj, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        Volume globalVol = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.isGlobal);
        if (globalVol == null)
        {
            var volGo = new GameObject("Global Volume");
            globalVol = volGo.AddComponent<Volume>();
            globalVol.isGlobal = true;
        }
        globalVol.priority = 10;
        globalVol.sharedProfile = profile;
        EditorUtility.SetDirty(globalVol);

        Vector3[] mistCenters =
        {
            new Vector3(  18f,  3.2f, -112f),
            new Vector3(-116f,  3.0f, -102f),
            new Vector3(-120f,  9.2f,   36f),
            new Vector3(   0f, 11.8f,   48f),
            new Vector3( 126f, 11.8f,   26f),
            new Vector3(   0f, 22.8f,  168f)
        };
        for (int i = 0; i < mistCenters.Length; i++)
        {
            CreateMistParticles(parent, $"ValleyMist_{i:00}", mistCenters[i], mats.MistParticle);
        }
    }

    // -------------------------------------------------------------------------
    // Materials & Shared Helpers
    // -------------------------------------------------------------------------

    private static MaterialBank BuildAllMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
            ?? throw new InvalidOperationException("Universal Render Pipeline/Lit shader not found.");
        Shader terrainShader = Shader.Find("Zenith/Nature/LowPolyTerrainURP")
            ?? throw new InvalidOperationException("Zenith/Nature/LowPolyTerrainURP shader not found.");
        Shader windOpaque = Shader.Find("Zenith/Nature/LowPolyWindURP")
            ?? throw new InvalidOperationException("Zenith/Nature/LowPolyWindURP shader not found.");
        Shader windCutout = Shader.Find("Zenith/Nature/LowPolyWindCutoutURP")
            ?? throw new InvalidOperationException("Zenith/Nature/LowPolyWindCutoutURP shader not found.");
        Shader particleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit");
        Shader skyboxShader = Shader.Find("Skybox/Procedural")
            ?? throw new InvalidOperationException("Skybox/Procedural shader not found.");

        Texture2D lpwAtlas = Load<Texture2D>(LPWTexDir + "LPW_TextureAtlas_01.png");
        Texture2D lpwGrassFlat = Load<Texture2D>(LPWTexDir + "LPW_Grass_Flat_01.png");
        Texture2D lpwNoise = Load<Texture2D>(LPWTexDir + "LPW_NoiseMap_01.png");
        Texture2D snpAtlas = Load<Texture2D>(SNPTexPath);
        Texture2D kaykitTex = Load<Texture2D>(KayKitBossDir + "dungeon_texture.png");
        Sprite emberDot = AssetDatabase.LoadAssetAtPath<Sprite>(EmberDotPath);

        Material terrainMat = CreateOrGetMat($"{MatDir}/Stage1_OpenValleyTerrain.mat", terrainShader);
        terrainMat.SetColor("_BaseColor", Color.white);
        terrainMat.SetFloat("_Smoothness", 0.08f);
        ValidateMatShader(terrainMat);
        EditorUtility.SetDirty(terrainMat);

        Material skyboxMat = CreateOrGetMat(SkyboxMatPath, skyboxShader);
        skyboxMat.SetFloat("_SunDisk", 2f);
        skyboxMat.SetFloat("_SunSize", 0.045f);
        skyboxMat.SetFloat("_SunSizeConvergence", 6f);
        skyboxMat.SetFloat("_AtmosphereThickness", 0.85f);
        skyboxMat.SetColor("_SkyTint", Hex("#5D8FC9"));
        skyboxMat.SetColor("_GroundColor", Hex("#4E5F4A"));
        skyboxMat.SetFloat("_Exposure", 1.25f);
        ValidateMatShader(skyboxMat);
        EditorUtility.SetDirty(skyboxMat);

        return new MaterialBank
        {
            Terrain = terrainMat,
            Skybox = skyboxMat,
            StonePath = CreateLitMat("Stage1_StonePath", urpLit, null, Hex("#7B8183"), 0.14f, 0f),
            StoneTrim = CreateLitMat("Stage1_StoneTrim", urpLit, null, Hex("#6B7276"), 0.16f, 0f),
            AncientStone = CreateLitMat("Stage1_AncientStone", urpLit, kaykitTex, Hex("#8A9093"), 0.14f, 0f),
            CrimsonBanner = CreateLitMat("Stage1_CrimsonBanner", urpLit, kaykitTex, Hex("#B22C22"), 0.12f, 0f),
            TorchIron = CreateLitMat("Stage1_TorchIron", urpLit, kaykitTex, Hex("#3A3F45"), 0.35f, 0.65f),
            WoodBridge = CreateLitMat("Stage1_WoodBridge", urpLit, null, Hex("#6F4D32"), 0.12f, 0f),
            StreamWater = CreateLitMat("Stage1_StreamWater", urpLit, null, Hex("#2F6E7E"), 0.90f, 0.15f),
            LpwSolid = CreateLitMat("Stage1_LPW_Solid", urpLit, lpwAtlas, new Color(0.68f, 0.73f, 0.78f, 1f), 0.10f, 0f),
            SnpSolid = CreateLitMat("Stage1_SNP_Solid", urpLit, snpAtlas, new Color(0.84f, 0.86f, 0.82f, 1f), 0.10f, 0f),

            LpwTreeWind = CreateWindMat("Stage1_LPW_TreeWind", windOpaque, lpwAtlas, lpwNoise,
                new Color(0.86f, 0.96f, 0.80f, 1f), 0.10f, 35f, 1.25f, 0.26f, 10.0f, 0.04f),
            SnpTreeWind = CreateWindMat("Stage1_SNP_TreeWind", windOpaque, snpAtlas, lpwNoise,
                new Color(0.86f, 0.96f, 0.78f, 1f), 0.10f, 35f, 1.30f, 0.22f, 6.5f, 0.04f),
            SnpFoliageWind = CreateWindMat("Stage1_SNP_FoliageWind", windOpaque, snpAtlas, lpwNoise,
                new Color(0.92f, 0.98f, 0.88f, 1f), 0.08f, 35f, 1.80f, 0.18f, 1.1f, 0.05f),
            LpwGrassWind = CreateWindMat("Stage1_LPW_GrassWind", windOpaque, lpwAtlas, lpwNoise,
                new Color(0.92f, 0.98f, 0.88f, 1f), 0.08f, 35f, 2.00f, 0.20f, 0.7f, 0.05f),
            LpwGrassCutoutWind = CreateWindCutoutMat("Stage1_LPW_GrassCutoutWind", windCutout, lpwGrassFlat, lpwNoise,
                new Color(0.58f, 0.76f, 0.38f, 1f), 0.45f, 35f, 2.05f, 0.22f, 0.5f, 0.05f),

            LavaCrust = AssetDatabase.LoadAssetAtPath<Material>("Assets/Boss/VFX/Materials/Lava crust.mat"),
            EmberParticle = AssetDatabase.LoadAssetAtPath<Material>("Assets/Boss/VFX/Materials/Embers.mat"),
            FlameParticle = AssetDatabase.LoadAssetAtPath<Material>(FlameMatPath),
            MistParticle = CreateMistParticleMat("Stage1_MistParticle", particleUnlit, emberDot != null ? emberDot.texture : null)
        };
    }

    private static void StripDojoOnlyObjects(Scene scene)
    {
        // Unparent RiggedSuFu from Dojo hierarchy so the Master NPC survives stripping intact
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "RiggedSuFu" && tr.parent != null)
                {
                    tr.SetParent(null, true);
                    break;
                }
            }
        }

        string[] dojoRootNames =
        {
            "ShowcaseArena", "Dummy", "Characters", "Assets",
            "ZenithLootChests", "BossArenaPortal", "Stage1_MountainForest"
        };

        var targets = new HashSet<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (dojoRootNames.Contains(root.name)) targets.Add(root);
            foreach (var portal in root.GetComponentsInChildren<BossArenaPortalInteractable>(true)) targets.Add(portal.gameObject);
            foreach (var chest in root.GetComponentsInChildren<LootChest>(true)) targets.Add(chest.gameObject);
            foreach (var dummy in root.GetComponentsInChildren<DummyEnemy>(true)) targets.Add(dummy.gameObject);
            foreach (var sparring in root.GetComponentsInChildren<SparringEnemy>(true)) targets.Add(sparring.gameObject);
            foreach (var hud in root.GetComponentsInChildren<ShowcaseHUD>(true)) targets.Add(hud.gameObject);
        }

        foreach (var go in targets)
        {
            if (go == null) continue;
            if (go.GetComponentInChildren<PlayerController>(true) != null || go.GetComponentInChildren<MasterNpcInteractable>(true) != null)
            {
                throw new InvalidOperationException("Refusing to destroy object sharing Player or Master NPC hierarchy: " + go.name);
            }
            Object.DestroyImmediate(go);
        }
    }

    private static void PlaceBridgeTorchColumn(Transform parent, string name, Vector3 pos, float yaw, MaterialBank mats)
    {
        PlaceKayKitProp(parent, name + "_Col", "column", mats.AncientStone, pos, 2.1f, yaw, addCollider: true);
        Vector3 torchPos = pos + Vector3.up * 1.15f + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.38f;
        PlaceTorchWithFlame(parent, name + "_Torch", torchPos, yaw, mats, 3.6f);
    }

    private static void PlaceLanternWithLight(Transform parent, string name, Vector3 localPos, GameObject lanternPrefab, float intensity)
    {
        var inst = InstantiateProp(lanternPrefab, parent, name, parent.TransformPoint(localPos), parent.rotation, Vector3.one, null, false);
        var lightGo = new GameObject("LanternLight");
        lightGo.transform.SetParent(inst.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        var pt = lightGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.62f, 0.25f);
        pt.range = 8.0f;
        pt.intensity = intensity;
        pt.shadows = LightShadows.None;
    }

    private static void SpawnChestAt(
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

    private static void AddLocalBoxCollider(Transform parent, string name, Vector3 localCenter, Vector3 size, Quaternion localRot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCenter;
        go.transform.localRotation = localRot;
        go.isStatic = true;
        var bc = go.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private static void BuildLocalRampCollider(Transform parent, string name, Vector3 localStartTop, Vector3 localEndTop, float width, float thickness)
    {
        Vector3 dir = localEndTop - localStartTop;
        float len = dir.magnitude;
        Quaternion localRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        Vector3 midTop = (localStartTop + localEndTop) * 0.5f;
        Vector3 localCenter = midTop - (localRot * Vector3.up) * (thickness * 0.5f);
        AddLocalBoxCollider(parent, name, localCenter, new Vector3(width, thickness, len + 0.4f), localRot);
    }

    private static void BuildStoneGate(Transform parent, Vector3 center, float yaw, float span, float height, MaterialBank mats)
    {
        var gate = CreateChild(parent, "StoneGate");
        gate.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 p = gate.transform.TransformPoint(new Vector3(side * (span * 0.5f), 0f, 0f));
            PlaceKayKitProp(gate, $"GatePillar_{(side < 0 ? "L" : "R")}", "pillar_decorated", mats.AncientStone, p, height, yaw, addCollider: true);
            PlaceKayKitProp(gate, $"GateBanner_{(side < 0 ? "L" : "R")}", "banner_red", mats.CrimsonBanner,
                gate.transform.TransformPoint(new Vector3(side * (span * 0.5f + 0.72f), 1.45f, -0.3f)), 2.1f, yaw + 180f, addCollider: false);
            PlaceTorchWithFlame(gate, $"GateTorch_{(side < 0 ? "L" : "R")}",
                gate.transform.TransformPoint(new Vector3(side * (span * 0.5f - 0.52f), 2.0f, -0.4f)), yaw + 180f, mats, 3.8f);
        }

        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lintel.name = "GateLintel";
        Object.DestroyImmediate(lintel.GetComponent<Collider>());
        lintel.transform.SetParent(gate.transform, false);
        lintel.transform.localPosition = new Vector3(0f, height - 0.35f, 0f);
        lintel.transform.localScale = new Vector3(span + 1.4f, 0.48f, 0.9f);
        lintel.GetComponent<Renderer>().sharedMaterial = mats.StoneTrim;
    }

    private static void BuildSummitBossPortal(Transform parent, Vector3 worldPos, MaterialBank mats)
    {
        var portalRoot = new GameObject("BossArenaPortal");
        portalRoot.transform.SetParent(parent, true);
        portalRoot.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 180f, 0f));

        for (int side = -1; side <= 1; side += 2)
        {
            PlaceKayKitProp(portalRoot.transform, $"PortalPillar_{(side < 0 ? "L" : "R")}", "pillar_decorated", mats.AncientStone,
                portalRoot.transform.TransformPoint(new Vector3(side * 1.95f, 0f, 0f)), 4.1f, 0f, addCollider: true);
            PlaceKayKitProp(portalRoot.transform, $"PortalBanner_{(side < 0 ? "L" : "R")}", "banner_red", mats.CrimsonBanner,
                portalRoot.transform.TransformPoint(new Vector3(side * 2.75f, 1.45f, -0.45f)), 2.25f, 180f, addCollider: false);
            PlaceKayKitProp(portalRoot.transform, $"PortalRubble_{(side < 0 ? "L" : "R")}", "rubble_large", mats.AncientStone,
                portalRoot.transform.TransformPoint(new Vector3(side * 2.55f, 0f, 0.25f)), 0.55f, side * 34f, addCollider: true);

            Vector3 torchPos = portalRoot.transform.TransformPoint(new Vector3(side * 1.55f, 2.05f, 0.35f));
            PlaceTorchWithFlame(portalRoot.transform, $"PortalTorch_{(side < 0 ? "L" : "R")}", torchPos, 180f, mats, 4.2f);
        }

        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lintel.name = "PortalLintel";
        Object.DestroyImmediate(lintel.GetComponent<Collider>());
        lintel.transform.SetParent(portalRoot.transform, false);
        lintel.transform.localPosition = new Vector3(0f, 3.78f, 0f);
        lintel.transform.localScale = new Vector3(4.65f, 0.42f, 0.78f);
        lintel.GetComponent<Renderer>().sharedMaterial = mats.StoneTrim;

        var seam = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seam.name = "PortalMoltenSeam";
        Object.DestroyImmediate(seam.GetComponent<Collider>());
        seam.transform.SetParent(portalRoot.transform, false);
        seam.transform.localPosition = new Vector3(0f, 3.55f, 0.34f);
        seam.transform.localScale = new Vector3(3.45f, 0.08f, 0.16f);
        if (mats.LavaCrust != null) seam.GetComponent<Renderer>().sharedMaterial = mats.LavaCrust;

        var threshold = GameObject.CreatePrimitive(PrimitiveType.Cube);
        threshold.name = "PortalThresholdPlate";
        Object.DestroyImmediate(threshold.GetComponent<Collider>());
        threshold.transform.SetParent(portalRoot.transform, false);
        threshold.transform.localPosition = new Vector3(0f, 0.025f, 0.25f);
        threshold.transform.localScale = new Vector3(3.55f, 0.05f, 1.35f);
        if (mats.LavaCrust != null) threshold.GetComponent<Renderer>().sharedMaterial = mats.LavaCrust;

        var lightGo = new GameObject("PortalEmberLight");
        lightGo.transform.SetParent(portalRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0.85f);
        var ptLight = lightGo.AddComponent<Light>();
        ptLight.type = LightType.Point;
        ptLight.color = new Color(1.0f, 0.36f, 0.12f);
        ptLight.range = 8.5f;
        ptLight.intensity = 5.5f;
        ptLight.shadows = LightShadows.None;

        if (mats.EmberParticle != null)
        {
            var psGo = new GameObject("PortalRisingEmbers");
            psGo.transform.SetParent(portalRoot.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.45f, 0.2f);
            psGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 2.1f;
            main.startSpeed = 0.85f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(1f, 0.44f, 0.14f, 0.9f);
            main.maxParticles = 40;
            var emission = ps.emission;
            emission.rateOverTime = 14f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.8f, 0.45f, 0.3f);
            psGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.EmberParticle;
        }

        var interactable = portalRoot.AddComponent<BossArenaPortalInteractable>();
        interactable.ConfigureAssets(
            Load<TMP_FontAsset>(HeaderFontPath),
            Load<TMP_FontAsset>(BodyFontPath),
            Load<Sprite>(KeycapSpritePath),
            Load<Sprite>(SkewFrameSpritePath),
            Load<Sprite>(SkewMaskSpritePath),
            Load<Sprite>(BrushDividerSpritePath));

        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(portalRoot);
    }

    private static Material CreateOrGetMat(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static Material CreateLitMat(string name, Shader shader, Texture2D baseMap, Color color, float smoothness, float metallic)
    {
        Material mat = CreateOrGetMat($"{MatDir}/{name}.mat", shader);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMap);
        mat.mainTexture = baseMap;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        ValidateMatShader(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateWindMat(
        string name, Shader shader, Texture2D baseMap, Texture2D noiseTex,
        Color color, float smoothness, float windDir, float windSpeed, float windAmp, float windMaxH, float noiseScale)
    {
        Material mat = CreateOrGetMat($"{MatDir}/{name}.mat", shader);
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetTexture("_NoiseTex", noiseTex);
        mat.SetFloat("_WindDir", windDir);
        mat.SetFloat("_WindSpeed", windSpeed);
        mat.SetFloat("_WindAmplitude", windAmp);
        mat.SetFloat("_WindMaxHeight", windMaxH);
        mat.SetFloat("_NoiseScale", noiseScale);
        ValidateMatShader(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateWindCutoutMat(
        string name, Shader shader, Texture2D baseMap, Texture2D noiseTex,
        Color color, float cutoff, float windDir, float windSpeed, float windAmp, float windMaxH, float noiseScale)
    {
        Material mat = CreateWindMat(name, shader, baseMap, noiseTex, color, 0.08f, windDir, windSpeed, windAmp, windMaxH, noiseScale);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateMistParticleMat(string name, Shader shader, Texture2D tex)
    {
        Material mat = CreateOrGetMat($"{MatDir}/{name}.mat", shader);
        if (tex != null)
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        }
        Color mistTint = new Color(0.85f, 0.91f, 0.94f, 0.12f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mistTint);
        mat.color = mistTint;
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void CreateMistParticles(Transform parent, string name, Vector3 pos, Material mistMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(-90f, 0f, 0f));
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.5f);
        main.startColor = new Color(0.88f, 0.93f, 0.96f, 0.10f);
        main.maxParticles = 18;
        var emission = ps.emission;
        emission.rateOverTime = 3.5f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22f, 22f, 1.0f);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mistMat;
    }

    private static void ValidateMatShader(Material mat)
    {
        if (mat == null || mat.shader == null || ShaderUtil.ShaderHasError(mat.shader))
        {
            throw new InvalidOperationException($"Material '{mat?.name}' has invalid or errored shader '{mat?.shader?.name}'.");
        }
    }

    private static GameObject CreateWalkableRotatedBox(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rot, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(center, rot);
        go.transform.localScale = size;
        go.isStatic = true;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreateVisualBox(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rot, Material mat)
    {
        var go = CreateWalkableRotatedBox(parent, name, center, size, rot, mat);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return go;
    }

    private static void BuildSlopedRamp(Transform parent, string name, Vector3 startTop, Vector3 endTop, float width, float thickness, Material mat)
    {
        Vector3 dir = endTop - startTop;
        float len = dir.magnitude;
        Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        Vector3 midTop = (startTop + endTop) * 0.5f;
        Vector3 center = midTop - (rot * Vector3.up) * (thickness * 0.5f);
        CreateWalkableRotatedBox(parent, name, center, new Vector3(width, thickness, len + 0.6f), rot, mat);
    }

    private static GameObject InstantiateProp(
        GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool keepColliders)
    {
        if (prefab.name.IndexOf("Bamboo", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            // Sink bamboo soil saucer discs cleanly below ground (even on slopes) so only green stalks emerge
            pos.y -= 0.16f + 0.08f * scale.y;
        }

        GameObject inst;
        bool hasBakedTransform = Quaternion.Angle(prefab.transform.localRotation, Quaternion.identity) > 0.01f;
        if (hasBakedTransform)
        {
            inst = new GameObject(name);
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = scale;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, inst.transform);
            model.name = prefab.name + "_Model";
            model.transform.localPosition = Vector3.zero;
        }
        else
        {
            inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
        }

        if (!keepColliders)
        {
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }
        if (mat != null)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            }
        }
        return inst;
    }

    private static void PlaceKayKitProp(Transform parent, string name, string fbxName, Material mat, Vector3 worldPos, float height, float yaw, bool addCollider)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitBossDir + fbxName + ".fbx");
        if (prefab == null) throw new FileNotFoundException("Missing KayKit asset: " + KayKitBossDir + fbxName + ".fbx");

        var root = new GameObject(name);
        root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        var renderers = visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
            {
                bounds.Encapsulate(r.bounds);
                if (mat != null) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            }
            visual.transform.localScale *= height / Mathf.Max(0.001f, bounds.size.y);
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Vector3 shift = new Vector3(worldPos.x - bounds.center.x, worldPos.y - bounds.min.y, worldPos.z - bounds.center.z);
            visual.transform.position += shift;

            if (addCollider)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = root.transform.InverseTransformPoint(bounds.center + shift);
                box.size = new Vector3(Mathf.Min(bounds.size.x, 2.2f), bounds.size.y, Mathf.Min(bounds.size.z, 2.2f));
            }
        }
    }

    private static void PlaceTorchWithFlame(Transform parent, string name, Vector3 pos, float yaw, MaterialBank mats, float lightIntensity = 4.0f)
    {
        var torchRoot = CreateChild(parent, name);
        torchRoot.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        PlaceKayKitProp(torchRoot, "TorchMesh", "torch_mounted", mats.TorchIron, pos, 1.15f, yaw, addCollider: false);

        Vector3 flamePos = pos + Vector3.up * 0.92f + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.12f;
        var lightGo = new GameObject("TorchLight");
        lightGo.transform.SetParent(torchRoot, true);
        lightGo.transform.position = flamePos;
        var pt = lightGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.48f, 0.16f);
        pt.range = 8.5f;
        pt.intensity = lightIntensity;
        pt.shadows = LightShadows.None;
        lightGo.AddComponent<BossArenaTorch>();

        if (mats.FlameParticle != null)
        {
            var flameGo = new GameObject("TorchFlame");
            flameGo.transform.SetParent(lightGo.transform, false);
            flameGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = flameGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.65f;
            main.startSpeed = 0.55f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.startColor = new Color(1f, 0.56f, 0.16f, 0.85f);
            main.maxParticles = 18;
            var emission = ps.emission;
            emission.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.045f;
            flameGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.FlameParticle;
        }
    }

    private static void ConfigureKayKitImports()
    {
        foreach (string path in Directory.GetFiles(KayKitBossDir, "*.fbx"))
        {
            var importer = AssetImporter.GetAtPath(path.Replace('\\', '/')) as ModelImporter;
            if (importer == null) continue;
            if (!importer.importAnimation && !importer.addCollider && importer.materialImportMode == ModelImporterMaterialImportMode.None) continue;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
    }

    private static void EnsureStage1InBuildSettings()
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.All(s => s.path != Stage1ScenePath))
        {
            list.Add(new EditorBuildSettingsScene(Stage1ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }

    private static float Smooth01(float t) => t * t * (3f - 2f * t);

    private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
        {
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
    private static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing required asset: " + path);
}
