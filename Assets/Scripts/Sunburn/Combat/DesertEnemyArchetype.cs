using UnityEngine;

public enum EnemyArchetypeId
{
    DuneAssassin = 0,
    SunDuelist = 1,
    SolarEnforcer = 2,
    ForestScout = 3,
    ForestSwordsman = 4,
    ForestBrute = 5
}

public struct EnemyArchetypeStats
{
    public EnemyArchetypeId Id;
    public string LocalizationKey;
    public string FallbackName;
    public float MaxHP;
    public float MaxStructure;
    public float MoveSpeed;
    public float StrafeSpeed;
    public float AggroRange;
    public float StopDistance;
    public float HighMidDamage;
    public float LowSweepDamage;
    public float KnockbackForce;
    public float AttackCooldown;
    public float WindupDuration;
    public float LowSweepWindupDuration;
    public float LowSweepChance;
    public float Scale;
    public int DropGold;
    public bool IsElite;

    // Distinct archetype weapon, skill & combat mechanic flags (SPEC-enemy-combat-archetypes)
    public EnemyWeaponKind WeaponKind;
    public EnemySkillKind SignatureSkill;
    public bool CanBackstep;
    public bool CanActiveGuard;
    public bool HasHyperArmor;
    public float SkillCooldown;
    public float BackstepCooldown;
    public float GuardCooldown;

