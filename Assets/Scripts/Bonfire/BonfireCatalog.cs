using System;
using System.Collections.Generic;
using UnityEngine;

public enum BonfireRegion
{
    MasterSanctum = 0,
    MountainForest = 1,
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
/// Checkpoints in the training dojo and mountain forest.
/// All player-facing names are spoiler-free and never expose internal stage numbers.
/// </summary>
public static class BonfireCatalog
{
    public const string DojoMasterId = "dojo_master";
    public const string S1MasterHermitageId = "s1_master_hermitage";
    public const string S1BossDoorId = "s1_boss_door";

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
            AnchorObjectName = "POI4_WestGrottoShrine",
            PreferredWorldPosition = new Vector3(-164.1f, -0.42f, -72.8f),
            UsePreferredWorldPosition = true,
            FacingYaw = 45f,
            IsStandaloneShrine = true,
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
            PreferredWorldPosition = new Vector3(-2.5f, 22.0f, 149.5f),
            UsePreferredWorldPosition = true,
            FacingYaw = 0f,
            IsStandaloneShrine = true,
            IsBossDoor = true,
            NameVi = "Biên Giới Hỏa Ngục · Sơn Đỉnh",
            NameEn = "Crucible Gate · Summit",
            SubtitleVi = "Thương Sơn Lâm · Trước Cửa Hỏa Ngục",
            SubtitleEn = "Mountain Forest · Before the Crucible"
        },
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
        return null;
    }

    public static string GetPreBossBonfireIdForScene(string sceneName)
    {
        if (string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)) return S1BossDoorId;
        if (string.Equals(sceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase)) return DojoMasterId;
        return null;
    }
}
