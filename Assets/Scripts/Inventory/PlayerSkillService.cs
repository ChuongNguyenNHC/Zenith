using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared session-scoped runtime registry for Master NPC learnable martial-arts skills.
/// Mirrors PlayerInventoryService: persists across scene transitions (ZenithUnity <-> LavaBossArena)
/// and resets cleanly on Play Mode start or ResetToDefaults().
/// </summary>
public static class PlayerSkillService
{
    public const int TotalHotbarSlots = 8;
    public const int FirstMasterAutoSlot = 0; // Slots 1..8 (indices 0..7 -> Q, F, G, H, Z, X, C, V) auto-equip from Q onward

    private static bool initialized;
    private static readonly List<SkillDefinitionSO> allSkills = new List<SkillDefinitionSO>(6);
    private static readonly HashSet<string> learnedSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] equippedSlotSkillIds = new string[TotalHotbarSlots];

    public static event Action OnSkillsChanged;
    public static event Action<SkillDefinitionSO> OnSkillLearned;
    public static event Action<int, SkillDefinitionSO> OnSkillSlotEquipped;

    public static IReadOnlyList<SkillDefinitionSO> AllSkills
    {
        get
        {
            EnsureInitialized();
            return allSkills;
        }
    }

    public static int LearnedCount
    {
        get
        {
            EnsureInitialized();
            return learnedSkillIds.Count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemInit()
    {
        OnSkillsChanged = null;
        OnSkillLearned = null;
        OnSkillSlotEquipped = null;
        initialized = false;
        allSkills.Clear();
        ResetToDefaults(notify: false);
    }

    private static void EnsureInitialized()
    {
        if (!initialized)
        {
            ResetToDefaults(notify: false);
        }
    }

    public static void ResetToDefaults(bool notify = true)
    {
        initialized = true;
        learnedSkillIds.Clear();
        Array.Clear(equippedSlotSkillIds, 0, equippedSlotSkillIds.Length);
        LoadCatalogIfNeeded();

        if (notify)
        {
            OnSkillsChanged?.Invoke();
        }
    }

    public static void ReloadCatalog(bool notify = false)
    {
        allSkills.Clear();
        LoadCatalogIfNeeded();
        if (notify)
        {
            OnSkillsChanged?.Invoke();
        }
    }

    private static void LoadCatalogIfNeeded()
    {
        if (allSkills.Count > 0) return;

        SkillDefinitionSO[] loaded = Resources.LoadAll<SkillDefinitionSO>("Skills");
        if (loaded != null && loaded.Length > 0)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && !string.IsNullOrEmpty(loaded[i].skillId))
                {
                    allSkills.Add(loaded[i]);
                }
            }
            allSkills.Sort((a, b) =>
            {
                int cmp = a.goldCost.CompareTo(b.goldCost);
                return cmp != 0 ? cmp : string.Compare(a.skillId, b.skillId, StringComparison.Ordinal);
            });
        }
        else
        {
            CreateRuntimeFallbackCatalog();
        }
    }

    private static void CreateRuntimeFallbackCatalog()
    {
        allSkills.Add(MakeFallback("five_inch_punch", "NHẤT THỐN KÌNH", "Võ học  •  Nhập Môn",
            "Khoảng cách một tấc, lực phát từ đan điền — đánh thẳng vào tâm mạch đối thủ.",
            "Cận chiến phá giáp cực mạnh ở cự ly gần, dồn lực làm choáng và đẩy lùi mục tiêu.",
            "42 Sát thương  •  48 Phá thế  •  Xuyên thủ",
            250, null, 0, "5 inch punch", 5.0f, 42f, 48f, 15f, 2.6f, 1.0f, 0f, 0.76f, 1.35f,
            0f, 0f, 0f, 0f, 1f, 0f, false, true, SkillVfxStyle.FiveInchPunch));

        allSkills.Add(MakeFallback("crescent_kick", "BÁN NGUYỆT CƯỚC", "Võ học  •  Nhập Môn",
            "Cước pháp vẽ thành trăng khuyết, quét sạch mọi kẻ địch áp sát quanh thân.",
            "Liên hoàn 4 đòn đá xoay 360° quét toàn bộ kẻ địch trong bán kính 3.2m.",
            "48 Sát thương (4 đòn • AoE 3.2m)  •  36 Phá thế",
            400, null, 1, "cressent kick", 6.0f, 48f, 36f, 11f, 3.2f, 1.25f, 3.2f, 0.18f, 1.25f,
            0f, 0f, 0f, 0f, 1f, 0f, false, false, SkillVfxStyle.CrescentKick,
            new[] { 0.18f, 0.31f, 0.47f, 0.67f }, new[] { 0.20f, 0.22f, 0.26f, 0.32f }, 0.18f));

        allSkills.Add(MakeFallback("charge_fist", "PHÁ SƠN QUYỀN", "Võ học  •  Tinh Thông",
            "Tích kình vào hữu quyền rồi phóng người như tên bắn, chấn nát cả núi đá.",
            "Lướt áp sát tung trọng quyền uy lực cao, phá thế mạnh và làm chậm nhịp đánh địch.",
            "60 Sát thương  •  44 Phá thế  •  Làm chậm 35% (1.5s)",
            550, null, 2, "charge fist", 7.0f, 60f, 44f, 17f, 4.8f, 1.15f, 0f, 0.61f, 1.25f,
            0f, 0f, 0f, 0f, 0.65f, 1.5f, false, false, SkillVfxStyle.ChargeFist));

        allSkills.Add(MakeFallback("jumping_uppercut", "THĂNG LONG QUYỀN", "Võ học  •  Tinh Thông",
            "Thân pháp như giao long vươn mình, chuyển thủ thành công ngay trong sát na.",
            "Móc ngược tầm trung hồi 18 Tư Thế khi trúng đòn; tăng +25% uy lực khi phản kích sau Né/Parry.",
            "52 Sát thương (+25% Phản kích)  •  Hồi 18 Tư Thế",
            650, null, 3, "jumping uppercut", 6.5f, 52f, 32f, 13f, 4.5f, 1.1f, 0f, 0.45f, 1.15f,
            0f, 18f, 0f, 25f, 1f, 0f, false, false, SkillVfxStyle.JumpingUppercut));

        allSkills.Add(MakeFallback("webster_side_kick", "PHI VÂN LIÊN CƯỚC", "Võ học  •  Tuyệt Kỹ",
            "Lộn người đạp mây tránh mũi nhọn, thân ảnh thoắt ẩn thoắt hiện rồi tung cước xuyên tâm.",
            "Khởi chiêu lộn người né đòn (0.35s bất tử), lao tới tung cước tầm xa gây choáng nặng.",
            "56 Sát thương  •  0.35s Bất tử khởi chiêu  •  Tầm 5.5m",
            900, new[] { "crescent_kick" }, 4, "webster side kick", 7.5f, 56f, 36f, 16f, 5.5f, 1.25f, 0f, 0.42f, 1.15f,
            0.35f, 0f, 0f, 0f, 1f, 0f, false, false, SkillVfxStyle.WebsterSideKick));

        allSkills.Add(MakeFallback("super_blast", "CỬU DƯƠNG CHÂN KHÍ", "Võ học  •  Tuyệt Thế",
            "Thu liễm chân nguyên vào đan điền rồi bộc phát dương khí — một chiêu định càn khôn.",
            "Tuyệt kỹ trấn phái: miễn khống chế (1.5s) và hồi 25 Tư Thế khi tụ khí, kích nổ sóng chân khí 4.5m.",
            "82 Sát thương (3 đợt sóng • AoE 4.5m)  •  55 Phá thế  •  Bá thể",
            1400, new[] { "charge_fist" }, 5, "super blast", 12.0f, 82f, 55f, 18f, 4.0f, 1.4f, 4.5f, 0.78f, 1.40f,
            0f, 0f, 25f, 0f, 1f, 0f, true, true, SkillVfxStyle.SuperBlast,
            new[] { 0.78f, 0.85f, 0.92f }, new[] { 0.28f, 0.32f, 0.40f }, 0.18f));
    }

    private static SkillDefinitionSO MakeFallback(
        string id, string name, string tier, string quote, string desc, string summary,
        int goldCost, string[] prereqs, int recSlot, string animState, float cd,
        float hpDmg, float postureDmg, float kb, float lunge, float stopDist, float aoe,
        float hitRatio, float speedScale, float invuln, float restoreHit, float restoreCast,
        float avoidBonus, float slowMul, float slowDur, bool hyperArmor, bool pierce, SkillVfxStyle style,
        float[] hitRatios = null, float[] hitWeights = null, float nonFinalKbScale = 0.20f)
    {
        var so = ScriptableObject.CreateInstance<SkillDefinitionSO>();
        so.name = id;
        so.skillId = id;
        so.displayName = name;
        so.tierTag = tier;
        so.masterQuote = quote;
        so.description = desc;
        so.effectSummary = summary;
        so.goldCost = goldCost;
        so.prerequisiteSkillIds = prereqs;
        so.recommendedSlotIndex = recSlot;
        so.animStateName = animState;
        so.cooldown = cd;
        so.hpDamage = hpDmg;
        so.postureDamage = postureDmg;
        so.knockbackForce = kb;
        so.lungeRange = lunge;
        so.stopDistance = stopDist;
        so.aoeRadius = aoe;
        so.hitTimingRatio = hitRatio;
        so.hitTimingRatios = hitRatios ?? new[] { hitRatio };
        so.hitDamageWeights = hitWeights ?? new float[0];
        so.multiHitNonFinalKnockbackScale = nonFinalKbScale;
        so.attackSpeedScale = speedScale;
        so.startupInvulnDuration = invuln;
        so.structureRestoreOnHit = restoreHit;
        so.structureRestoreOnCast = restoreCast;
        so.avoidCounterBonusPct = avoidBonus;
        so.tempoSlowMultiplier = slowMul;
        so.tempoSlowDuration = slowDur;
        so.grantsHyperArmor = hyperArmor;
        so.piercesGuard = pierce;
        so.vfxStyle = style;
        return so;
    }

    public static SkillDefinitionSO FindSkill(string skillId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(skillId)) return null;
        for (int i = 0; i < allSkills.Count; i++)
        {
            if (string.Equals(allSkills[i].skillId, skillId, StringComparison.OrdinalIgnoreCase))
            {
                return allSkills[i];
            }
        }
        return null;
    }

    public static bool IsLearned(string skillId)
    {
        EnsureInitialized();
        return !string.IsNullOrEmpty(skillId) && learnedSkillIds.Contains(skillId);
    }

    public static bool ArePrerequisitesMet(string skillId, out string missingNames)
    {
        EnsureInitialized();
        missingNames = string.Empty;
        SkillDefinitionSO skill = FindSkill(skillId);
        if (skill == null) return false;
        if (skill.prerequisiteSkillIds == null || skill.prerequisiteSkillIds.Length == 0) return true;

        List<string> missing = null;
        for (int i = 0; i < skill.prerequisiteSkillIds.Length; i++)
        {
            string reqId = skill.prerequisiteSkillIds[i];
            if (string.IsNullOrWhiteSpace(reqId)) continue;
            if (!learnedSkillIds.Contains(reqId))
            {
                SkillDefinitionSO req = FindSkill(reqId);
                missing ??= new List<string>(2);
                missing.Add(req != null ? req.displayName : reqId);
            }
        }

        if (missing == null || missing.Count == 0) return true;
        missingNames = string.Join(", ", missing);
        return false;
    }

    public static bool CanLearn(string skillId, out string reason)
    {
        EnsureInitialized();
        SkillDefinitionSO skill = FindSkill(skillId);
        if (skill == null)
        {
            reason = "Không tìm thấy chiêu thức.";
            return false;
        }
        if (learnedSkillIds.Contains(skill.skillId))
        {
            reason = "Đã lĩnh hội chiêu thức này.";
            return false;
        }
        if (!ArePrerequisitesMet(skill.skillId, out string missing))
        {
            reason = $"Cần lĩnh hội trước: {missing}.";
            return false;
        }
        if (PlayerInventoryService.Gold < skill.goldCost)
        {
            reason = $"Cần {skill.goldCost:N0} Vàng (hiện có {PlayerInventoryService.Gold:N0}).";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public static int GetEquippedSlotIndex(string skillId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(skillId)) return -1;
        for (int i = 0; i < equippedSlotSkillIds.Length; i++)
        {
            if (string.Equals(equippedSlotSkillIds[i], skillId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    public static SkillDefinitionSO GetSkillInSlot(int slotIndex)
    {
        EnsureInitialized();
        if (slotIndex < 0 || slotIndex >= equippedSlotSkillIds.Length) return null;
        string id = equippedSlotSkillIds[slotIndex];
        return string.IsNullOrEmpty(id) ? null : FindSkill(id);
    }

    public static bool TryLearnSkill(string skillId, out string message)
    {
        EnsureInitialized();
        SkillDefinitionSO skill = FindSkill(skillId);
        if (!CanLearn(skillId, out message))
        {
            return false;
        }

        if (!PlayerInventoryService.TrySpendGold(skill.goldCost))
        {
            message = $"Không đủ {skill.goldCost:N0} Vàng.";
            return false;
        }

        learnedSkillIds.Add(skill.skillId);

        int autoSlot = FindFirstFreeMasterSlot(skill.recommendedSlotIndex);
        if (autoSlot >= 0)
        {
            equippedSlotSkillIds[autoSlot] = skill.skillId;
            OnSkillSlotEquipped?.Invoke(autoSlot, skill);
            message = $"Đã lĩnh hội {skill.displayName} và gắn vào Ô {autoSlot + 1}!";
        }
        else
        {
            message = $"Đã lĩnh hội {skill.displayName}! Chọn ô kỹ năng để trang bị.";
        }

        OnSkillLearned?.Invoke(skill);
        OnSkillsChanged?.Invoke();
        return true;
    }

    public static bool TryEquipSkillToSlot(string skillId, int slotIndex, out string message)
    {
        EnsureInitialized();
        if (slotIndex < 0 || slotIndex >= TotalHotbarSlots)
        {
            message = "Ô kỹ năng không hợp lệ.";
            return false;
        }

        SkillDefinitionSO skill = FindSkill(skillId);
        if (skill == null)
        {
            message = "Không tìm thấy chiêu thức.";
            return false;
        }
        if (!learnedSkillIds.Contains(skill.skillId))
        {
            message = $"Chưa lĩnh hội {skill.displayName}.";
            return false;
        }

        int oldSlot = GetEquippedSlotIndex(skill.skillId);
        if (oldSlot == slotIndex)
        {
            message = $"{skill.displayName} đã gắn sẵn ở Ô {slotIndex + 1}.";
            return true;
        }

        if (oldSlot >= 0)
        {
            string displaced = equippedSlotSkillIds[slotIndex];
            equippedSlotSkillIds[oldSlot] = displaced;
        }

        equippedSlotSkillIds[slotIndex] = skill.skillId;
        message = $"Đã trang bị {skill.displayName} vào Ô {slotIndex + 1}.";
        OnSkillSlotEquipped?.Invoke(slotIndex, skill);
        OnSkillsChanged?.Invoke();
        return true;
    }

    public static bool TryUnequipSlot(int slotIndex, out string message)
    {
        EnsureInitialized();
        if (slotIndex < 0 || slotIndex >= TotalHotbarSlots)
        {
            message = "Ô kỹ năng không hợp lệ.";
            return false;
        }

        string currentId = equippedSlotSkillIds[slotIndex];
        if (string.IsNullOrEmpty(currentId))
        {
            message = $"Ô {slotIndex + 1} đang dùng chiêu cơ bản.";
            return false;
        }

        SkillDefinitionSO removed = FindSkill(currentId);
        equippedSlotSkillIds[slotIndex] = null;
        message = removed != null
            ? $"Đã tháo {removed.displayName} khỏi Ô {slotIndex + 1}."
            : $"Đã khôi phục chiêu cơ bản cho Ô {slotIndex + 1}.";
        OnSkillSlotEquipped?.Invoke(slotIndex, null);
        OnSkillsChanged?.Invoke();
        return true;
    }

    public static void GrantSkillForTests(string skillId, int? autoEquipSlot = null)
    {
        EnsureInitialized();
        SkillDefinitionSO skill = FindSkill(skillId);
        if (skill == null) return;
        learnedSkillIds.Add(skill.skillId);
        if (autoEquipSlot.HasValue && autoEquipSlot.Value >= 0 && autoEquipSlot.Value < TotalHotbarSlots)
        {
            int oldSlot = GetEquippedSlotIndex(skill.skillId);
            if (oldSlot >= 0) equippedSlotSkillIds[oldSlot] = null;
            equippedSlotSkillIds[autoEquipSlot.Value] = skill.skillId;
            OnSkillSlotEquipped?.Invoke(autoEquipSlot.Value, skill);
        }
        OnSkillLearned?.Invoke(skill);
        OnSkillsChanged?.Invoke();
    }

    private static int FindFirstFreeMasterSlot(int preferredSlot)
    {
        if (preferredSlot >= FirstMasterAutoSlot && preferredSlot < TotalHotbarSlots &&
            string.IsNullOrEmpty(equippedSlotSkillIds[preferredSlot]))
        {
            return preferredSlot;
        }
        for (int i = FirstMasterAutoSlot; i < TotalHotbarSlots; i++)
        {
            if (string.IsNullOrEmpty(equippedSlotSkillIds[i]))
            {
                return i;
            }
        }
        return -1;
    }

    public static void ExportSaveState(ZenithSaveData data)
    {
        if (data == null) return;
        EnsureInitialized();

        data.learnedSkillIds = new List<string>(learnedSkillIds);
        data.equippedSkillSlots = new string[TotalHotbarSlots];
        for (int i = 0; i < TotalHotbarSlots && i < equippedSlotSkillIds.Length; i++)
        {
            data.equippedSkillSlots[i] = equippedSlotSkillIds[i] ?? string.Empty;
        }
    }

    public static void ApplySaveState(ZenithSaveData data, bool notify = true)
    {
        if (data == null) return;
        ResetToDefaults(notify: false);

        if (data.learnedSkillIds != null)
        {
            for (int i = 0; i < data.learnedSkillIds.Count; i++)
            {
                string skillId = data.learnedSkillIds[i];
                if (FindSkill(skillId) != null)
                {
                    learnedSkillIds.Add(skillId);
                }
            }
        }

        if (data.equippedSkillSlots != null)
        {
            for (int i = 0; i < TotalHotbarSlots && i < data.equippedSkillSlots.Length; i++)
            {
                string skillId = data.equippedSkillSlots[i];
                if (!string.IsNullOrEmpty(skillId) && learnedSkillIds.Contains(skillId))
                {
                    equippedSlotSkillIds[i] = skillId;
                }
            }
        }

        if (notify)
        {
            OnSkillsChanged?.Invoke();
        }
    }
}
