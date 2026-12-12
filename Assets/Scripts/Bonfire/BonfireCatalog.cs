using System;
using System.Collections.Generic;
using UnityEngine;

public enum BonfireRegion
{
    MasterSanctum = 0,
    MountainForest = 1,
    SunburnRidge = 2
}

public sealed class BonfireDefinition
{
    public string Id;
    public BonfireRegion Region;
    public string SceneName;
    public string AnchorObjectName;
    public Vector3 AnchorLocalOffset;
    public Vector3 PreferredWorldPosition;
    public bool UsePreferredWorldPosition;
    public float FacingYaw;
    public bool IsStandaloneShrine;
    public bool IsMasterSanctum;
    public bool IsBossDoor;
    public bool AutoUnlockedOnEntry;
    public string NameVi;
    public string NameEn;
    public string SubtitleVi;
    public string SubtitleEn;

    public string GetDisplayName(bool isEn) => isEn ? NameEn : NameVi;
    public string GetSubtitle(bool isEn) => isEn ? SubtitleEn : SubtitleVi;
}

/// <summary>
/// Canonical catalog of all 17 Bonfire / Waystone anchors across ZenithUnity,
/// Stage1_MountainForest, and Stage2_SunburnRidge.
/// All player-facing names are spoiler-free and never expose internal stage numbers.
/// </summary>
public static class BonfireCatalog
{
    public const string DojoMasterId = "dojo_master";
    public const string S1MasterHermitageId = "s1_master_hermitage";
    public const string S1BossDoorId = "s1_boss_door";
    public const string S2SunGateId = "s2_z1_sun_gate";
    public const string S2BossDoorId = "s2_z6_boss_door";

