using System;
using System.Collections.Generic;
using UnityEngine;

public enum ChestTier
{
    Common = 0,
    Rare = 1,
    Boss = 2
}

[Serializable]
public struct LootPayload
{
    public int gold;
    public int stoneTier1;
    public int stoneTier2;
    public int stoneTier3;
    public int herbalPoultice;
    public int focusTea;
    public int ironSkinTonic;
    public int throwingKunai;
    public string unlockAccessoryId;
}

public sealed class LootGrantSummary
{
    public string SourceTitle;
    public ChestTier Tier;
    public int GoldAdded;
    public int StoneTier1Added;
    public int StoneTier2Added;
    public int StoneTier3Added;
    public readonly List<(int SlotIndex, string Name, int Added, int Overflow)> Consumables = new List<(int, string, int, int)>();
    public string UnlockedAccessoryId;
    public string UnlockedAccessoryName;
    public string UnlockedAccessorySlotTag;
    public int UnlockedAccessoryLevel;
    public string UnlockedAccessoryStat1;
    public string UnlockedAccessoryStat2;
    public Sprite UnlockedAccessoryArt;
    public bool ConvertedDuplicateAccessory;
    public string DuplicateAccessoryName;
    public int DuplicateBonusGold;
}

/// <summary>
/// Aggregated dual-stat modifiers and Tier 1 / Tier 2 passive flags from all currently
/// owned & equipped accessories (max 2). When nothing is equipped, every multiplier is 1
/// and every additive/flag field is 0/false so baseline combat numbers stay exact.
/// </summary>
public struct AccessoryCombatModifiers
{
    // Dual numeric stats (base + level * perLevel)
    public float DamageBonusPct;             // jade_pendant s1 + thunder_ring s2
    public float PostureBreakBonusPct;       // jade_pendant s2
    public float ParryPostureBonusPct;       // ember_bracer s1
    public float DamageMitigationPct;        // ember_bracer s2 (capped at 65%)
    public float StructureRecoveryBonusPct;  // tiger_beads s1
    public float BonusMaxHP;                 // tiger_beads s2 + iron_gourd s2
    public float AvoidCounterBonusPct;       // void_sigil s1
    public float CritChancePct;              // void_sigil s2 (capped at 85%)
    public float AttackSpeedBonusPct;        // thunder_ring s1
    public float GuardStructureLossRedPct;   // iron_gourd s1 (capped at 70%)
    public float SunResistancePct;           // jade_sun_fan s1 (capped at 60%)

    // 16 Tiered Passives (Tier 1 & Tier 2 across 8 accessories)
    public bool JadeTier1NormalFinisherDmg;  // Thanh Tam Quyet (Lv1): +12% light, +20% finisher dmg
    public bool JadeTier2FinisherStructure;  // Tinh Khi Quy Nguyen (Lv5): finisher restores 14 Structure
    public bool EmberTier1ParryPosture;      // Hoa An Chan (Lv1): Parry deals +12 bonus Structure dmg
    public bool EmberTier2FireCounter;       // Liet Diem Phan Kich (Lv5): first hit after Parry +30% fire dmg + VFX
    public bool TigerTier1FasterRegenDelay;  // Ho Phach Ho The (Lv2): -35% Structure regen delay
    public bool TigerTier2HighStructShield;  // Bach Ho Tran Tam (Lv6): >=80% Structure grants 3s -35% dmg shield (10s CD)
    public bool VoidTier1AvoidCounterDmg;    // Vo Anh Bo (Lv3): +25% dmg while Avoid counter window is active
    public bool VoidTier2AfterimageSlow;     // Hu Khong Tram (Lv8): Avoid slows attacker tempo (0.60x for 2.2s) + afterimage
    public bool ThunderTier1LightComboSpeed; // Loi Dong (Lv2): +8% extra speed during 5-hit light combo
    public bool ThunderTier2FifthHitShock;   // Kinh Loi Tich Tu (Lv6): 5th light hit triggers 3.2m AoE shockwave
    public bool IronTier1GuardLossReduction; // Bat Dong Son (Lv2): extra 20% Structure loss reduction while guarding
    public bool IronTier2HeavyGuardReflect;  // Thiet Moc Phan Chan (Lv7): block heavy -> no knockback + reflect 15% Structure
    public bool JadeFanTier1ParryCool;       // Thanh Phong Phat (Lv2): Parry/Avoid extra -10 Sunburn (-25 total) & 2.2s pause
    public bool JadeFanTier2FrostShock;      // Han Suong Phan Chan (Lv6): Parry in Scorched Edge emits 3.5m frost shock (25 HP + 28 TT)
    public bool SolarRingTier1ScorchedBoost; // Liet Duong Kinh (Lv2): Scorched Edge buffs upgraded to +25% dmg / +20% posture
    public bool SolarRingTier2SunburnRecovery; // Thien Dinh Bat Diet (Lv7): Sunburned duration 2.5s; exit grants 3s Cooled + 20 HP

