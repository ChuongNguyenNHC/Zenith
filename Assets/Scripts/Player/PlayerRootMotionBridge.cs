using UnityEngine;

/// <summary>
/// Sits on the child rig GameObject carrying the Player's Animator (e.g. NewMC_Rigged).
/// Intercepts Humanoid root motion during attacks/skills so the Animator never detaches the
/// visual mesh from the Player root, forwarding planar XZ root motion cleanly to
/// <see cref="PlayerController.ConsumeAttackRootMotion"/> where it is filtered against
/// enemy bodies and executed through CharacterController.Move.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerRootMotionBridge : MonoBehaviour
{
    private Animator animator;
    private PlayerController player;
    private Vector3 initialLocalPosition;
    private Quaternion initialLocalRotation;
    private bool cachedInitialTransform;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        player = GetComponentInParent<PlayerController>();
        CacheInitialLocalTransform();
    }

    private void CacheInitialLocalTransform()
    {
        if (cachedInitialTransform) return;
        initialLocalPosition = transform.localPosition;
        initialLocalRotation = transform.localRotation;
        cachedInitialTransform = true;
    }

    private void OnAnimatorMove()
    {
        if (animator == null) return;
        if (player == null)
        {
            player = GetComponentInParent<PlayerController>();
            if (player == null) return;
        }

        // Boss grabs directly control the character rig — leave untouched while grabbed.
        if (player.IsGrabbed) return;

        // Keep the visual rig firmly centered over the Player root CharacterController
        // so it can never drift ahead of the collider or rubber-band when a clip ends.
        if (cachedInitialTransform)
        {
            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
        }

        if (!player.ShouldConsumeAttackRootMotion) return;

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        Vector3 delta = animator.deltaPosition;
        delta.y = 0f;

        // Guard against single-frame crossfade / state-entry spikes.
        float maxStep = Mathf.Max(0.42f, 15.0f * dt);
        float sqrMag = delta.sqrMagnitude;
        if (sqrMag > maxStep * maxStep)
        {
            delta = delta.normalized * maxStep;
        }

        if (delta.sqrMagnitude > 0.0000001f)
        {
            player.ConsumeAttackRootMotion(delta);
        }
    }
}
