using UnityEngine;

/// <summary>
/// Humanoid Foot IK for Player (must sit on the same GameObject as the Animator, with Base Layer IK Pass enabled).
/// Plants both feet onto slopes, rocks, and stairs while Idle/Walking/Running and drops the pelvis smoothly
/// so the lower leg never hyper-extends. Automatically fades cleanly to 0 during attacks, kicks, dodges,
/// avoids, jumps, airborne states, and grabs so combat animations stay 100% crisp.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerFootIK : MonoBehaviour
{
    [Header("Foot IK Tuning")]
    [Tooltip("Chiều cao từ lòng bàn chân lên khớp mắt cá (đo thực tế trên TrueMCRigged = 0.082m)")]
    [SerializeField] private float footSoleOffset = 0.082f;

    [Tooltip("Độ cao bắt đầu bắn raycast phía trên bàn chân")]
    [SerializeField] private float raycastStartHeight = 0.60f;

    [Tooltip("Chiều dài tối đa của raycast dò mặt đất")]
    [SerializeField] private float raycastDistance = 1.20f;

    [Tooltip("Độ hạ hông tối đa khi đứng trên dốc / cầu thang (mét)")]
    [SerializeField] private float maxPelvisDrop = 0.36f;

    [Tooltip("Độ nâng hông tối đa khi cả 2 chân đứng trên bề mặt cao hơn (mét)")]
    [SerializeField] private float maxPelvisLift = 0.10f;

    [Tooltip("Góc nghiêng tối đa của cổ chân theo sườn dốc (độ)")]
    [SerializeField] private float maxFootSlopeAngle = 32f;

    [Tooltip("Tốc độ làm mượt độ cao hông và bàn chân")]
    [SerializeField] private float smoothSpeed = 16f;

    [Tooltip("Chiều cao bàn chân so với gốc (root) bắt đầu nhả IK khi đang nhấc chân bước")]
    [SerializeField] private float swingFadeStartHeight = 0.12f;

    [Tooltip("Chiều cao bàn chân so với gốc nhả hẳn IK về 0 khi đang vung chân")]
    [SerializeField] private float swingFadeEndHeight = 0.25f;

    private Animator animator;
    private PlayerController player;
    private Transform playerRoot;

    private float globalIKWeight;
    private float smoothedPelvisOffset;
    private float smoothedLeftFootY;
    private float smoothedRightFootY;
    private bool initializedFootY;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[12];

    private void Awake()
    {
        animator = GetComponent<Animator>();
        player = GetComponentInParent<PlayerController>();
        playerRoot = player != null ? player.transform : transform;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || !animator.isHuman) return;

        float dt = Time.deltaTime;
        bool wantIK = player == null ||
            (player.IsGrounded
             && !player.IsAirborne
             && !player.IsJumping
             && !player.IsAttacking
             && !player.IsDodging
             && !player.IsAvoiding
             && !player.IsGrabbed
             && !player.IsCinematicLocked);

        float fadeRate = wantIK ? 10f : 24f;
        globalIKWeight = Mathf.MoveTowards(globalIKWeight, wantIK ? 1f : 0f, fadeRate * dt);

        if (globalIKWeight <= 0.005f)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
            smoothedPelvisOffset = Mathf.Lerp(smoothedPelvisOffset, 0f, 1f - Mathf.Exp(-14f * dt));
            initializedFootY = false;
            return;
        }

        float rootY = transform.position.y;
        bool isIdle = player == null || player.CurrentPlanarSpeed < 0.15f;

        bool leftHit = SolveFoot(AvatarIKGoal.LeftFoot, rootY, isIdle,
            out Vector3 leftTargetPos, out Quaternion leftTargetRot, out float leftPlantW, out float leftDeltaY);
        bool rightHit = SolveFoot(AvatarIKGoal.RightFoot, rootY, isIdle,
            out Vector3 rightTargetPos, out Quaternion rightTargetRot, out float rightPlantW, out float rightDeltaY);

        if (!initializedFootY)
        {
            smoothedLeftFootY = leftTargetPos.y;
            smoothedRightFootY = rightTargetPos.y;
            initializedFootY = true;
        }

        float smoothAlpha = 1f - Mathf.Exp(-smoothSpeed * dt);

        // Pelvis follows the lower planted foot so the leg never hyper-extends on slopes or steps
        float targetPelvisOffset = 0f;
        if (leftHit && rightHit)
        {
            float lowerDelta = Mathf.Min(leftDeltaY, rightDeltaY);
            targetPelvisOffset = Mathf.Clamp(lowerDelta, -maxPelvisDrop, maxPelvisLift);
        }
        else if (leftHit)
        {
            targetPelvisOffset = Mathf.Clamp(leftDeltaY, -maxPelvisDrop, maxPelvisLift);
        }
        else if (rightHit)
        {
            targetPelvisOffset = Mathf.Clamp(rightDeltaY, -maxPelvisDrop, maxPelvisLift);
        }

        float pelvisScale = isIdle ? 1.0f : 0.65f;
        smoothedPelvisOffset = Mathf.Lerp(smoothedPelvisOffset, targetPelvisOffset * pelvisScale * globalIKWeight, smoothAlpha);

        if (Mathf.Abs(smoothedPelvisOffset) > 0.0005f)
        {
            Vector3 bodyPos = animator.bodyPosition;
            bodyPos.y += smoothedPelvisOffset;
            animator.bodyPosition = bodyPos;
        }

        ApplyFootGoal(AvatarIKGoal.LeftFoot, leftHit, leftTargetPos, leftTargetRot, leftPlantW, smoothAlpha, ref smoothedLeftFootY);
        ApplyFootGoal(AvatarIKGoal.RightFoot, rightHit, rightTargetPos, rightTargetRot, rightPlantW, smoothAlpha, ref smoothedRightFootY);
    }

    private bool SolveFoot(
        AvatarIKGoal goal,
        float rootY,
        bool isIdle,
        out Vector3 targetPos,
        out Quaternion targetRot,
        out float plantWeight,
        out float groundDeltaY)
    {
        Vector3 animPos = animator.GetIKPosition(goal);
        Quaternion animRot = animator.GetIKRotation(goal);

        targetPos = animPos;
        targetRot = animRot;
        groundDeltaY = 0f;

        // Height of animated ankle above root baseline (0 when planted at footSoleOffset)
        float animLift = Mathf.Max(0f, (animPos.y - rootY) - footSoleOffset);
        plantWeight = isIdle
            ? 1f
            : 1f - Mathf.InverseLerp(swingFadeStartHeight, swingFadeEndHeight, animLift);

        Vector3 rayOrigin = new Vector3(animPos.x, rootY + raycastStartHeight, animPos.z);
        int count = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, hitBuffer, raycastDistance, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore);
        if (count <= 0) return false;

        int bestIdx = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null) continue;
            if (col.transform == playerRoot || col.transform.IsChildOf(playerRoot)) continue;
            if (hitBuffer[i].distance < bestDist)
            {
                bestDist = hitBuffer[i].distance;
                bestIdx = i;
            }
        }

        if (bestIdx < 0) return false;

        RaycastHit hit = hitBuffer[bestIdx];
        float desiredFootY = hit.point.y + footSoleOffset;
        groundDeltaY = hit.point.y - rootY;

        targetPos = new Vector3(animPos.x, desiredFootY, animPos.z);

        // Clamp ground normal tilt so steep wall edges never break the ankle
        Vector3 normal = hit.normal;
        float angle = Vector3.Angle(Vector3.up, normal);
        if (angle > maxFootSlopeAngle)
        {
            normal = Vector3.Slerp(Vector3.up, normal, maxFootSlopeAngle / angle).normalized;
        }
        targetRot = Quaternion.FromToRotation(Vector3.up, normal) * animRot;
        return true;
    }

    private void ApplyFootGoal(
        AvatarIKGoal goal,
        bool hasHit,
        Vector3 targetPos,
        Quaternion targetRot,
        float plantWeight,
        float smoothAlpha,
        ref float smoothedY)
    {
        float w = hasHit ? globalIKWeight * plantWeight : 0f;
        if (w <= 0.005f)
        {
            smoothedY = targetPos.y;
            animator.SetIKPositionWeight(goal, 0f);
            animator.SetIKRotationWeight(goal, 0f);
            return;
        }

        smoothedY = Mathf.Lerp(smoothedY, targetPos.y, smoothAlpha);
        Vector3 finalPos = new Vector3(targetPos.x, smoothedY, targetPos.z);

        animator.SetIKPositionWeight(goal, w);
        animator.SetIKRotationWeight(goal, w * 0.85f);
        animator.SetIKPosition(goal, finalPos);
        animator.SetIKRotation(goal, targetRot);
    }
}
