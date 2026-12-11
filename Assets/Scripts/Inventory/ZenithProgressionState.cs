using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared campaign progression flags, tracked quest selection, and key story items.
/// Persists across scene transitions and serializes through ZenithSaveService.
/// </summary>
public static class ZenithProgressionState
{
    public struct KeyItemInfo
    {
        public string Id;
        public string NameVi;
        public string NameEn;
        public string TagVi;
        public string TagEn;
        public string DescVi;
        public string DescEn;
        public string LoreVi;
        public string LoreEn;
    }

    public const string QuestMainZenith = "main_zenith";
    public const string QuestSideRelics = "side_relics";
    public const string QuestSideMastery = "side_mastery";

    public const string KeyItemZenithScroll = "scroll_zenith";
    public const string KeyItemBrokenSundial = "broken_sundial";

    private static readonly KeyItemInfo[] Catalog =
    {
        new KeyItemInfo
        {
            Id = KeyItemZenithScroll,
            NameVi = "CUỘN TRÚC THIÊN ĐỈNH",
            NameEn = "ZENITH BAMBOO SCROLL",
            TagVi = "Kỳ vật  ·  Thiên văn cổ",
            TagEn = "Key Item  ·  Ancient Chronicle",
            DescVi = "Cuộn trúc Sư Phụ trao tại Trà Thất, ghi chép quỹ đạo mặt trời ngừng lặn giữa Thiên Đỉnh.",
            DescEn = "A woven bamboo scroll gifted by Master SuFu, recording the hour the sun stalled directly overhead at Zenith.",
            LoreVi = "“Khi vầng nhật đứng yên trên đỉnh trời, tán rừng còn giữ được bóng râm — nhưng tro tàn dưới đá hắc diện đã bắt đầu cựa mình. Hãy tìm cổ vật dưới tán lá trước khi bước ra khỏi bóng cây.”",
            LoreEn = "\"While the sun stands motionless overhead, only the deep canopy preserves shade—yet embers stir beneath split obsidian below. Gather the valley relics before stepping beyond the tree line.\""
        },
        new KeyItemInfo
        {
            Id = KeyItemBrokenSundial,
            NameVi = "MẢNH NHẬT QUỸ ĐỒNG",
            NameEn = "CRACKED BRONZE SUNDIAL",
            TagVi = "Kỳ vật  ·  Phong ấn cổ",
            TagEn = "Key Item  ·  Broken Seal",
            DescVi = "Mảnh nhật quỹ nứt vỡ thu được sau khi hạ Nham Ma tại Hỏa Ngục Đài, vẫn còn vương mạch lửa Thiên Đỉnh.",
            DescEn = "A fractured bronze sundial recovered from the ashes of the Magma Titan, still humming with solar fissures.",
            LoreVi = "Trên mặt đồng rạn nứt khắc ấn ký cổ xưa hơn cả kẻ canh giữ Hỏa Ngục Đài. Đường kim gãy chỉ thẳng lên dãy núi không bóng râm phía sau tán rừng.",
            LoreEn = "Etched into the cracked bronze is a seal far older than the Crucible's warden. Its broken gnomon points unwaveringly toward the shadeless ridges beyond the forest canopy."
        }
    };

    private static readonly HashSet<string> keyItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static bool IsCampaignSession { get; set; }
    public static bool HasSpokenToMasterStory { get; private set; }
    public static bool HasDefeatedLavaBoss { get; private set; }
    public static bool HasVisitedStage2 { get; private set; }
    public static bool HasExperiencedStage2Shade { get; private set; }
    public static string TrackedQuestId { get; private set; } = QuestMainZenith;
    public static IReadOnlyCollection<string> KeyItems => keyItems;
    public static IReadOnlyList<KeyItemInfo> KeyItemCatalog => Catalog;

    public static event Action OnProgressionChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemInit()
    {
        OnProgressionChanged = null;
        IsCampaignSession = false;
        Reset(notify: false);
    }

