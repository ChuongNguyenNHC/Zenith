using UnityEngine;
public interface IBossDamageable : IDamageable
{
    void TakeCombatHit(Vector3 direction, float force, float hpDamage, float structureDamage, bool isHeavy, bool isAvoidCounter, bool isCritCounter = false);
}
