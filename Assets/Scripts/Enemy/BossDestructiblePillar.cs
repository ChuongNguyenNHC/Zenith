using UnityEngine;

public sealed class BossDestructiblePillar : MonoBehaviour
{
    public GameObject intactVisual, brokenRubble, shatterVfx;
    public Collider intactCollider;
    public bool IsBroken { get; private set; }
    public static event System.Action<Vector3> Shattered;

    public bool TryShatter(Vector3 impactDir)
    {
        if (IsBroken) return false;
        IsBroken = true;
        Shattered?.Invoke(transform.position);
        if (intactCollider) intactCollider.enabled = false;
        if (intactVisual) intactVisual.SetActive(false);
        if (brokenRubble) brokenRubble.SetActive(true);
        if (shatterVfx)
        {
            impactDir.y = 0;
            var rotation = impactDir.sqrMagnitude > .001f ? Quaternion.LookRotation(impactDir) : Quaternion.identity;
            var burst = Instantiate(shatterVfx, transform.position + Vector3.up * .08f, rotation);
            burst.transform.localScale *= .65f;
            Destroy(burst, 2.8f);
        }
        FindAnyObjectByType<ThirdPersonCamera>()?.AddImpactShake(.28f, .24f);
        return true;
    }
}
