using UnityEngine;

/// <summary>
/// Optional combat hook implemented by enemies that can receive accessory-driven
/// bonus Structure damage (Parry T1, Guard Reflect T2) and tempo slow (Avoid T2).
/// </summary>
public interface IAccessoryStatusTarget
{
    void ApplyBonusStructureDamage(float amount, Vector3 pushDirection);
    void ApplyTempoSlow(float speedMultiplier, float duration);
}
