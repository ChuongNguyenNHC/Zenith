using System;
using System.Collections.Generic;
using UnityEngine;

public enum CombatLimbSide
{
    Left = 0,
    Right = 1
}

public enum SifuAttackContextTag
{
    Flow = 0,
    Counter = 1,
    GapCloser = 2,
    BackPush = 3,
    BackSweep = 4,
    DelayBranch = 5,
    HeavyBranch = 6,
    Finisher = 7
}

[Serializable]
public struct SifuCombatMove
{
    public string StateName;
    public string ClipName;
    public float StateSpeed;
    public float HitTimingRatio;
    public float StopDistance;
    public float DamageScale;
    public float PostureScale;
    public float KnockbackScale;
    public CombatLimbSide Side;
    public bool IsKick;
    public bool IsCloseRange;
    public bool IsLongRange;
    public bool IsHeavyFeel;

    public bool IsValid => !string.IsNullOrEmpty(StateName);
}

public struct SifuAttackRequestContext
{
    public int Step;                  // 1-based step in active sequence (1..5 light, 1..3 heavy)
    public int PreviousLightStep;     // 0..5 if transitioning from light -> heavy
    public bool IsHeavy;
    public bool WasSprinting;
    public bool IsCounterWindow;      // Avoid counter / Parry crit / Ember counter
    public bool HoldingBackFromTarget;
    public bool IsDelayBeat;          // Sifu pause-combo beat (L ... L)
    public float TargetDistance;      // <= 0 when no target acquired
    public bool HasTarget;
}

public struct SifuResolvedAttack
{
    public SifuCombatMove Move;
    public SifuAttackContextTag ContextTag;
    public bool TreatAsHeavyImpact;
}