    public float DamageMultiplier => 1f + DamageBonusPct * 0.01f;
    public float PostureBreakMultiplier => 1f + PostureBreakBonusPct * 0.01f;
    public float ParryPostureMultiplier => 1f + ParryPostureBonusPct * 0.01f;
    public float IncomingDamageMultiplier => 1f - Mathf.Clamp(DamageMitigationPct, 0f, 65f) * 0.01f;
    public float StructureRecoveryMultiplier => 1f + StructureRecoveryBonusPct * 0.01f;
    public float StructureRecoveryDelayMultiplier => TigerTier1FasterRegenDelay ? 0.65f : 1f;
    public float AvoidCounterDamageMultiplier => 1f + AvoidCounterBonusPct * 0.01f + (VoidTier1AvoidCounterDmg ? 0.25f : 0f);
    public float AttackSpeedMultiplier => 1f + AttackSpeedBonusPct * 0.01f;
    public float SunGainMultiplier => 1f - Mathf.Clamp(SunResistancePct, 0f, 60f) * 0.01f;
    public float GuardStructureLossMultiplier
    {
        get
        {
            float baseMul = 1f - Mathf.Clamp(GuardStructureLossRedPct, 0f, 70f) * 0.01f;
            return IronTier1GuardLossReduction ? baseMul * 0.80f : baseMul;
        }
    }

    public bool HasAnyBonus =>
        DamageBonusPct > 0f || PostureBreakBonusPct > 0f || ParryPostureBonusPct > 0f ||
        DamageMitigationPct > 0f || StructureRecoveryBonusPct > 0f || BonusMaxHP > 0f ||
        AvoidCounterBonusPct > 0f || CritChancePct > 0f || AttackSpeedBonusPct > 0f ||
        GuardStructureLossRedPct > 0f || SunResistancePct > 0f || HasAnyPassive;

    public bool HasAnyPassive =>
        JadeTier1NormalFinisherDmg || JadeTier2FinisherStructure ||
        EmberTier1ParryPosture || EmberTier2FireCounter ||
        TigerTier1FasterRegenDelay || TigerTier2HighStructShield ||
        VoidTier1AvoidCounterDmg || VoidTier2AfterimageSlow ||
        ThunderTier1LightComboSpeed || ThunderTier2FifthHitShock ||
        IronTier1GuardLossReduction || IronTier2HeavyGuardReflect ||
        JadeFanTier1ParryCool || JadeFanTier2FrostShock ||
        SolarRingTier1ScorchedBoost || SolarRingTier2SunburnRecovery;

    public List<string> GetActivePassiveNames()
    {
        var list = new List<string>(4);
        if (JadeTier1NormalFinisherDmg) list.Add("Thanh Tâm Quyết");
        if (JadeTier2FinisherStructure) list.Add("Tịnh Khí Quy Nguyên");
        if (EmberTier1ParryPosture) list.Add("Hỏa Ấn Chấn");
        if (EmberTier2FireCounter) list.Add("Liệt Diễm Phản Kích");
        if (TigerTier1FasterRegenDelay) list.Add("Hổ Phách Hộ Thể");
        if (TigerTier2HighStructShield) list.Add("Bạch Hổ Trấn Tâm");
        if (VoidTier1AvoidCounterDmg) list.Add("Vô Ảnh Bộ");
        if (VoidTier2AfterimageSlow) list.Add("Hư Không Trạm");
        if (ThunderTier1LightComboSpeed) list.Add("Lôi Động");
        if (ThunderTier2FifthHitShock) list.Add("Kinh Lôi Tích Tụ");
        if (IronTier1GuardLossReduction) list.Add("Bất Động Sơn");
        if (IronTier2HeavyGuardReflect) list.Add("Thiết Mộc Phản Chấn");
        if (JadeFanTier1ParryCool) list.Add("Thanh Phong Phất");
        if (JadeFanTier2FrostShock) list.Add("Hàn Sương Phản Chấn");
        if (SolarRingTier1ScorchedBoost) list.Add("Liệt Dương Kình");
        if (SolarRingTier2SunburnRecovery) list.Add("Thiên Đỉnh Bất Diệt");
        return list;
    }
}

/// <summary>
/// Shared session-scoped runtime inventory for Zenith.
/// Persists across scene transitions (ZenithUnity <-> LavaBossArena) and resets cleanly
/// whenever Play Mode starts or ResetToDefaults() is called.
/// </summary>
public static class PlayerInventoryService
{
    public const int MaxEquippedAccessories = 2;
    public const int ConsumableSlotCount = 4;

    public const int DuplicateAccessoryGoldBonus = 500;
    public const int DuplicateAccessoryTier1Bonus = 4;
    public const int DuplicateAccessoryTier2Bonus = 2;

    private static bool initialized;
    private static int gold;
    private static int stoneTier1;
    private static int stoneTier2;
    private static int stoneTier3;
    private static PlayerController.ItemSlot[] consumables;
    private static readonly List<AccessoryUpgradeUI.AccessoryEntry> accessories = new List<AccessoryUpgradeUI.AccessoryEntry>(8);
    private static readonly HashSet<string> openedChestIds = new HashSet<string>(StringComparer.Ordinal);
    private static readonly Sprite[] cachedAccessoryArtworks = new Sprite[8];