    public static void Reset(bool notify = true)
    {
        HasSpokenToMasterStory = false;
        HasDefeatedLavaBoss = false;
        HasVisitedStage2 = false;
        HasExperiencedStage2Shade = false;
        TrackedQuestId = QuestMainZenith;
        keyItems.Clear();

        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static void MarkSpokenToMasterStory(bool notify = true)
    {
        bool dirty = !HasSpokenToMasterStory;
        HasSpokenToMasterStory = true;
        if (keyItems.Add(KeyItemZenithScroll)) dirty = true;
        if (notify && dirty)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static void MarkLavaBossDefeated(bool notify = true)
    {
        bool dirty = !HasDefeatedLavaBoss;
        HasDefeatedLavaBoss = true;
        if (keyItems.Add(KeyItemBrokenSundial)) dirty = true;

        var bracer = PlayerInventoryService.FindAccessory("ember_bracer");
        if (bracer == null || !bracer.isOwned)
        {
            PlayerInventoryService.GrantLoot(
                new LootPayload
                {
                    unlockAccessoryId = "ember_bracer",
                    gold = 600,
                    stoneTier2 = 2
                },
                GameSettingsService.Data?.languageCode == "en" ? "Magma Titan Spoils" : "Chiến lợi phẩm Nham Ma",
                ChestTier.Boss);
            dirty = true;
        }

        if (notify && dirty)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static void MarkVisitedStage2(bool notify = true)
    {
        if (HasVisitedStage2) return;
        HasVisitedStage2 = true;
        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static void MarkExperiencedStage2Shade(bool notify = true)
    {
        if (HasExperiencedStage2Shade) return;
        HasExperiencedStage2Shade = true;
        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static void SetTrackedQuest(string questId, bool notify = true)
    {
        string normalized = NormalizeQuestId(questId);
        if (string.Equals(TrackedQuestId, normalized, StringComparison.Ordinal)) return;
        TrackedQuestId = normalized;
        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
    }

    public static bool GrantKeyItem(string keyItemId, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(keyItemId)) return false;
        if (!keyItems.Add(keyItemId.Trim())) return false;
        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
        return true;
    }

    public static bool HasKeyItem(string keyItemId)
    {
        return !string.IsNullOrWhiteSpace(keyItemId) && keyItems.Contains(keyItemId.Trim());
    }

    public static bool TryGetKeyItemInfo(string keyItemId, out KeyItemInfo info)
    {
        if (!string.IsNullOrWhiteSpace(keyItemId))
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (string.Equals(Catalog[i].Id, keyItemId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    info = Catalog[i];
                    return true;
                }
            }
        }
        info = default;
        return false;
    }

    public static string NormalizeQuestId(string questId)
    {
        if (string.Equals(questId, QuestSideRelics, StringComparison.OrdinalIgnoreCase)) return QuestSideRelics;
        if (string.Equals(questId, QuestSideMastery, StringComparison.OrdinalIgnoreCase)) return QuestSideMastery;
        return QuestMainZenith;
    }

    public static void ExportTo(ZenithSaveData data)
    {
        if (data == null) return;
        data.hasSpokenToMasterStory = HasSpokenToMasterStory;
        data.hasDefeatedLavaBoss = HasDefeatedLavaBoss;
        data.hasVisitedStage2 = HasVisitedStage2;
        data.hasExperiencedStage2Shade = HasExperiencedStage2Shade;
        data.trackedQuestId = NormalizeQuestId(TrackedQuestId);
        data.keyItemIds = new List<string>(keyItems);
    }

    public static void ImportFrom(ZenithSaveData data, bool notify = true)
    {
        if (data == null)
        {
            Reset(notify);
            return;
        }

        HasSpokenToMasterStory = data.hasSpokenToMasterStory;
        HasDefeatedLavaBoss = data.hasDefeatedLavaBoss;
        HasVisitedStage2 = data.hasVisitedStage2;
        HasExperiencedStage2Shade = data.hasExperiencedStage2Shade;
        TrackedQuestId = NormalizeQuestId(data.trackedQuestId);

        keyItems.Clear();
        if (data.keyItemIds != null)
        {
            for (int i = 0; i < data.keyItemIds.Count; i++)
            {
                string id = data.keyItemIds[i];
                if (!string.IsNullOrWhiteSpace(id))
                {
                    keyItems.Add(id.Trim());
                }
            }
        }

        if (notify)
        {
            OnProgressionChanged?.Invoke();
        }
    }
}
