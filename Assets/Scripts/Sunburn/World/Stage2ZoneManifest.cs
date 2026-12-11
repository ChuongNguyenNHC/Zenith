using System;
using UnityEngine;

/// <summary>
/// Locked world, character, camera, zone, road, landmark, and bookmark manifest for
/// Stage 2: Xich Nhat Coc (Stage2_SunburnRidge.unity) and Stage2_SunburnGym.unity.
/// Every quality gate number from spec/SPEC-sunburn-world-map.md and scenario-unity-world-building lives here.
/// </summary>
public static class Stage2ZoneManifest
{
    // Locked World & Terrain Structure (scenario-unity-world-building Gate 1 & 2)
    public const int RecipeSeed = 202602;
    public const float WorldSize = 520.0f;
    public const float HalfWorldSize = WorldSize * 0.5f; // 260m
    public const float MaxTerrainHeight = 78.0f;
    public const int HeightmapResolution = 1025;         // 2^10 + 1 (erosion-ready)
    public const int AlphamapResolution = 512;
    public const int DetailResolution = 512;
    public const int DetailResolutionPerPatch = 16;      // Unity 6 Terrain manual default
    public const int TerrainLayerCount = 4;              // 1 splat pass, 4 layers

    // Locked Character & Camera Metrics (from PlayerController.cs & ThirdPersonCamera.cs)
    public const float CharacterRadius = 0.35f;
    public const float CharacterHeight = 1.90f;
    public const float CharacterSlopeLimitDeg = 45.0f;
    public const float MaxWalkableSlopeDeg = 40.0f;      // slopeLimit - 5 deg
    public const float MaxRoadGradePercent = 10.0f;      // <= 10% (5.71 deg)
    public const float CharacterStepOffset = 0.30f;
    public const float CharacterJumpHeight = 1.65f;
    public const float CameraBoomDistance = 5.0f;
    public const float MinArchWidth = 2.5f;              // Kit grid unit (clears capsule + camera boom)
    public const float MinArchHeight = 3.2f;             // Clears camera boom + overhead jump
    public const float KitGridSize = 2.5f;
    public const float KitStoryHeight = 3.0f;
    public const float MinSpawnLandmarkDot = 0.70f;
    public const float MaxPropHoverMeters = 0.08f;

    public const string GymScenePath = "Assets/Scenes/Stage2_SunburnGym.unity";
    public const string Stage2ScenePath = "Assets/Scenes/Stage2_SunburnRidge.unity";
    public const string AssetDir = "Assets/Materials/Stage2";
    public const string TerrainDataPath = AssetDir + "/Stage2_SunburnTerrainData.asset";

    public static readonly Vector2 SpawnXZ = new Vector2(0f, -172f);
    public static readonly Vector3 SpawnForward = Vector3.forward; // Faces North straight toward Zone 6 Obelisk
    public static readonly Vector2 PrimaryLandmarkXZ = new Vector2(0f, 170f);
    public const float PrimaryLandmarkObeliskHeight = 38.0f;

    [Serializable]
    public struct ZoneSpec
    {
        public int Id;
        public string CodeName;
        public string DisplayNameVi;
        public string DisplayNameEn;
        public Vector2 CenterXZ;
        public float TargetY;
        public float FlatRadius;
        public float WallRadius;

        public ZoneSpec(int id, string code, string vi, string en, float x, float z, float y, float flatR, float wallR)
        {
            Id = id;
            CodeName = code;
            DisplayNameVi = vi;
            DisplayNameEn = en;
            CenterXZ = new Vector2(x, z);
            TargetY = y;
            FlatRadius = flatR;
            WallRadius = wallR;
        }
    }

    public struct RoadConnection
    {
        public string Name;
        public int FromZoneIndex;
        public int ToZoneIndex;
        public float RoadHalfWidth;
        public Vector2? WaypointOffsetXZ;

        public RoadConnection(string name, int fromIdx, int toIdx, float halfWidth = 4.2f, Vector2? bendXZ = null)
        {
            Name = name;
            FromZoneIndex = fromIdx;
            ToZoneIndex = toIdx;
            RoadHalfWidth = halfWidth;
            WaypointOffsetXZ = bendXZ;
        }
    }

    public struct BookmarkSpec
    {
        public string Name;
        public Vector3 OffsetFromGround;
        public Vector2 AnchorXZ;
        public Vector2 LookAtXZ;
        public float LookAtHeightOffset;
        public bool IsAerial;

