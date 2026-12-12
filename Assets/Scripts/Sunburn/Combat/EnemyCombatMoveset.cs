using UnityEngine;

public enum EnemyWeaponKind
{
    TwinDaggers = 0,
    SteelSword = 1,
    HeavyGreatAxe = 2,
    HeavyWarHammer = 3
}

public enum EnemySkillKind
{
    None = 0,
    ShadowFanKunai = 1,
    CrescentBladeWave = 2,
    SeismicShadeBreakerSlam = 3
}

public readonly struct EnemyMoveStep
{
    public readonly string AnimStateName;
    public readonly AttackHeight Height;
    public readonly EnemySkillKind SkillKind;
    public readonly float WindupSec;
    public readonly float ActiveSec;
    public readonly float HitNormalizedTime;
    public readonly float Damage;
    public readonly float KnockbackForce;
    public readonly float LungeDistance;
    public readonly bool IsHyperArmor;
    public readonly bool IsGuardCrush;
    public readonly float AoeRadius;

    public EnemyMoveStep(
        string animStateName,
        AttackHeight height,
        float windupSec,
        float activeSec,
        float damage,
        float knockbackForce,
        float lungeDistance = 0f,
        bool isHyperArmor = false,
        bool isGuardCrush = false,
        float aoeRadius = 0f,
        EnemySkillKind skillKind = EnemySkillKind.None,
        float hitNormalizedTime = 0.38f)
    {
        AnimStateName = animStateName;
        Height = height;
        SkillKind = skillKind;
        WindupSec = windupSec;
        ActiveSec = activeSec;
        HitNormalizedTime = hitNormalizedTime;
        Damage = damage;
        KnockbackForce = knockbackForce;
        LungeDistance = lungeDistance;
        IsHyperArmor = isHyperArmor;
        IsGuardCrush = isGuardCrush;
        AoeRadius = aoeRadius;
    }
}

public sealed class EnemyAttackPattern
{
    public readonly string PatternId;
    public readonly float MinRange;
    public readonly float MaxRange;
    public readonly bool IsSkillPattern;
    public readonly EnemyMoveStep[] Steps;

    public EnemyAttackPattern(string patternId, float minRange, float maxRange, bool isSkillPattern, params EnemyMoveStep[] steps)
    {
        PatternId = patternId;
        MinRange = minRange;
        MaxRange = maxRange;
        IsSkillPattern = isSkillPattern;
        Steps = steps;
    }
}

/// <summary>
/// Allocation-free catalog of distinct martial-arts movesets, weapons, and signature skills
/// for all 6 ZENITH enemy archetypes (3 families across Stage 1 and Stage 2).
/// Every AnimStateName maps to a real Humanoid clip registered in EnemyAnimator.controller.
/// </summary>
public static class EnemyMovesetCatalog
{
    public static readonly string[] AllRequiredAnimStates =
    {
        "back fist",
        "elbow chop",
        "knee strike",
        "front sweep",
        "jumping side kick",
        "low kick",
        "spinning elbow",
        "cressent kick",
        "axe kick",
        "5 inch punch",
        "webster side kick",
        "charge fist",
        "spinning axe kick",
        "jumping uppercut"
    };

    // --- Family 1: Twin Daggers Scout / Assassin ---
    private static readonly EnemyAttackPattern[] ScoutPatterns =
    {
        new EnemyAttackPattern("scout_twin_flurry", 0f, 2.5f, false,
            new EnemyMoveStep("back fist", AttackHeight.HighMid, 0.34f, 0.42f, 9f, 4.5f, lungeDistance: 0.7f),
            new EnemyMoveStep("elbow chop", AttackHeight.HighMid, 0.28f, 0.48f, 11f, 6.2f, lungeDistance: 0.9f)),
        new EnemyAttackPattern("scout_ankle_trip", 0f, 2.6f, false,
            new EnemyMoveStep("knee strike", AttackHeight.HighMid, 0.36f, 0.42f, 10f, 4.5f, lungeDistance: 0.6f),
            new EnemyMoveStep("front sweep", AttackHeight.Low, 0.42f, 0.62f, 14f, 6.8f, lungeDistance: 0.8f)),
        new EnemyAttackPattern("scout_lunge_kick", 3.0f, 6.5f, false,
            new EnemyMoveStep("jumping side kick", AttackHeight.HighMid, 0.46f, 0.66f, 15f, 7.5f, lungeDistance: 3.6f)),
        new EnemyAttackPattern("scout_low_snap", 0f, 2.4f, false,
            new EnemyMoveStep("low kick", AttackHeight.Low, 0.36f, 0.56f, 12f, 5.5f, lungeDistance: 0.5f)),
        new EnemyAttackPattern("scout_shadow_fan_kunai", 3.4f, 10.0f, true,
            new EnemyMoveStep("back fist", AttackHeight.HighMid, 0.48f, 0.58f, 12f, 5.0f,
                skillKind: EnemySkillKind.ShadowFanKunai, hitNormalizedTime: 0.34f))
    };