/// <summary>
/// Sifu-style dynamic melee move resolver (no Motion Matching required):
/// - Contextual openers & mid-chain overrides (Counter after Avoid/Parry, Sprint/Far Gap-Closer, Back+Attack Push/Sweep, Close Infighting)
/// - Delay Combo branching (L ... L pause beat switches into heavy rhythm-breakers)
/// - Light/Heavy combo mixing (L->H, L->L->H, L->L->L->H)
/// - Pose-chained variation pools with Left<->Right limb alternation & anti-repeat memory across 18 FightingMotionsVolume1 states + 3 classic heavy moves.
/// </summary>
public sealed class SifuComboResolver
{
    // ---- Move Library (12 Base + 6 Mirrored FightingMotionsVolume1 + 3 Heavy Classics) ----
    private static readonly SifuCombatMove JabL = Make("hp_straight_A", "hp_straight_A", 0.62f, 0.40f, 0.95f, 0.95f, 0.95f, 0.90f, CombatLimbSide.Left, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove CrossR = Make("hp_straight_right_A", "hp_straight_right_A", 1.00f, 0.33f, 1.05f, 1.00f, 1.00f, 1.00f, CombatLimbSide.Right, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove HighHookL = Make("ho_hook_left_A", "ho_hook_left_A", 1.00f, 0.48f, 0.92f, 1.05f, 1.05f, 1.05f, CombatLimbSide.Left, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove HighHookR = Make("ho_hook_right_M", "ho_hook_left_A", 1.00f, 0.48f, 0.92f, 1.05f, 1.05f, 1.05f, CombatLimbSide.Right, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove BodyHookR = Make("bp_hook_right_A", "bp_hook_right_A", 1.05f, 0.48f, 0.94f, 1.08f, 1.12f, 1.05f, CombatLimbSide.Right, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove BodyHookL = Make("bp_hook_left_M", "bp_hook_right_A", 1.05f, 0.48f, 0.94f, 1.08f, 1.12f, 1.05f, CombatLimbSide.Left, false, close: true, far: false, heavy: false);
    private static readonly SifuCombatMove BodyUpperL = Make("bp_upper_left_A", "bp_upper_left_A", 1.08f, 0.44f, 0.95f, 1.12f, 1.18f, 1.12f, CombatLimbSide.Left, false, close: true, far: false, heavy: true);
    private static readonly SifuCombatMove HighUpperR = Make("hp_upper_right_A", "hp_upper_right_A", 1.00f, 0.48f, 0.98f, 1.16f, 1.22f, 1.25f, CombatLimbSide.Right, false, close: true, far: false, heavy: true);
    private static readonly SifuCombatMove HighUpperL = Make("hp_upper_left_M", "hp_upper_right_A", 1.00f, 0.48f, 0.98f, 1.16f, 1.22f, 1.25f, CombatLimbSide.Left, false, close: true, far: false, heavy: true);

    private static readonly SifuCombatMove PushKickL = Make("bk_push_left_A", "bk_push_left_A", 1.00f, 0.40f, 1.18f, 1.06f, 1.25f, 1.48f, CombatLimbSide.Left, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove PushKickR = Make("bk_push_right_M", "bk_push_left_A", 1.00f, 0.40f, 1.18f, 1.06f, 1.25f, 1.48f, CombatLimbSide.Right, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove LowKickL = Make("lk_rh_left_A", "lk_rh_left_A", 1.05f, 0.46f, 1.15f, 1.02f, 1.08f, 1.00f, CombatLimbSide.Left, true, close: false, far: true, heavy: false);
    private static readonly SifuCombatMove LowKickR = Make("lk_rh_right_A", "lk_rh_right_A", 1.08f, 0.44f, 1.20f, 1.05f, 1.12f, 1.05f, CombatLimbSide.Right, true, close: false, far: true, heavy: false);
    private static readonly SifuCombatMove BodyKickR = Make("bk_rh_right_A", "bk_rh_right_A", 1.05f, 0.45f, 1.24f, 1.16f, 1.24f, 1.28f, CombatLimbSide.Right, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove HighSideKickL = Make("hk_side_left_A", "hk_side_left_A", 1.00f, 0.46f, 1.28f, 1.22f, 1.30f, 1.55f, CombatLimbSide.Left, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove HighSideKickR = Make("hk_side_right_M", "hk_side_left_A", 1.00f, 0.46f, 1.28f, 1.22f, 1.30f, 1.55f, CombatLimbSide.Right, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove HighRoundhouseR = Make("hk_rh_right_A", "hk_rh_right_A", 1.00f, 0.45f, 1.28f, 1.24f, 1.30f, 1.45f, CombatLimbSide.Right, true, close: false, far: true, heavy: true);
    private static readonly SifuCombatMove HighRoundhouseL = Make("hk_rh_left_M", "hk_rh_right_A", 1.00f, 0.45f, 1.28f, 1.24f, 1.30f, 1.45f, CombatLimbSide.Left, true, close: false, far: true, heavy: true);

    private static readonly SifuCombatMove KneeStrike = Make("knee strike", "knee strike", 1.00f, 0.32f, 0.95f, 1.14f, 1.25f, 1.15f, CombatLimbSide.Right, true, close: true, far: false, heavy: true);
    private static readonly SifuCombatMove SpinningElbow = Make("spinning elbow", "spinning elbow", 1.00f, 0.38f, 1.05f, 1.18f, 1.28f, 1.25f, CombatLimbSide.Right, false, close: true, far: false, heavy: true);
    private static readonly SifuCombatMove FrontSweep = Make("front sweep", "front sweep", 1.00f, 0.42f, 1.30f, 1.15f, 1.35f, 1.45f, CombatLimbSide.Right, true, close: false, far: true, heavy: true);

    // ---- Curated Pools ----
    private static readonly SifuCombatMove[] CounterPool = { HighUpperR, HighUpperL, PushKickL, SpinningElbow, BodyUpperL };
    private static readonly SifuCombatMove[] GapCloserPool = { HighSideKickL, HighSideKickR, LowKickL, PushKickL, BodyKickR };
    private static readonly SifuCombatMove[] BackPushPool = { PushKickL, PushKickR };
    private static readonly SifuCombatMove[] BackSweepPool = { FrontSweep, LowKickR, LowKickL };

    private static readonly SifuCombatMove[] LightStep1Pool = { JabL, CrossR, BodyHookL, LowKickL, HighHookL };
    private static readonly SifuCombatMove[] LightStep2Pool = { CrossR, BodyHookR, HighHookR, HighHookL, BodyUpperL, BodyHookL, LowKickR };
    private static readonly SifuCombatMove[] LightStep3Pool = { HighHookL, BodyUpperL, HighUpperL, BodyHookR, HighHookR, LowKickL, BodyKickR };
    private static readonly SifuCombatMove[] LightStep4Pool = { HighUpperR, HighUpperL, BodyKickR, BodyUpperL, PushKickL, PushKickR, HighHookR, SpinningElbow };
    private static readonly SifuCombatMove[] LightStep5FinisherPool = { HighRoundhouseR, HighRoundhouseL, HighSideKickL, HighSideKickR, BodyKickR, HighUpperR };

    private static readonly SifuCombatMove[] DelayStep2Pool = { BodyUpperL, PushKickL, PushKickR, BodyHookR, HighUpperR };
    private static readonly SifuCombatMove[] DelayStep3Pool = { BodyKickR, SpinningElbow, HighUpperR, HighUpperL };
    private static readonly SifuCombatMove[] DelayStep45Pool = { FrontSweep, HighSideKickL, HighSideKickR, HighRoundhouseL, HighRoundhouseR };

    private static readonly SifuCombatMove[] HeavyStep1Pool = { BodyUpperL, PushKickL, PushKickR, BodyHookR };
    private static readonly SifuCombatMove[] HeavyStep2Pool = { SpinningElbow, BodyKickR, HighUpperR, HighUpperL };
    private static readonly SifuCombatMove[] HeavyStep3Pool = { FrontSweep, HighSideKickL, HighRoundhouseR, HighRoundhouseL };

    // Anti-repeat history
    private const int RecentHistorySize = 4;
    private readonly string[] recentStates = new string[RecentHistorySize];
    private int recentWriteIdx;
    private readonly Dictionary<int, string> lastStatePerStep = new Dictionary<int, string>(8);
    private string lastStateName = string.Empty;
    private CombatLimbSide lastSide = CombatLimbSide.Right;
    private bool hasLastSide;
    private readonly System.Random rng;

    public SifuComboResolver(int? seed = null)
    {
        rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
    }

    public void ResetChainMemory()
    {
        hasLastSide = false;
    }

    public SifuResolvedAttack Resolve(SifuAttackRequestContext ctx, Func<string, bool> hasAnimatorState = null)
    {
        SifuCombatMove[] pool;
        SifuAttackContextTag tag;
        bool treatAsHeavyImpact = ctx.IsHeavy;

        // 1. Contextual Overrides (highest priority for Sifu feel)
        if (ctx.Step == 1 && ctx.IsCounterWindow)
        {
            pool = CounterPool;
            tag = SifuAttackContextTag.Counter;
            treatAsHeavyImpact = true;
        }
        else if (ctx.HoldingBackFromTarget && ctx.HasTarget)
        {
            if (ctx.Step <= 2 && !ctx.IsHeavy)
            {
                pool = BackPushPool;
                tag = SifuAttackContextTag.BackPush;
                treatAsHeavyImpact = true;
            }
            else
            {
                pool = BackSweepPool;
                tag = SifuAttackContextTag.BackSweep;
                treatAsHeavyImpact = true;
            }
        }
        else if (ctx.Step == 1 && !ctx.IsHeavy && (ctx.WasSprinting || (ctx.HasTarget && ctx.TargetDistance >= 2.15f && ctx.TargetDistance <= 4.8f)))
        {
            pool = GapCloserPool;
            tag = SifuAttackContextTag.GapCloser;
            treatAsHeavyImpact = false;
        }
        // 2. Heavy or L->H Mixed Branching
        else if (ctx.IsHeavy)
        {
            tag = SifuAttackContextTag.HeavyBranch;
            treatAsHeavyImpact = true;
            if (ctx.PreviousLightStep >= 3 || ctx.Step >= 3)
            {
                pool = HeavyStep3Pool;
                tag = SifuAttackContextTag.Finisher;
            }
            else if (ctx.PreviousLightStep == 2 || ctx.Step == 2)
            {
                pool = HeavyStep2Pool;
            }
            else
            {
                pool = HeavyStep1Pool;
            }
        }
        // 3. Sifu Delay Combo Branch (L ... L pause beat)
        else if (ctx.IsDelayBeat && ctx.Step >= 2)
        {
            tag = SifuAttackContextTag.DelayBranch;
            treatAsHeavyImpact = true;
            pool = ctx.Step switch
            {
                2 => DelayStep2Pool,
                3 => DelayStep3Pool,
                _ => DelayStep45Pool
            };
        }
        // 4. Dynamic 5-Hit Martial Arts Flow
        else
        {
            tag = ctx.Step >= 5 ? SifuAttackContextTag.Finisher : SifuAttackContextTag.Flow;
            treatAsHeavyImpact = ctx.Step >= 5;
            pool = ctx.Step switch
            {
                1 => LightStep1Pool,
                2 => LightStep2Pool,
                3 => LightStep3Pool,
                4 => LightStep4Pool,
                _ => LightStep5FinisherPool
            };
        }

        SifuCombatMove chosen = SelectWeightedMove(pool, ctx, hasAnimatorState);

        // Standard light flow hits keep baseline 1.0x damage/posture so combat balance stays exact;
        // special contextual / delay / counter / finisher strikes carry distinct impact punch.
        if (tag == SifuAttackContextTag.Flow)
        {
            chosen.DamageScale = 1.0f;
            chosen.PostureScale = 1.0f;
        }
        else if (tag == SifuAttackContextTag.Counter)
        {
            chosen.DamageScale *= 1.15f;
            chosen.PostureScale *= 1.25f;
            chosen.KnockbackScale *= 1.20f;
        }
        else if (tag == SifuAttackContextTag.DelayBranch)
        {
            chosen.DamageScale *= 1.14f;
            chosen.PostureScale *= 1.25f;
            chosen.KnockbackScale *= 1.20f;
        }
        else if (tag == SifuAttackContextTag.BackPush)
        {
            chosen.KnockbackScale *= 1.25f;
        }

        RecordSelection(chosen, ctx.Step, ctx.IsHeavy);

        return new SifuResolvedAttack
        {
            Move = chosen,
            ContextTag = tag,
            TreatAsHeavyImpact = treatAsHeavyImpact || chosen.IsHeavyFeel && tag != SifuAttackContextTag.Flow
        };
    }

    private SifuCombatMove SelectWeightedMove(SifuCombatMove[] pool, SifuAttackRequestContext ctx, Func<string, bool> hasAnimatorState)
    {
        int stepKey = ctx.IsHeavy ? (100 + ctx.Step) : ctx.Step;
        lastStatePerStep.TryGetValue(stepKey, out string prevAtStep);

        bool isClose = ctx.HasTarget && ctx.TargetDistance > 0f && ctx.TargetDistance <= 1.15f;
        bool isMidFar = ctx.HasTarget && ctx.TargetDistance >= 1.65f;

        float totalWeight = 0f;
        Span<float> weights = stackalloc float[pool.Length];

        for (int i = 0; i < pool.Length; i++)
        {
            SifuCombatMove m = pool[i];
            if (hasAnimatorState != null && !hasAnimatorState(m.StateName))
            {
                weights[i] = 0f;
                continue;
            }

            // Hard avoid repeating the exact current move back-to-back
            if (string.Equals(m.StateName, lastStateName, StringComparison.OrdinalIgnoreCase))
            {
                weights[i] = 0.0001f;
                totalWeight += weights[i];
                continue;
            }

            float w = 1.0f;

            // Natural Left <-> Right martial-arts limb alternation
            if (hasLastSide)
            {
                w *= (m.Side != lastSide) ? 3.2f : 0.45f;
            }
            else if (ctx.Step == 1 && m.StateName == JabL.StateName && !isMidFar)
            {
                // Slight classic boxing/Sifu bias for crisp Left Jab opener, while still letting others shine
                w *= 1.35f;
            }

            // Anti-repeat across recent hits and previous combo's same step
            int recentHitsAgo = FindRecentRecency(m.StateName);
            if (recentHitsAgo == 1) w *= 0.12f;
            else if (recentHitsAgo == 2) w *= 0.30f;
            else if (recentHitsAgo >= 3) w *= 0.55f;

            if (!string.IsNullOrEmpty(prevAtStep) && string.Equals(m.StateName, prevAtStep, StringComparison.OrdinalIgnoreCase))
            {
                w *= 0.18f;
            }

            // Distance affinity
            if (isClose)
            {
                w *= m.IsCloseRange ? 1.65f : 0.65f;
            }
            else if (isMidFar)
            {
                w *= m.IsLongRange ? 1.75f : 0.75f;
            }

            // Keep early light flow crisp (punches slightly favored on steps 1-2, kicks ramp up on 3-5)
            if (!ctx.IsHeavy && ctx.Step <= 2 && m.IsKick && !isMidFar)
            {
                w *= 0.60f;
            }

            weights[i] = w;
            totalWeight += w;
        }

        if (totalWeight <= 0f)
        {
            return pool[0];
        }

        double roll = rng.NextDouble() * totalWeight;
        float acc = 0f;
        for (int i = 0; i < pool.Length; i++)
        {
            if (weights[i] <= 0f) continue;
            acc += weights[i];
            if (roll <= acc)
            {
                return pool[i];
            }
        }

        for (int i = pool.Length - 1; i >= 0; i--)
        {
            if (weights[i] > 0f) return pool[i];
        }
        return pool[0];
    }

    private int FindRecentRecency(string stateName)
    {
        for (int age = 1; age <= RecentHistorySize; age++)
        {
            int idx = (recentWriteIdx - age + RecentHistorySize * 4) % RecentHistorySize;
            if (string.Equals(recentStates[idx], stateName, StringComparison.OrdinalIgnoreCase))
            {
                return age;
            }
        }
        return 0;
    }

    private void RecordSelection(SifuCombatMove move, int step, bool isHeavy)
    {
        lastStateName = move.StateName;
        lastSide = move.Side;
        hasLastSide = true;

        recentStates[recentWriteIdx] = move.StateName;
        recentWriteIdx = (recentWriteIdx + 1) % RecentHistorySize;

        int stepKey = isHeavy ? (100 + step) : step;
        lastStatePerStep[stepKey] = move.StateName;
    }

    private static SifuCombatMove Make(
        string stateName, string clipName, float stateSpeed, float hitTimingRatio, float stopDistance,
        float dmgScale, float postureScale, float kbScale, CombatLimbSide side,
        bool isKick, bool close, bool far, bool heavy)
    {
        return new SifuCombatMove
        {
            StateName = stateName,
            ClipName = clipName,
            StateSpeed = stateSpeed,
            HitTimingRatio = hitTimingRatio,
            StopDistance = stopDistance,
            DamageScale = dmgScale,
            PostureScale = postureScale,
            KnockbackScale = kbScale,
            Side = side,
            IsKick = isKick,
            IsCloseRange = close,
            IsLongRange = far,
            IsHeavyFeel = heavy
        };
    }
}