        public BookmarkSpec(string name, float ax, float az, float h, float lx, float lz, float lh, bool aerial = false)
        {
            Name = name;
            AnchorXZ = new Vector2(ax, az);
            OffsetFromGround = new Vector3(0f, h, 0f);
            LookAtXZ = new Vector2(lx, lz);
            LookAtHeightOffset = lh;
            IsAerial = aerial;
        }
    }

    // 6 Walled Desert-Canyon Zones (Kishotenketsu progression: Intro -> Combat -> Solar Flare -> Mirror Puzzle -> Moving Shade -> Sundial Summit)
    public static readonly ZoneSpec[] Zones =
    {
        new ZoneSpec(1, "Zone1_SunGate",        "Cổng Hẻm Nắng & Trạm Nước",  "Sun Gate & Water Post",    0f, -162f,  4.0f, 28f, 48f),
        new ZoneSpec(2, "Zone2_DesertWaystation","Dịch Trạm Bỏ Hoang",         "Abandoned Waystation",  -114f,  -76f,  6.5f, 32f, 52f),
        new ZoneSpec(3, "Zone3_SolarCanyon",    "Hẻm Gió Cát Liệt Nhật",       "Scorched Sand Canyon",  -116f,   42f, 10.5f, 30f, 50f),
        new ZoneSpec(4, "Zone4_MirrorRuins",    "Cổ Trấn Gương Đồng",          "Bronze Mirror Ruins",      0f,   46f, 13.0f, 34f, 54f),
        new ZoneSpec(5, "Zone5_DryLakebed",     "Hồ Cạn Khô",                  "Cracked Dry Lakebed",    122f,   34f,  9.5f, 34f, 54f),
        new ZoneSpec(6, "Zone6_SundialSummit",  "Thiên Đỉnh Đài (Nhật Quỹ)",   "Zenith Sundial Arena",     0f,  170f, 19.5f, 32f, 52f),
    };

    // Slope-aware A* canyon road network connecting all 6 zones in a navigable loop (every POI walks back to Spawn)
    public static readonly RoadConnection[] Roads =
    {
        new RoadConnection("Road_Z1_to_Z2_SWPass",      0, 1, 4.4f, new Vector2(-58f, -130f)),
        new RoadConnection("Road_Z2_to_Z3_WestCanyon",  1, 2, 4.2f, new Vector2(-128f, -16f)),
        new RoadConnection("Road_Z3_to_Z4_NorthBridge", 2, 3, 4.4f, new Vector2(-62f,   56f)),
        new RoadConnection("Road_Z1_to_Z4_CentralSpine",0, 3, 4.2f, new Vector2(  8f,  -56f)),
        new RoadConnection("Road_Z4_to_Z5_EastPass",    3, 4, 4.4f, new Vector2( 66f,   54f)),
        new RoadConnection("Road_Z1_to_Z5_SELoop",      0, 4, 4.2f, new Vector2( 86f,  -88f)),
        new RoadConnection("Road_Z4_to_Z6_SummitAscent",3, 5, 4.8f, new Vector2( -14f, 112f)),
    };

    // Visual Audit Camera Bookmarks (per scenario-unity-world-building Gate 6 & 8)
    public static readonly BookmarkSpec[] VisualBookmarks =
    {
        new BookmarkSpec("A_SpawnSightline",  0f, -180f,  3.2f,    0f,  170f, 26f, false),
        new BookmarkSpec("B_Zone2Waystation",-92f, -104f,  7.5f, -114f,  -76f,  3f, false),
        new BookmarkSpec("C_Zone3SolarCanyon",-118f,   8f,  6.0f, -116f,   46f,  4f, false),
        new BookmarkSpec("D_Zone4MirrorRuins", 24f,   18f,  8.5f,    0f,   48f,  4f, false),
        new BookmarkSpec("E_Zone5DryLakebed", 98f,    8f,  8.5f,  122f,   34f,  6f, false),
        new BookmarkSpec("F_Zone6Sundial",    22f,  136f,  9.0f,    0f,  170f, 10f, false),
        new BookmarkSpec("G_AerialOverview", -165f,-195f,128.0f,    0f,   10f, 12f, true),
    };

    public static Vector2 SnapToKitGrid(Vector2 xz)
    {
        return new Vector2(
            Mathf.Round(xz.x / KitGridSize) * KitGridSize,
            Mathf.Round(xz.y / KitGridSize) * KitGridSize);
    }
}