    // --- Family 2: Steel Sword Swordsman / Duelist ---
    private static readonly EnemyAttackPattern[] DuelistPatterns =
    {
        new EnemyAttackPattern("duelist_three_beat", 0f, 2.7f, false,
            new EnemyMoveStep("back fist", AttackHeight.HighMid, 0.38f, 0.42f, 11f, 5.5f, lungeDistance: 0.7f),
            new EnemyMoveStep("spinning elbow", AttackHeight.HighMid, 0.30f, 0.44f, 12f, 6.0f, lungeDistance: 0.7f),
            new EnemyMoveStep("cressent kick", AttackHeight.HighMid, 0.50f, 0.68f, 18f, 10.0f, lungeDistance: 1.2f)),
        new EnemyAttackPattern("duelist_low_to_cleave", 0f, 2.6f, false,
            new EnemyMoveStep("low kick", AttackHeight.Low, 0.40f, 0.46f, 12f, 5.5f, lungeDistance: 0.6f),
            new EnemyMoveStep("axe kick", AttackHeight.HighMid, 0.50f, 0.68f, 20f, 9.5f, lungeDistance: 1.0f, isGuardCrush: true)),
        new EnemyAttackPattern("duelist_spin_lunge", 2.8f, 5.5f, false,
            new EnemyMoveStep("webster side kick", AttackHeight.HighMid, 0.48f, 0.66f, 16f, 8.5f, lungeDistance: 2.8f)),
        new EnemyAttackPattern("duelist_blade_wave", 3.2f, 8.5f, true,
            new EnemyMoveStep("cressent kick", AttackHeight.HighMid, 0.54f, 0.66f, 18f, 8.5f,
                isGuardCrush: true, skillKind: EnemySkillKind.CrescentBladeWave, hitNormalizedTime: 0.36f))
    };

    public static readonly EnemyAttackPattern DuelistRipostePattern = new EnemyAttackPattern(
        "duelist_guard_riposte", 0f, 3.2f, false,
        new EnemyMoveStep("5 inch punch", AttackHeight.HighMid, 0.34f, 0.56f, 16f, 10.5f, lungeDistance: 1.4f));

    // --- Family 3: Armored Great-Axe Brute / War Hammer Solar Enforcer ---
    private static readonly EnemyAttackPattern[] EnforcerPatterns =
    {
        new EnemyAttackPattern("enforcer_shade_shove", 0f, 3.0f, false,
            new EnemyMoveStep("elbow chop", AttackHeight.HighMid, 0.46f, 0.48f, 16f, 8.0f, lungeDistance: 0.8f),
            new EnemyMoveStep("charge fist", AttackHeight.HighMid, 0.60f, 0.76f, 26f, 16.0f, lungeDistance: 1.8f,
                isHyperArmor: true, isGuardCrush: true)),
        new EnemyAttackPattern("enforcer_armored_sweep", 0f, 2.9f, false,
            new EnemyMoveStep("front sweep", AttackHeight.Low, 0.56f, 0.74f, 22f, 12.5f, lungeDistance: 0.9f,
                isHyperArmor: true, aoeRadius: 2.5f)),
        new EnemyAttackPattern("enforcer_anti_flank", 0f, 2.8f, false,
            new EnemyMoveStep("jumping uppercut", AttackHeight.HighMid, 0.50f, 0.68f, 22f, 12.0f, lungeDistance: 1.0f,
                isHyperArmor: true)),
        new EnemyAttackPattern("enforcer_seismic_slam", 0f, 4.4f, true,
            new EnemyMoveStep("spinning axe kick", AttackHeight.HighMid, 0.72f, 0.86f, 28f, 16.5f, lungeDistance: 1.4f,
                isHyperArmor: true, isGuardCrush: true, aoeRadius: 3.2f,
                skillKind: EnemySkillKind.SeismicShadeBreakerSlam, hitNormalizedTime: 0.42f))
    };

    public static EnemyAttackPattern[] GetPatterns(EnemyArchetypeId id)
    {
        switch (id)
        {
            case EnemyArchetypeId.ForestScout:
            case EnemyArchetypeId.DuneAssassin:
                return ScoutPatterns;
            case EnemyArchetypeId.ForestBrute:
            case EnemyArchetypeId.SolarEnforcer:
                return EnforcerPatterns;
            case EnemyArchetypeId.ForestSwordsman:
            case EnemyArchetypeId.SunDuelist:
            default:
                return DuelistPatterns;
        }
    }

    public static EnemyAttackPattern GetSkillPattern(EnemyArchetypeId id)
    {
        var list = GetPatterns(id);
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].IsSkillPattern) return list[i];
        }
        return list[0];
    }

    public static EnemyWeaponKind GetWeaponKind(EnemyArchetypeId id)
    {
        switch (id)
        {
            case EnemyArchetypeId.ForestScout:
            case EnemyArchetypeId.DuneAssassin:
                return EnemyWeaponKind.TwinDaggers;
            case EnemyArchetypeId.ForestBrute:
                return EnemyWeaponKind.HeavyGreatAxe;
            case EnemyArchetypeId.SolarEnforcer:
                return EnemyWeaponKind.HeavyWarHammer;
            case EnemyArchetypeId.ForestSwordsman:
            case EnemyArchetypeId.SunDuelist:
            default:
                return EnemyWeaponKind.SteelSword;
        }
    }

    public static EnemySkillKind GetSignatureSkill(EnemyArchetypeId id)
    {
        switch (id)
        {
            case EnemyArchetypeId.ForestScout:
            case EnemyArchetypeId.DuneAssassin:
                return EnemySkillKind.ShadowFanKunai;
            case EnemyArchetypeId.ForestBrute:
            case EnemyArchetypeId.SolarEnforcer:
                return EnemySkillKind.SeismicShadeBreakerSlam;
            case EnemyArchetypeId.ForestSwordsman:
            case EnemyArchetypeId.SunDuelist:
            default:
                return EnemySkillKind.CrescentBladeWave;
        }
    }
}