    public static event Action OnInventoryChanged;
    public static event Action<LootGrantSummary> OnLootGranted;

    public static int Gold { get { EnsureInitialized(); return gold; } }
    public static int StoneTier1 { get { EnsureInitialized(); return stoneTier1; } }
    public static int StoneTier2 { get { EnsureInitialized(); return stoneTier2; } }
    public static int StoneTier3 { get { EnsureInitialized(); return stoneTier3; } }
    public static IReadOnlyList<AccessoryUpgradeUI.AccessoryEntry> Accessories { get { EnsureInitialized(); return accessories; } }
    public static int OpenedChestCount { get { EnsureInitialized(); return openedChestIds.Count; } }

    public static int EquippedCount
    {
        get
        {
            EnsureInitialized();
            int count = 0;
            for (int i = 0; i < accessories.Count; i++)
            {
                if (accessories[i].isOwned && accessories[i].isEquipped) count++;
            }
            return count;
        }
    }

    public static int OwnedAccessoryCount
    {
        get
        {
            EnsureInitialized();
            int count = 0;
            for (int i = 0; i < accessories.Count; i++)
            {
                if (accessories[i].isOwned) count++;
            }
            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemInit()
    {
        OnInventoryChanged = null;
        OnLootGranted = null;
        Array.Clear(cachedAccessoryArtworks, 0, cachedAccessoryArtworks.Length);
        initialized = false;
        ResetToDefaults(notify: false);
    }

    private static void EnsureInitialized()
    {
        if (!initialized) ResetToDefaults(notify: false);
    }

    public static void ResetToDefaults(bool notify = true)
    {
        initialized = true;
        openedChestIds.Clear();

        gold = 5000;
        stoneTier1 = 8;
        stoneTier2 = 2;
        stoneTier3 = 0;

        consumables = new PlayerController.ItemSlot[]
        {
            new PlayerController.ItemSlot { ActionName = "Item1", DisplayName = "Herbal Poultice", Description = "Hồi 35 Tư Thế & 25 Sinh Lực", Count = 3, MaxCount = 6 },
            new PlayerController.ItemSlot { ActionName = "Item2", DisplayName = "Focus Tea",       Description = "Hồi toàn bộ hồi chiêu võ học", Count = 2, MaxCount = 5 },
            new PlayerController.ItemSlot { ActionName = "Item3", DisplayName = "Iron Skin Tonic", Description = "Bất tử 1.5 giây",              Count = 2, MaxCount = 5 },
            new PlayerController.ItemSlot { ActionName = "Item4", DisplayName = "Throwing Kunai",  Description = "Phi tiêu phá thế tầm 10m",     Count = 3, MaxCount = 8 }
        };

        BuildAccessoriesCatalog(ownStarters: true);

        if (notify) OnInventoryChanged?.Invoke();
    }

    public static void ResetForNewCampaign(bool notify = true)
    {
        initialized = true;
        openedChestIds.Clear();

        gold = 350;
        stoneTier1 = 2;
        stoneTier2 = 0;
        stoneTier3 = 0;

        consumables = new PlayerController.ItemSlot[]
        {
            new PlayerController.ItemSlot { ActionName = "Item1", DisplayName = "Herbal Poultice", Description = "Hồi 35 Tư Thế & 25 Sinh Lực", Count = 2, MaxCount = 6 },
            new PlayerController.ItemSlot { ActionName = "Item2", DisplayName = "Focus Tea",       Description = "Hồi toàn bộ hồi chiêu võ học", Count = 1, MaxCount = 5 },
            new PlayerController.ItemSlot { ActionName = "Item3", DisplayName = "Iron Skin Tonic", Description = "Bất tử 1.5 giây",              Count = 1, MaxCount = 5 },
            new PlayerController.ItemSlot { ActionName = "Item4", DisplayName = "Throwing Kunai",  Description = "Phi tiêu phá thế tầm 10m",     Count = 2, MaxCount = 8 }
        };

        BuildAccessoriesCatalog(ownStarters: false);

        if (notify) OnInventoryChanged?.Invoke();
    }

    private static void BuildAccessoriesCatalog(bool ownStarters)
    {
        accessories.Clear();
        // When ownStarters is true (unit test defaults), 2 starter accessories begin owned;
        // in campaign mode (ownStarters == false), the disciple begins empty-handed with 0 relics.
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "jade_pendant", name = "NGỌC BỘI THANH TÂM", slotTag = "Phụ kiện  •  Tâm pháp",
            artwork = cachedAccessoryArtworks[0], isOwned = ownStarters, isEquipped = false,
            description = "Miếng ngọc cổ khắc ấn chú tĩnh tâm, giúp người luyện võ giữ hơi thở trầm ổn và tối ưu nhịp ra chiêu trong liên hoàn quyền cước.",
            passiveUnlockLevel = 1,
            passiveTitle = "Thanh Tâm Quyết",
            passiveNote = "Gia tăng trực tiếp uy lực của chuỗi đòn đánh thường (+12%) và đòn kết liễu (+20%).",
            tier2UnlockLevel = 5,
            tier2Title = "Tịnh Khí Quy Nguyên",
            tier2Note = "Mỗi đòn kết liễu chuẩn xác hồi lại 14 Tư Thế.",
            stat1Label = "Sát thương", stat1Base = 10f, stat1PerLevel = 4f, stat1Suffix = "%",
            stat2Label = "Phá giáp", stat2Base = 6f, stat2PerLevel = 2.5f, stat2Suffix = "%",
            level = 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "ember_bracer", name = "HỘ UYỂN HỎA ẤN", slotTag = "Phụ kiện  •  Phản đòn",
            artwork = cachedAccessoryArtworks[1], isOwned = ownStarters, isEquipped = false,
            description = "Bọc cổ tay tôi từ tro tàn núi lửa, tích tụ hỏa kình tại khớp tay để chấn lùi đối thủ ngay khoảnh khắc giao phong.",
            passiveUnlockLevel = 1,
            passiveTitle = "Hỏa Ấn Chấn",
            passiveNote = "Đòn đỡ gạt chuẩn xác (Parry) gây thêm 12 sát thương Tư Thế lên kẻ địch.",
            tier2UnlockLevel = 5,
            tier2Title = "Liệt Diễm Phản Kích",
            tier2Note = "Sau khi Parry thành công, đòn phản công đầu tiên được cường hóa +30% hỏa sát.",
            stat1Label = "Phản đòn", stat1Base = 15f, stat1PerLevel = 6f, stat1Suffix = "%",
            stat2Label = "Kháng đòn", stat2Base = 8f, stat2PerLevel = 3f, stat2Suffix = "%",
            level = ownStarters ? 1 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "tiger_beads", name = "CHUỖI HẠT BẠCH HỔ", slotTag = "Phụ kiện  •  Hộ thân",
            artwork = cachedAccessoryArtworks[2], isOwned = false, isEquipped = false,
            description = "Tràng hạt gỗ trầm ngâm linh dược nhiều năm, giúp điều hòa khí huyết và nhanh chóng lấy lại thăng bằng sau va chạm.",
            passiveUnlockLevel = 2,
            passiveTitle = "Hổ Phách Hộ Thể",
            passiveNote = "Rút ngắn 35% thời gian chờ hồi phục Tư Thế (Structure) khi không bị trúng đòn.",
            tier2UnlockLevel = 6,
            tier2Title = "Bạch Hổ Trấn Tâm",
            tier2Note = "Khi Tư Thế vượt ngưỡng 80%, tự động giảm 35% sát thương nhận vào trong 3 giây (hồi 10s).",
            stat1Label = "Hồi Tư Thế", stat1Base = 8f, stat1PerLevel = 3.5f, stat1Suffix = "%",
            stat2Label = "Sinh lực", stat2Base = 20f, stat2PerLevel = 12f, stat2Suffix = "",
            level = ownStarters ? 2 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "void_sigil", name = "ẤN KÝ VÔ CỰC", slotTag = "Phụ kiện  •  Thân pháp",
            artwork = cachedAccessoryArtworks[3], isOwned = false, isEquipped = false,
            description = "Ấn ký cổ truyền của Sư phụ, giúp thân pháp nhẹ tựa hồng mao để luồn lách và tung đòn phản công chớp nhoáng.",
            passiveUnlockLevel = 3,
            passiveTitle = "Vô Ảnh Bộ",
            passiveNote = "Tăng thêm 25% sát thương đòn phản kích ngay sau khi né đòn (Avoid) thành công.",
            tier2UnlockLevel = 8,
            tier2Title = "Hư Không Trạm",
            tier2Note = "Né đòn hoàn hảo (Avoid) để lại tàn ảnh làm chậm 40% nhịp đánh kế tiếp của địch trong 2.2s.",
            stat1Label = "Phản kích", stat1Base = 12f, stat1PerLevel = 5f, stat1Suffix = "%",
            stat2Label = "Bạo kích", stat2Base = 5f, stat2PerLevel = 2f, stat2Suffix = "%",
            level = ownStarters ? 6 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "thunder_ring", name = "NHẪN LÔI ĐÌNH", slotTag = "Phụ kiện  •  Tốc độ",
            artwork = cachedAccessoryArtworks[4], isOwned = false, isEquipped = false,
            description = "Nhẫn đồng khắc vân sấm, kích thích kinh mạch giúp tốc độ xuất chiêu nhanh và dứt khoát hơn.",
            passiveUnlockLevel = 2,
            passiveTitle = "Lôi Động",
            passiveNote = "Tăng thêm 8% tốc độ vung đòn trong chuỗi liên hoàn 5-hit.",
            tier2UnlockLevel = 6,
            tier2Title = "Kinh Lôi Tích Tụ",
            tier2Note = "Đòn thứ 5 của chuỗi đánh nhẹ gây thêm chấn động diện hẹp (3.2m).",
            stat1Label = "Tốc đánh", stat1Base = 4f, stat1PerLevel = 2f, stat1Suffix = "%",
            stat2Label = "Sát thương", stat2Base = 6f, stat2PerLevel = 3f, stat2Suffix = "%",
            level = ownStarters ? 2 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "iron_gourd", name = "HỒ LÔ THIẾT MỘC", slotTag = "Phụ kiện  •  Bền bỉ",
            artwork = cachedAccessoryArtworks[5], isOwned = false, isEquipped = false,
            description = "Hồ lô rèn từ gỗ thiết mộc cổ thụ, giúp giảm hao tổn Tư Thế khi đỡ các đòn đánh nặng từ Boss.",
            passiveUnlockLevel = 2,
            passiveTitle = "Bất Động Sơn",
            passiveNote = "Giảm thêm 20% lượng Tư Thế bị mất khi giữ thế thủ (Guard).",
            tier2UnlockLevel = 7,
            tier2Title = "Thiết Mộc Phản Chấn",
            tier2Note = "Đỡ đòn nặng không bị đẩy lùi và phản lại 15% sát thương Tư Thế.",
            stat1Label = "Giảm phá thế", stat1Base = 10f, stat1PerLevel = 4f, stat1Suffix = "%",
            stat2Label = "Sinh lực", stat2Base = 30f, stat2PerLevel = 15f, stat2Suffix = "",
            level = ownStarters ? 4 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "jade_sun_fan", name = "QUẠT NGỌC TỊ HỎA", slotTag = "Phụ kiện  •  Tị Hỏa",
            artwork = cachedAccessoryArtworks[6], isOwned = false, isEquipped = false,
            description = "Chiếc quạt gấp chạm từ ngọc bích hàn tuyền và đồng cổ, tỏa luồng thanh phong dịu nắng giúp người luyện võ giữ hơi thở tỉnh táo giữa hẻm núi Xích Nhật.",
            passiveUnlockLevel = 2,
            passiveTitle = "Thanh Phong Phất",
            passiveNote = "Perfect Parry và Avoid dưới nắng xả thêm +10 Nhật Chước (tổng -25) và kéo dài thời gian ngưng nhiệt lên 2.2s.",
            tier2UnlockLevel = 6,
            tier2Title = "Hàn Sương Phản Chấn",
            tier2Note = "Khi ở tầng Dương Khí (Scorched Edge), Perfect Parry phóng xung sóng sương 3.5m gây 25 HP + 28 TT lên kẻ địch xung quanh.",
            stat1Label = "Kháng nắng", stat1Base = 20f, stat1PerLevel = 4f, stat1Suffix = "%",
            stat2Label = "Hồi Tư Thế", stat2Base = 6f, stat2PerLevel = 3f, stat2Suffix = "%",
            level = ownStarters ? 2 : 0, maxLevel = 9
        });
        accessories.Add(new AccessoryUpgradeUI.AccessoryEntry
        {
            id = "solar_crown_ring", name = "NHẬT LUÂN KHUYÊN", slotTag = "Phụ kiện  •  Liệt Dương",
            artwork = cachedAccessoryArtworks[7], isOwned = false, isEquipped = false,
            description = "Chiếc vòng cổ rèn từ hắc đồng khắc hào quang mặt trời tại Thiên Đỉnh Đài, biến sức nóng thiêu đốt thành liệt kình công phá phòng tuyến địch.",
            passiveUnlockLevel = 2,
            passiveTitle = "Liệt Dương Kình",
            passiveNote = "Cường hóa Dương Khí (Scorched Edge) từ +15% -> +25% sát thương và +10% -> +20% phá Tư Thế.",
            tier2UnlockLevel = 7,
            tier2Title = "Thiên Đỉnh Bất Diệt",
            tier2Note = "Giảm thời lượng Cháy Nắng xuống 2.5s; khi thoát Cháy Nắng tự kích hoạt Thanh Lương 3.0s và hồi 20 Sinh lực.",
            stat1Label = "Sát thương", stat1Base = 8f, stat1PerLevel = 3.5f, stat1Suffix = "%",
            stat2Label = "Phá giáp", stat2Base = 8f, stat2PerLevel = 3f, stat2Suffix = "%",
            level = ownStarters ? 3 : 0, maxLevel = 9
        });
    }