    public static EnemyArchetypeStats Get(EnemyArchetypeId id)
    {
        switch (id)
        {
            case EnemyArchetypeId.DuneAssassin:
                return new EnemyArchetypeStats
                {
                    Id = id,
                    LocalizationKey = "enemyDuneAssassin",
                    FallbackName = "SA MẠC ẢNH KHÁCH",
                    MaxHP = 115f,
                    MaxStructure = 75f,
                    MoveSpeed = 4.3f,
                    StrafeSpeed = 2.6f,
                    AggroRange = 16.5f,
                    StopDistance = 1.65f,
                    HighMidDamage = 14f,
                    LowSweepDamage = 16f,
                    KnockbackForce = 6.5f,
                    AttackCooldown = 1.50f,
                    WindupDuration = 0.40f,
                    LowSweepWindupDuration = 0.48f,
                    LowSweepChance = 0.45f,
                    Scale = 1.00f,
                    DropGold = 95,
                    IsElite = false,
                    WeaponKind = EnemyWeaponKind.TwinDaggers,
                    SignatureSkill = EnemySkillKind.ShadowFanKunai,
                    CanBackstep = true,
                    CanActiveGuard = false,
                    HasHyperArmor = false,
                    SkillCooldown = 5.5f,
                    BackstepCooldown = 4.5f,
                    GuardCooldown = 99f
                };

            case EnemyArchetypeId.SolarEnforcer:
                return new EnemyArchetypeStats
                {
                    Id = id,
                    LocalizationKey = "enemySolarEnforcer",
                    FallbackName = "LIỆT DƯƠNG HỘ PHÁP",
                    MaxHP = 275f,
                    MaxStructure = 135f,
                    MoveSpeed = 2.65f,
                    StrafeSpeed = 1.55f,
                    AggroRange = 17.5f,
                    StopDistance = 2.15f,
                    HighMidDamage = 26f,
                    LowSweepDamage = 24f,
                    KnockbackForce = 16.0f,
                    AttackCooldown = 2.15f,
                    WindupDuration = 0.60f,
                    LowSweepWindupDuration = 0.64f,
                    LowSweepChance = 0.35f,
                    Scale = 1.15f,
                    DropGold = 240,
                    IsElite = true,
                    WeaponKind = EnemyWeaponKind.HeavyWarHammer,
                    SignatureSkill = EnemySkillKind.SeismicShadeBreakerSlam,
                    CanBackstep = false,
                    CanActiveGuard = false,
                    HasHyperArmor = true,
                    SkillCooldown = 6.8f,
                    BackstepCooldown = 99f,
                    GuardCooldown = 99f
                };

            case EnemyArchetypeId.ForestScout:
                return new EnemyArchetypeStats
                {
                    Id = id,
                    LocalizationKey = "enemyForestScout",
                    FallbackName = "SƠN LÂM THÍCH KHÁCH",
                    MaxHP = 105f,
                    MaxStructure = 70f,
                    MoveSpeed = 4.1f,
                    StrafeSpeed = 2.4f,
                    AggroRange = 15.5f,
                    StopDistance = 1.65f,
                    HighMidDamage = 12f,
                    LowSweepDamage = 14f,
                    KnockbackForce = 5.8f,
                    AttackCooldown = 1.60f,
                    WindupDuration = 0.42f,
                    LowSweepWindupDuration = 0.50f,
                    LowSweepChance = 0.42f,
                    Scale = 1.00f,
                    DropGold = 80,
                    IsElite = false,
                    WeaponKind = EnemyWeaponKind.TwinDaggers,
                    SignatureSkill = EnemySkillKind.ShadowFanKunai,
                    CanBackstep = true,
                    CanActiveGuard = false,
                    HasHyperArmor = false,
                    SkillCooldown = 6.0f,
                    BackstepCooldown = 4.5f,
                    GuardCooldown = 99f
                };

            case EnemyArchetypeId.ForestSwordsman:
                return new EnemyArchetypeStats
                {
                    Id = id,
                    LocalizationKey = "enemyForestSwordsman",
                    FallbackName = "THANH SƠN KIẾM KHÁCH",
                    MaxHP = 155f,
                    MaxStructure = 95f,
                    MoveSpeed = 3.2f,
                    StrafeSpeed = 1.85f,
                    AggroRange = 16.0f,
                    StopDistance = 1.90f,
                    HighMidDamage = 16f,
                    LowSweepDamage = 18f,
                    KnockbackForce = 7.8f,
                    AttackCooldown = 1.85f,
                    WindupDuration = 0.46f,
                    LowSweepWindupDuration = 0.54f,
                    LowSweepChance = 0.35f,
                    Scale = 1.04f,
                    DropGold = 120,
                    IsElite = false,
                    WeaponKind = EnemyWeaponKind.SteelSword,
                    SignatureSkill = EnemySkillKind.CrescentBladeWave,
                    CanBackstep = false,
                    CanActiveGuard = true,
                    HasHyperArmor = false,
                    SkillCooldown = 6.2f,
                    BackstepCooldown = 99f,
                    GuardCooldown = 5.0f
                };

            case EnemyArchetypeId.ForestBrute:
                return new EnemyArchetypeStats
                {
                    Id = id,
                    LocalizationKey = "enemyForestBrute",
                    FallbackName = "HẮC SƠN LỰC SĨ",
                    MaxHP = 240f,
                    MaxStructure = 125f,
                    MoveSpeed = 2.6f,
                    StrafeSpeed = 1.45f,
                    AggroRange = 17.0f,
                    StopDistance = 2.10f,
                    HighMidDamage = 22f,
                    LowSweepDamage = 20f,
                    KnockbackForce = 14.5f,
                    AttackCooldown = 2.20f,
                    WindupDuration = 0.58f,
                    LowSweepWindupDuration = 0.62f,
                    LowSweepChance = 0.35f,
                    Scale = 1.14f,
                    DropGold = 200,
                    IsElite = true,
                    WeaponKind = EnemyWeaponKind.HeavyGreatAxe,
                    SignatureSkill = EnemySkillKind.SeismicShadeBreakerSlam,
                    CanBackstep = false,
                    CanActiveGuard = false,
                    HasHyperArmor = true,
                    SkillCooldown = 7.2f,
                    BackstepCooldown = 99f,
                    GuardCooldown = 99f
                };

            case EnemyArchetypeId.SunDuelist:
            default:
                return new EnemyArchetypeStats
                {
                    Id = EnemyArchetypeId.SunDuelist,
                    LocalizationKey = "enemySunDuelist",
                    FallbackName = "XÍCH NHẬT KIẾM KHÁCH",
                    MaxHP = 175f,
                    MaxStructure = 100f,
                    MoveSpeed = 3.3f,
                    StrafeSpeed = 1.95f,
                    AggroRange = 16.5f,
                    StopDistance = 1.90f,
                    HighMidDamage = 18f,
                    LowSweepDamage = 20f,
                    KnockbackForce = 8.4f,
                    AttackCooldown = 1.80f,
                    WindupDuration = 0.46f,
                    LowSweepWindupDuration = 0.54f,
                    LowSweepChance = 0.35f,
                    Scale = 1.04f,
                    DropGold = 135,
                    IsElite = false,
                    WeaponKind = EnemyWeaponKind.SteelSword,
                    SignatureSkill = EnemySkillKind.CrescentBladeWave,
                    CanBackstep = false,
                    CanActiveGuard = true,
                    HasHyperArmor = false,
                    SkillCooldown = 5.8f,
                    BackstepCooldown = 99f,
                    GuardCooldown = 5.0f
                };
        }
    }
}
