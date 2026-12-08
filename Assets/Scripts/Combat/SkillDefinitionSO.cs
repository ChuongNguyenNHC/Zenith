using UnityEngine;

public enum SkillVfxStyle
{
    FiveInchPunch = 0,
    CrescentKick = 1,
    ChargeFist = 2,
    JumpingUppercut = 3,
    WebsterSideKick = 4,
    SuperBlast = 5
}

/// <summary>
/// ScriptableObject definition for a learnable Master NPC martial-arts skill.
/// Stored under Assets/Resources/Skills/ so PlayerSkillService can load them at runtime.
/// </summary>
[CreateAssetMenu(menuName = "Zenith/Combat/Skill Definition")]
public class SkillDefinitionSO : ScriptableObject
{
    [Header("Identity & UI")]
    public string skillId;
    public string displayName;
    public string tierTag = "Võ học  •  Nhập Môn";
    [TextArea(2, 3)]
    public string masterQuote;
    [TextArea(2, 4)]
    public string description;
    [TextArea(1, 3)]
    public string effectSummary;
    public Sprite icon;

    [Header("Unlock & Slot")]
    public int goldCost = 250;
    public string[] prerequisiteSkillIds;
    [Range(0, 7)]
    public int recommendedSlotIndex = 4;

    [Header("Combat & Animation")]
    public string animStateName;
    public float cooldown = 5.0f;
    public float hpDamage = 40f;
    public float postureDamage = 30f;
    public float knockbackForce = 14f;
    public float lungeRange = 3.0f;
    public float stopDistance = 1.15f;
    public float aoeRadius = 0f;
    [Range(0.1f, 0.95f)]
    public float hitTimingRatio = 0.40f;
    [Tooltip("Optional multi-hit normalized timestamps (0..1). When populated, each entry triggers a distinct hit.")]
    public float[] hitTimingRatios;
    [Tooltip("Optional relative damage/posture share per hit (auto-normalized). Leave empty for equal split.")]
    public float[] hitDamageWeights;
    [Range(0.05f, 1f)]
    [Tooltip("Knockback multiplier on non-final hits of a multi-hit combo so targets stay in range.")]
    public float multiHitNonFinalKnockbackScale = 0.20f;
    public float attackSpeedScale = 1.0f;

    public int HitCount => (hitTimingRatios != null && hitTimingRatios.Length > 0) ? hitTimingRatios.Length : 1;

    public float GetHitTimingRatio(int hitIndex)
    {
        if (hitTimingRatios != null && hitTimingRatios.Length > 0)
        {
            int idx = Mathf.Clamp(hitIndex, 0, hitTimingRatios.Length - 1);
            return Mathf.Clamp(hitTimingRatios[idx], 0.05f, 0.96f);
        }
        return Mathf.Clamp(hitTimingRatio, 0.05f, 0.96f);
    }

    public float GetLastHitTimingRatio()
    {
        return GetHitTimingRatio(HitCount - 1);
    }

    public float GetHitDamageShare(int hitIndex)
    {
        int count = HitCount;
        if (count <= 1) return 1f;
        if (hitDamageWeights != null && hitDamageWeights.Length >= count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                sum += Mathf.Max(0f, hitDamageWeights[i]);
            }
            if (sum > 0.0001f)
            {
                int idx = Mathf.Clamp(hitIndex, 0, count - 1);
                return Mathf.Max(0f, hitDamageWeights[idx]) / sum;
            }
        }
        return 1f / count;
    }

    [Header("Special Mechanics")]
    public float startupInvulnDuration = 0f;
    public float structureRestoreOnHit = 0f;
    public float structureRestoreOnCast = 0f;
    public float avoidCounterBonusPct = 0f;
    public float tempoSlowMultiplier = 1.0f;
    public float tempoSlowDuration = 0f;
    public bool grantsHyperArmor = false;
    public bool piercesGuard = false;

    [Header("VFX & Audio")]
    public SkillVfxStyle vfxStyle = SkillVfxStyle.FiveInchPunch;
    public GameObject customImpactPrefab;
    public AudioClip castSfx;
    public AudioClip impactSfx;
}