    public static void ExportSaveState(ZenithSaveData data)
    {
        if (data == null) return;
        EnsureInitialized();

        data.gold = gold;
        data.stoneTier1 = stoneTier1;
        data.stoneTier2 = stoneTier2;
        data.stoneTier3 = stoneTier3;

        data.consumableCounts = new int[ConsumableSlotCount];
        for (int i = 0; i < ConsumableSlotCount && i < consumables.Length; i++)
        {
            data.consumableCounts[i] = consumables[i].Count;
        }

        data.accessories = new List<SavedAccessoryState>(accessories.Count);
        for (int i = 0; i < accessories.Count; i++)
        {
            var a = accessories[i];
            data.accessories.Add(new SavedAccessoryState
            {
                id = a.id,
                isOwned = a.isOwned,
                isEquipped = a.isEquipped,
                level = a.level
            });
        }

        data.openedChestIds = new List<string>(openedChestIds);
    }

    public static void ApplySaveState(ZenithSaveData data, bool notify = true)
    {
        if (data == null) return;
        ResetForNewCampaign(notify: false);

        gold = Mathf.Max(0, data.gold);
        stoneTier1 = Mathf.Max(0, data.stoneTier1);
        stoneTier2 = Mathf.Max(0, data.stoneTier2);
        stoneTier3 = Mathf.Max(0, data.stoneTier3);

        if (data.consumableCounts != null)
        {
            for (int i = 0; i < ConsumableSlotCount && i < consumables.Length && i < data.consumableCounts.Length; i++)
            {
                consumables[i].Count = Mathf.Clamp(data.consumableCounts[i], 0, consumables[i].MaxCount);
            }
        }

        if (data.accessories != null)
        {
            int equipped = 0;
            for (int i = 0; i < data.accessories.Count; i++)
            {
                var saved = data.accessories[i];
                if (saved == null || string.IsNullOrEmpty(saved.id)) continue;
                var entry = FindAccessory(saved.id);
                if (entry == null) continue;
                entry.isOwned = saved.isOwned;
                entry.level = Mathf.Clamp(saved.level, 0, entry.maxLevel);
                bool canEquip = entry.isOwned && saved.isEquipped && equipped < MaxEquippedAccessories;
                entry.isEquipped = canEquip;
                if (canEquip) equipped++;
            }
        }

        openedChestIds.Clear();
        if (data.openedChestIds != null)
        {
            for (int i = 0; i < data.openedChestIds.Count; i++)
            {
                string cid = data.openedChestIds[i];
                if (!string.IsNullOrWhiteSpace(cid))
                {
                    openedChestIds.Add(cid.Trim());
                }
            }
        }

        if (notify) OnInventoryChanged?.Invoke();
    }

