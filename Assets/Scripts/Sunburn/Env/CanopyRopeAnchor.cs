using UnityEngine;

/// <summary>
/// Breakable rope knot anchor implementing IDamageable so ThrowingKunaiProjectile [4] or melee
/// immediately releases the attached SunShadeCanopy without special-case combat raycasts.
/// </summary>
public sealed class CanopyRopeAnchor : MonoBehaviour, IDamageable
{
    [SerializeField] private SunShadeCanopy targetCanopy;
    public bool IsReleased { get; private set; }

    public void BindCanopy(SunShadeCanopy canopy)
    {
        targetCanopy = canopy;
    }

    public void MarkReleased()
    {
        IsReleased = true;
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        var rend = GetComponent<Renderer>();
        if (rend != null) rend.enabled = false;
    }

    public void TakeHit(Vector3 hitDirection, float knockbackForce)
    {
        if (IsReleased) return;
        IsReleased = true;
        if (targetCanopy != null)
        {
            targetCanopy.DeployImmediate(instant: false);
        }
        MarkReleased();
    }
}
