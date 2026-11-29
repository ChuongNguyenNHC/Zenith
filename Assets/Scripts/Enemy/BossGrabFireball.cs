using UnityEngine;

/// <summary>A grab-owned, world-space projectile. Damage happens at arrival, never at spawn.</summary>
[DisallowMultipleComponent]
public sealed class BossGrabFireball : MonoBehaviour
{
    BossCinematicDirector director;
    float remainingLife;
    public bool IsFlying { get; private set; }
    public float Speed { get; private set; }

    public void Launch(BossCinematicDirector owner, float speed = 18)
    {
        director = owner;
        Speed = Mathf.Max(1, speed);
        remainingLife = 1.5f;
        IsFlying = true;
        foreach (var trail in GetComponentsInChildren<TrailRenderer>()) trail.Clear();
    }

    void Update()
    {
        if (!IsFlying) return;
        if (!director || !director.isActiveAndEnabled || !director.GrabPlaying)
        {
            Cancel();
            return;
        }
        // Share the director's bounded unscaled clock so readback/import stalls cannot
        // consume the entire barrage or teleport a newly spawned projectile to its target.
        float dt = director.GrabFrameDelta;
        remainingLife -= dt;
        if (remainingLife <= 0)
        {
            Cancel();
            return;
        }
        Vector3 aim = director.GrabVictimChest;
        Vector3 direction = aim - transform.position;
        float step = Speed * dt;
        if (direction.sqrMagnitude <= (step + .08f) * (step + .08f))
        {
            transform.position = aim;
            IsFlying = false;
            var owner = director;
            director = null;
            owner.GrabFireballImpact(this);
            Destroy(gameObject);
            return;
        }
        transform.SetPositionAndRotation(transform.position + direction.normalized * step, Quaternion.LookRotation(direction));
    }

    public void Cancel()
    {
        IsFlying = false;
        director = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void OnDisable()
    {
        IsFlying = false;
        director = null;
    }
}