    public static void RegisterAccessoryArtworks(Sprite[] artworks)
    {
        EnsureInitialized();
        if (artworks == null) return;
        int len = Mathf.Min(artworks.Length, cachedAccessoryArtworks.Length);
        for (int i = 0; i < len; i++)
        {
            if (artworks[i] != null)
            {
                cachedAccessoryArtworks[i] = artworks[i];
                if (i < accessories.Count && accessories[i].artwork == null)
                {
                    accessories[i].artwork = artworks[i];
                }
            }
        }
    }

    public static PlayerController.ItemSlot GetConsumable(int index)
    {
        EnsureInitialized();
        if (index < 0 || index >= consumables.Length) return default;
        return consumables[index];
    }

    public static bool TryConsumeItem(int index)
    {
        EnsureInitialized();
        if (index < 0 || index >= consumables.Length) return false;
        if (consumables[index].Count <= 0) return false;
        consumables[index].Count--;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public static int AddConsumable(int index, int amount, out int overflow)
    {
        EnsureInitialized();
        overflow = 0;
        if (index < 0 || index >= consumables.Length || amount <= 0) return 0;
        int before = consumables[index].Count;
        int max = consumables[index].MaxCount;
        int after = Mathf.Min(max, before + amount);
        consumables[index].Count = after;
        int added = after - before;
        overflow = amount - added;
        return added;
    }

    public static void RestockConsumables()
    {
        EnsureInitialized();
        for (int i = 0; i < consumables.Length; i++)
        {
            consumables[i].Count = consumables[i].MaxCount;
        }
        OnInventoryChanged?.Invoke();
    }

    public static AccessoryUpgradeUI.AccessoryEntry FindAccessory(string id)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < accessories.Count; i++)
        {
            if (string.Equals(accessories[i].id, id, StringComparison.OrdinalIgnoreCase))
            {
                return accessories[i];
            }
        }
        return null;
    }

    public static int FindAccessoryIndex(string id)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < accessories.Count; i++)
        {
            if (string.Equals(accessories[i].id, id, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    public static bool TryUnlockAccessory(string id, bool notify = true)
    {
        var entry = FindAccessory(id);
        if (entry == null || entry.isOwned) return false;
        entry.isOwned = true;
        if (notify) OnInventoryChanged?.Invoke();
        return true;
    }

    public static bool TryEquipAccessory(string id, out string message)
    {
        EnsureInitialized();
        var entry = FindAccessory(id);
        if (entry == null)
        {
            message = "Không tìm thấy phụ kiện.";
            return false;
        }
        if (!entry.isOwned)
        {
            message = "Chưa sở hữu — hãy mở rương để nhận.";
            return false;
        }
        if (entry.isEquipped)
        {
            message = $"{entry.name} đang được đeo.";
            return true;
        }
        if (EquippedCount >= MaxEquippedAccessories)
        {
            message = $"Đã đeo tối đa {MaxEquippedAccessories} phụ kiện — hãy tháo 1 món trước.";
            return false;
        }

        entry.isEquipped = true;
        message = $"Đã đeo {entry.name}.";
        OnInventoryChanged?.Invoke();
        return true;
    }

    public static bool TryUnequipAccessory(string id, out string message)
    {
        EnsureInitialized();
        var entry = FindAccessory(id);
        if (entry == null)
        {
            message = "Không tìm thấy phụ kiện.";
            return false;
        }
        if (!entry.isEquipped)
        {
            message = $"{entry.name} chưa được đeo.";
            return false;
        }

        entry.isEquipped = false;
        message = $"Đã tháo {entry.name}.";
        OnInventoryChanged?.Invoke();
        return true;
    }

    public static bool TryToggleEquipAccessory(string id, out string message)
    {
        var entry = FindAccessory(id);
        if (entry != null && entry.isEquipped)
        {
            return TryUnequipAccessory(id, out message);
        }
        return TryEquipAccessory(id, out message);
    }

    public static bool TryUpgradeAccessory(string id, out string message)
    {
        EnsureInitialized();
        var item = FindAccessory(id);
        if (item == null)
        {
            message = "Không tìm thấy phụ kiện.";
            return false;
        }
        if (!item.isOwned)
        {
            message = "Phụ kiện chưa mở khóa — hãy tìm trong rương.";
            return false;
        }
        if (item.level >= item.maxLevel)
        {
            message = "Đã đạt cấp tối đa.";
            return false;
        }

        AccessoryUpgradeUI.GetUpgradeCost(item.level, out int needT1, out int needT2, out int needT3, out int needGold);
        if (stoneTier1 < needT1 || stoneTier2 < needT2 || stoneTier3 < needT3 || gold < needGold)
        {
            message = "Chưa đủ đá nguyên liệu hoặc vàng.";
            return false;
        }

        stoneTier1 -= needT1;
        stoneTier2 -= needT2;
        stoneTier3 -= needT3;
        gold -= needGold;
        item.level++;
        message = $"{item.name} đã tăng lên cấp {item.level}.";
        OnInventoryChanged?.Invoke();
        return true;
    }

    public static bool TrySpendGold(int amount)
    {
        EnsureInitialized();
        if (amount < 0 || gold < amount) return false;
        if (amount == 0) return true;
        gold -= amount;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public static void SetAccessoryLevelForTests(string id, int level)
    {
        var item = FindAccessory(id);
        if (item == null) return;
        item.level = Mathf.Clamp(level, 0, item.maxLevel);
        OnInventoryChanged?.Invoke();
    }

    public static void AddResources(int addGold, int addT1 = 0, int addT2 = 0, int addT3 = 0)
    {
        EnsureInitialized();
        gold = Mathf.Max(0, gold + addGold);
        stoneTier1 = Mathf.Max(0, stoneTier1 + addT1);
        stoneTier2 = Mathf.Max(0, stoneTier2 + addT2);
        stoneTier3 = Mathf.Max(0, stoneTier3 + addT3);
        OnInventoryChanged?.Invoke();
    }

    public static bool IsChestOpened(string chestId)
    {
        EnsureInitialized();
        return !string.IsNullOrEmpty(chestId) && openedChestIds.Contains(chestId);
    }

    public static void MarkChestOpened(string chestId)
    {
        EnsureInitialized();
        if (!string.IsNullOrEmpty(chestId)) openedChestIds.Add(chestId);
    }

    public static LootGrantSummary GrantLoot(LootPayload payload, string sourceTitle, ChestTier tier)
    {
        EnsureInitialized();
        var summary = new LootGrantSummary
        {
            SourceTitle = string.IsNullOrEmpty(sourceTitle) ? "Rương kho báu" : sourceTitle,
            Tier = tier
        };

        if (payload.gold > 0) { gold += payload.gold; summary.GoldAdded += payload.gold; }
        if (payload.stoneTier1 > 0) { stoneTier1 += payload.stoneTier1; summary.StoneTier1Added += payload.stoneTier1; }
        if (payload.stoneTier2 > 0) { stoneTier2 += payload.stoneTier2; summary.StoneTier2Added += payload.stoneTier2; }
        if (payload.stoneTier3 > 0) { stoneTier3 += payload.stoneTier3; summary.StoneTier3Added += payload.stoneTier3; }

        TryAddConsumableToSummary(summary, 0, payload.herbalPoultice);
        TryAddConsumableToSummary(summary, 1, payload.focusTea);
        TryAddConsumableToSummary(summary, 2, payload.ironSkinTonic);
        TryAddConsumableToSummary(summary, 3, payload.throwingKunai);

        if (!string.IsNullOrWhiteSpace(payload.unlockAccessoryId))
        {
            string accId = payload.unlockAccessoryId.Trim();
            var acc = FindAccessory(accId);
            if (acc != null)
            {
                if (!acc.isOwned)
                {
                    acc.isOwned = true;
                    summary.UnlockedAccessoryId = acc.id;
                    summary.UnlockedAccessoryName = acc.name;
                    summary.UnlockedAccessorySlotTag = acc.slotTag;
                    summary.UnlockedAccessoryLevel = acc.level;
                    float s1 = acc.stat1Base + acc.level * acc.stat1PerLevel;
                    float s2 = acc.stat2Base + acc.level * acc.stat2PerLevel;
                    summary.UnlockedAccessoryStat1 = $"{acc.stat1Label} +{FormatStatValue(s1)}{acc.stat1Suffix}";
                    summary.UnlockedAccessoryStat2 = $"{acc.stat2Label} +{FormatStatValue(s2)}{acc.stat2Suffix}";
                    summary.UnlockedAccessoryArt = acc.artwork != null ? acc.artwork : acc.icon;
                }
                else
                {
                    gold += DuplicateAccessoryGoldBonus;
                    stoneTier1 += DuplicateAccessoryTier1Bonus;
                    stoneTier2 += DuplicateAccessoryTier2Bonus;
                    summary.GoldAdded += DuplicateAccessoryGoldBonus;
                    summary.StoneTier1Added += DuplicateAccessoryTier1Bonus;
                    summary.StoneTier2Added += DuplicateAccessoryTier2Bonus;
                    summary.ConvertedDuplicateAccessory = true;
                    summary.DuplicateAccessoryName = acc.name;
                    summary.DuplicateBonusGold = DuplicateAccessoryGoldBonus;
                }
            }
        }

        OnInventoryChanged?.Invoke();
        OnLootGranted?.Invoke(summary);
        return summary;
    }

    private static void TryAddConsumableToSummary(LootGrantSummary summary, int slotIndex, int amount)
    {
        if (amount <= 0) return;
        int added = AddConsumable(slotIndex, amount, out int overflow);
        summary.Consumables.Add((slotIndex, consumables[slotIndex].DisplayName, added, overflow));
    }

    private static string FormatStatValue(float v) =>
        Mathf.Abs(v - Mathf.Round(v)) < 0.05f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0");

    public static AccessoryCombatModifiers GetCombatModifiers()
    {
        EnsureInitialized();
        var mods = new AccessoryCombatModifiers();

        for (int i = 0; i < accessories.Count; i++)
        {
            var a = accessories[i];
            if (!a.isOwned || !a.isEquipped) continue;

            float s1 = a.stat1Base + a.level * a.stat1PerLevel;
            float s2 = a.stat2Base + a.level * a.stat2PerLevel;
            bool t1 = a.level >= a.passiveUnlockLevel;
            bool t2 = a.level >= a.tier2UnlockLevel;

            switch (a.id)
            {
                case "jade_pendant":
                    mods.DamageBonusPct += s1;
                    mods.PostureBreakBonusPct += s2;
                    mods.JadeTier1NormalFinisherDmg |= t1;
                    mods.JadeTier2FinisherStructure |= t2;
                    break;
                case "ember_bracer":
                    mods.ParryPostureBonusPct += s1;
                    mods.DamageMitigationPct += s2;
                    mods.EmberTier1ParryPosture |= t1;
                    mods.EmberTier2FireCounter |= t2;
                    break;
                case "tiger_beads":
                    mods.StructureRecoveryBonusPct += s1;
                    mods.BonusMaxHP += s2;
                    mods.TigerTier1FasterRegenDelay |= t1;
                    mods.TigerTier2HighStructShield |= t2;
                    break;
                case "void_sigil":
                    mods.AvoidCounterBonusPct += s1;
                    mods.CritChancePct += s2;
                    mods.VoidTier1AvoidCounterDmg |= t1;
                    mods.VoidTier2AfterimageSlow |= t2;
                    break;
                case "thunder_ring":
                    mods.AttackSpeedBonusPct += s1;
                    mods.DamageBonusPct += s2;
                    mods.ThunderTier1LightComboSpeed |= t1;
                    mods.ThunderTier2FifthHitShock |= t2;
                    break;
                case "iron_gourd":
                    mods.GuardStructureLossRedPct += s1;
                    mods.BonusMaxHP += s2;
                    mods.IronTier1GuardLossReduction |= t1;
                    mods.IronTier2HeavyGuardReflect |= t2;
                    break;
                case "jade_sun_fan":
                    mods.SunResistancePct += s1;
                    mods.StructureRecoveryBonusPct += s2;
                    mods.JadeFanTier1ParryCool |= t1;
                    mods.JadeFanTier2FrostShock |= t2;
                    break;
                case "solar_crown_ring":
                    mods.DamageBonusPct += s1;
                    mods.PostureBreakBonusPct += s2;
                    mods.SolarRingTier1ScorchedBoost |= t1;
                    mods.SolarRingTier2SunburnRecovery |= t2;
                    break;
            }
        }

        mods.DamageMitigationPct = Mathf.Clamp(mods.DamageMitigationPct, 0f, 65f);
        mods.CritChancePct = Mathf.Clamp(mods.CritChancePct, 0f, 85f);
        mods.GuardStructureLossRedPct = Mathf.Clamp(mods.GuardStructureLossRedPct, 0f, 70f);
        mods.SunResistancePct = Mathf.Clamp(mods.SunResistancePct, 0f, 60f);
        return mods;
    }

    public static string GetTierLabel(ChestTier tier)
    {
        switch (tier)
        {
            case ChestTier.Rare: return "RƯƠNG HIẾM";
            case ChestTier.Boss: return "RƯƠNG HOÀNG KIM";
            default: return "RƯƠNG THƯỜNG";
        }
    }
}