    public static readonly BonfireDefinition[] All =
    {
        new BonfireDefinition
        {
            Id = DojoMasterId,
            Region = BonfireRegion.MasterSanctum,
            SceneName = "ZenithUnity",
            AnchorObjectName = "RiggedSuFu",
            AnchorLocalOffset = new Vector3(-4.4f, 0f, -2.2f),
            UsePreferredWorldPosition = false,
            FacingYaw = 45f,
            IsStandaloneShrine = true,
            IsMasterSanctum = true,
            AutoUnlockedOnEntry = true,
            NameVi = "Đạo Quán Sư Phụ",
            NameEn = "Master's Dojo",
            SubtitleVi = "Sư Môn Thánh Địa · Sân Luyện Võ",
            SubtitleEn = "Master's Sanctuary · Courtyard"
        },
        new BonfireDefinition
        {
            Id = S1MasterHermitageId,
            Region = BonfireRegion.MasterSanctum,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "Zone1_MasterHermitage",
            PreferredWorldPosition = new Vector3(-4.8f, 3.0f, -154.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 15f,
            IsStandaloneShrine = true,
            IsMasterSanctum = true,
            AutoUnlockedOnEntry = true,
            NameVi = "Am Sư Phụ",
            NameEn = "Master's Hermitage",
            SubtitleVi = "Thương Sơn Lâm · Trà Thất Cổ Tự",
            SubtitleEn = "Mountain Forest · Ancient Tea Pavilion"
        },
        new BonfireDefinition
        {
            Id = "s1_south_pine",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "SouthPine_StoneCampfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = 0f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Rừng Thông Nam",
            NameEn = "South Pine Campfire",
            SubtitleVi = "Thương Sơn Lâm · Triền Thông Nam",
            SubtitleEn = "Mountain Forest · Southern Ridge"
        },
        new BonfireDefinition
        {
            Id = "s1_riverside",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "Riverside_StoneCampfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = 25f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Bờ Suối Tây",
            NameEn = "Riverside Campfire",
            SubtitleVi = "Thương Sơn Lâm · Khe Suối Đá",
            SubtitleEn = "Mountain Forest · Western Stream"
        },
        new BonfireDefinition
        {
            Id = "s1_orchard",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "Orchard_StoneCampfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = 180f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Vườn Quả Sau",
            NameEn = "Back Orchard Campfire",
            SubtitleVi = "Thương Sơn Lâm · Vườn Cổ Thụ",
            SubtitleEn = "Mountain Forest · Secluded Orchard"
        },
        new BonfireDefinition
        {
            Id = "s1_watchtower",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "Watchtower_StoneCampfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = -135f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Lầu Canh Đông",
            NameEn = "Watchtower Campfire",
            SubtitleVi = "Thương Sơn Lâm · Vọng Lâu Đá",
            SubtitleEn = "Mountain Forest · Eastern Lookout"
        },
        new BonfireDefinition
        {
            Id = "s1_east_ruins",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "EastRuins_StoneCampfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = -90f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Phế Tích Đông",
            NameEn = "East Ruins Campfire",
            SubtitleVi = "Thương Sơn Lâm · Cổ Thành Hoang",
            SubtitleEn = "Mountain Forest · Overgrown Ruins"
        },
        new BonfireDefinition
        {
            Id = "s1_north_pass",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "NorthPass_Campfire",
            AnchorLocalOffset = new Vector3(0f, 0f, -1.15f),
            UsePreferredWorldPosition = false,
            FacingYaw = 0f,
            IsStandaloneShrine = false,
            NameVi = "Lửa Trại Đèo Bắc",
            NameEn = "North Pass Campfire",
            SubtitleVi = "Thương Sơn Lâm · Ải Đá Bắc",
            SubtitleEn = "Mountain Forest · Northern Pass"
        },
        new BonfireDefinition
        {
            Id = "s1_grotto",
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "Grotto_ShrineBrazier",
            AnchorLocalOffset = new Vector3(1.4f, 0f, 1.2f),
            UsePreferredWorldPosition = false,
            FacingYaw = 45f,
            IsStandaloneShrine = false,
            NameVi = "Đài Hương Hang Tây",
            NameEn = "West Grotto Shrine",
            SubtitleVi = "Thương Sơn Lâm · Động Cổ Tĩnh Mịch",
            SubtitleEn = "Mountain Forest · Hidden Grotto"
        },
        new BonfireDefinition
        {
            Id = S1BossDoorId,
            Region = BonfireRegion.MountainForest,
            SceneName = "Stage1_MountainForest",
            AnchorObjectName = "BossArenaPortal",
            PreferredWorldPosition = new Vector3(-5.5f, 22.0f, 186.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 25f,
            IsStandaloneShrine = true,
            IsBossDoor = true,
            NameVi = "Biên Giới Hỏa Ngục · Sơn Đỉnh",
            NameEn = "Crucible Gate · Summit",
            SubtitleVi = "Thương Sơn Lâm · Trước Cửa Hỏa Ngục",
            SubtitleEn = "Mountain Forest · Before the Crucible"
        },
        new BonfireDefinition
        {
            Id = S2SunGateId,
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone1_SunGate",
            PreferredWorldPosition = new Vector3(-8.0f, 4.0f, -168.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 25f,
            IsStandaloneShrine = true,
            AutoUnlockedOnEntry = true,
            NameVi = "Cổng Hẻm Nắng",
            NameEn = "Sun Gate Outpost",
            SubtitleVi = "Liệt Nhật Lĩnh · Cửa Ngõ Sa Mạc",
            SubtitleEn = "Sunburn Ridge · Desert Threshold"
        },
        new BonfireDefinition
        {
            Id = "s2_z2_waystation",
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone2_DesertWaystation",
            PreferredWorldPosition = new Vector3(-119.5f, 6.5f, -88.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 45f,
            IsStandaloneShrine = true,
            NameVi = "Dịch Trạm Bỏ Hoang",
            NameEn = "Abandoned Waystation",
            SubtitleVi = "Liệt Nhật Lĩnh · Trạm Dừng Cũ",
            SubtitleEn = "Sunburn Ridge · Ruined Waystation"
        },
        new BonfireDefinition
        {
            Id = "s2_z3_solar_canyon",
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone3_SolarCanyon",
            PreferredWorldPosition = new Vector3(-126.5f, 10.5f, 20.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 15f,
            IsStandaloneShrine = true,
            NameVi = "Hẻm Cát Liệt Nhật",
            NameEn = "Solar Canyon",
            SubtitleVi = "Liệt Nhật Lĩnh · Khe Đá Cháy",
            SubtitleEn = "Sunburn Ridge · Scorched Gorge"
        },
        new BonfireDefinition
        {
            Id = "s2_z4_mirror_ruins",
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone4_MirrorRuins",
            PreferredWorldPosition = new Vector3(-14.0f, 13.0f, 56.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 135f,
            IsStandaloneShrine = true,
            NameVi = "Cổ Trấn Gương Đồng",
            NameEn = "Bronze Mirror Ruins",
            SubtitleVi = "Liệt Nhật Lĩnh · Đài Chiếu Quang",
            SubtitleEn = "Sunburn Ridge · Ancient Mirror Court"
        },
        new BonfireDefinition
        {
            Id = "s2_z5_dry_lakebed",
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone5_DryLakebed",
            PreferredWorldPosition = new Vector3(106.5f, 9.5f, 44.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = -135f,
            IsStandaloneShrine = true,
            NameVi = "Hồ Cạn Khô",
            NameEn = "Cracked Dry Lakebed",
            SubtitleVi = "Liệt Nhật Lĩnh · Lòng Hồ Nứt Nẻ",
            SubtitleEn = "Sunburn Ridge · Sun-Baked Basin"
        },
        new BonfireDefinition
        {
            Id = "s2_z6_sundial_summit",
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Zone6_SundialSummit",
            PreferredWorldPosition = new Vector3(-6.5f, 19.5f, 146.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 15f,
            IsStandaloneShrine = true,
            NameVi = "Thiên Đỉnh Đài",
            NameEn = "Sundial Summit",
            SubtitleVi = "Liệt Nhật Lĩnh · Bậc Thềm Nhật Quỹ",
            SubtitleEn = "Sunburn Ridge · Sundial Approach"
        },
        new BonfireDefinition
        {
            Id = S2BossDoorId,
            Region = BonfireRegion.SunburnRidge,
            SceneName = "Stage2_SunburnRidge",
            AnchorObjectName = "Portal_S2_ToLavaBossArena",
            PreferredWorldPosition = new Vector3(-5.8f, 19.5f, 194.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 35f,
            IsStandaloneShrine = true,
            IsBossDoor = true,
            NameVi = "Ngưỡng Hỏa Ngục",
            NameEn = "Crucible Threshold",
            SubtitleVi = "Liệt Nhật Lĩnh · Trước Cửa Nham Ma",
            SubtitleEn = "Sunburn Ridge · Before the Crucible"
        }
    };

    private static readonly Dictionary<string, BonfireDefinition> ById;

    static BonfireCatalog()
    {
        ById = new Dictionary<string, BonfireDefinition>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < All.Length; i++)
        {
            ById[All[i].Id] = All[i];
        }
    }

    public static bool TryGet(string id, out BonfireDefinition def)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            def = null;
            return false;
        }
        return ById.TryGetValue(id.Trim(), out def);
    }

    public static List<BonfireDefinition> GetForScene(string sceneName)
    {
        var list = new List<BonfireDefinition>();
        if (string.IsNullOrWhiteSpace(sceneName)) return list;
        for (int i = 0; i < All.Length; i++)
        {
            if (string.Equals(All[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                list.Add(All[i]);
            }
        }
        return list;
    }

    public static string GetDefaultStartBonfireIdForScene(string sceneName)
    {
        if (string.Equals(sceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase)) return DojoMasterId;
        if (string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)) return S1MasterHermitageId;
        if (string.Equals(sceneName, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase)) return S2SunGateId;
        return null;
    }

    public static string GetPreBossBonfireIdForScene(string sceneName)
    {
        if (string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)) return S1BossDoorId;
        if (string.Equals(sceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase)) return DojoMasterId;
        return S2BossDoorId;
    }
}
