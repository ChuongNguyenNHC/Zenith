using System;
using UnityEngine;

/// <summary>
/// Gameplay tiers for ZENITH's player-only Sunburn (Liet Nhat) combat heat gauge (0..100).
/// </summary>
public enum SunburnTier
{
    /// <summary>0..49.9: Baseline state, no modifiers.</summary>
    Stable = 0,

    /// <summary>50..99.9: Risk-reward state (+15% dmg, +10% posture break, -50% structure regen).</summary>
    ScorchedEdge = 1,

    /// <summary>100 (4.0s): Overheated state (structure regen locked, non-lethal 4 HP/s burn floor at 1 HP).</summary>
    Sunburned = 2
}

/// <summary>
/// Solar Flare phase published by environmental SolarFlareController and consumed by HUD / Audio.
/// </summary>
public enum SolarFlarePhase
{
    Calm = 0,
    Telegraph = 1,
    Active = 2
}

/// <summary>
/// Tunable balance configuration for PlayerSunburnController (locked by spec/SPEC-sunburn-core.md V1).
/// </summary>
[Serializable]
public struct SunburnConfig
{
    [Header("Gauge & Thresholds")]
    public float maxSunburn;
    public float scorchedThreshold;

    [Header("Accumulation & Cooling Rates (per second)")]
    public float baseSunGainPerSecond;
    public float shadeCoolPerSecond;

    [Header("Scorched Edge (50..99) Multipliers")]
    public float scorchedDamageMultiplier;
    public float scorchedPostureMultiplier;
    public float scorchedStructureRegenMultiplier;

    [Header("Sunburned (100) State")]
    public float sunburnedDuration;
    public float sunburnedHpBurnPerSecond;
    public float sunburnedMinHpFloor;
    public float sunburnedExitValue;

    [Header("Combat Skill Expression")]
    public float parryCoolAmount;
    public float avoidCoolAmount;
    public float skillPauseDuration;
    public float passiveBlockSunPenalty;

    [Header("Consumable Integration")]
    public float herbalPoulticeCoolAmount;
    public float focusTeaCooledDuration;

    public static SunburnConfig Default => new SunburnConfig
    {
        maxSunburn = 100f,
        scorchedThreshold = 50f,
        baseSunGainPerSecond = 6f,
        shadeCoolPerSecond = 22f,
        scorchedDamageMultiplier = 1.15f,
        scorchedPostureMultiplier = 1.10f,
        scorchedStructureRegenMultiplier = 0.50f,
        sunburnedDuration = 4.0f,
        sunburnedHpBurnPerSecond = 4.0f,
        sunburnedMinHpFloor = 1.0f,
        sunburnedExitValue = 72f,
        parryCoolAmount = 15f,
        avoidCoolAmount = 15f,
        skillPauseDuration = 1.5f,
        passiveBlockSunPenalty = 8f,
        herbalPoulticeCoolAmount = 35f,
        focusTeaCooledDuration = 5.0f
    };
}

/// <summary>
/// Dependency-free bridge allowing SolarFlareController (sunburn-env-mechanics) to publish
/// flare telegraph/active state to ZenithGameplayHUD (sunburn-core) with zero reverse dependency.
/// </summary>
public static class SolarFlareBannerBridge
{
    private static object activeOwner;
    private static SolarFlarePhase activePhase = SolarFlarePhase.Calm;
    private static float activeRemaining;

    public static void Publish(object owner, SolarFlarePhase phase, float remainingSec)
    {
        if (owner == null) return;
        activeOwner = owner;
        activePhase = phase;
        activeRemaining = Mathf.Max(0f, remainingSec);
    }

    public static void Clear(object owner)
    {
        if (owner == null || ReferenceEquals(activeOwner, owner))
        {
            activeOwner = null;
            activePhase = SolarFlarePhase.Calm;
            activeRemaining = 0f;
        }
    }

    public static bool TryGetActiveFlare(out SolarFlarePhase phase, out float remainingSec)
    {
        if (activeOwner == null)
        {
            phase = SolarFlarePhase.Calm;
            remainingSec = 0f;
            return false;
        }

        phase = activePhase;
        remainingSec = activeRemaining;
        return true;
    }
}
