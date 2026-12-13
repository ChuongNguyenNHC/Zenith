using UnityEngine;

/// <summary>
/// Pulls the player rig's wide/outward-set clavicles and upper-arm pivots neatly inward toward
/// the torso at runtime across all Humanoid animations (Walk, Run, Idle, Combat) so the shoulders
/// sit naturally against the ribcage without flaring out or clipping.
/// </summary>
[DefaultExecutionOrder(20)]
[RequireComponent(typeof(Animator))]
public class PlayerShoulderPostureFix : MonoBehaviour
{
    [Header("Shoulder & Upper-Arm Inward Pull (Both Sides)")]
    [Tooltip("Kéo 2 xương đòn (Clavicle) vào sát cột sống hơn (mét, theo trục X của UpperChest)")]
    [Range(0f, 0.06f)]
    [SerializeField] private float clavicleInwardOffset = 0.024f;

    [Tooltip("Thu ngắn khoảng cách từ Clavicle ra UpperArm để khớp vai ôm sát thân (mét)")]
    [Range(0f, 0.06f)]
    [SerializeField] private float upperArmInwardOffset = 0.022f;

    [Tooltip("Hạ thấp 2 xương đòn xuống dưới (mét, theo trục Y của UpperChest)")]
    [Range(0f, 0.08f)]
    [SerializeField] private float shoulderLowerOffset = 0.012f;

    [Tooltip("Đưa 2 xương đòn xích nhẹ về phía trước (mét, theo trục Z của UpperChest)")]
    [Range(-0.04f, 0.08f)]
    [SerializeField] private float shoulderForwardOffset = 0.016f;

    [Header("Optional Angle Polish")]
    [Tooltip("Góc khép nhẹ cánh tay trên vào thân quanh trục trước-sau của ngực (độ)")]
    [Range(0f, 15f)]
    [SerializeField] private float upperArmAdductionAngle = 3.0f;

    [Tooltip("Góc hạ vai tự nhiên quanh trục trước-sau của ngực (độ)")]
    [Range(0f, 25f)]
    [SerializeField] private float shoulderDropAngle = 0f;

    [Tooltip("Góc xoay vai hướng nhẹ về trước (độ)")]
    [Range(-15f, 25f)]
    [SerializeField] private float shoulderForwardAngle = 0f;

    [Tooltip("Tỷ lệ giữ nguyên hướng cánh tay trên khi xoay xương đòn")]
    [Range(0f, 1f)]
    [SerializeField] private float preserveUpperArmDirection = 0.65f;

    private Animator animator;
    private Transform upperChest;
    private Transform leftClavicle;
    private Transform rightClavicle;
    private Transform leftUpperArm;
    private Transform rightUpperArm;

    private Vector3 leftClavicleBaseLocalPos;
    private Vector3 rightClavicleBaseLocalPos;
    private Vector3 leftUpperArmBaseLocalPos;
    private Vector3 rightUpperArmBaseLocalPos;
    private bool initialized;

    private void Awake()
    {
        CacheBones();
    }

    private void CacheBones()
    {
        animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman) return;

        upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                     ?? animator.GetBoneTransform(HumanBodyBones.Chest);
        leftClavicle = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        rightClavicle = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

        if (leftClavicle != null) leftClavicleBaseLocalPos = leftClavicle.localPosition;
        if (rightClavicle != null) rightClavicleBaseLocalPos = rightClavicle.localPosition;
        if (leftUpperArm != null) leftUpperArmBaseLocalPos = leftUpperArm.localPosition;
        if (rightUpperArm != null) rightUpperArmBaseLocalPos = rightUpperArm.localPosition;
        initialized = upperChest != null && (leftClavicle != null || rightClavicle != null);
    }

    private void LateUpdate()
    {
        if (!initialized)
        {
            CacheBones();
            if (!initialized) return;
        }

        Vector3 chestFwd = upperChest.forward;
        Vector3 chestUp = upperChest.up;

        if (leftClavicle != null)
        {
            ApplySide(
                leftClavicle,
                leftClavicleBaseLocalPos,
                leftUpperArm,
                leftUpperArmBaseLocalPos,
                chestFwd,
                chestUp,
                sideSign: 1f);
        }

        if (rightClavicle != null)
        {
            ApplySide(
                rightClavicle,
                rightClavicleBaseLocalPos,
                rightUpperArm,
                rightUpperArmBaseLocalPos,
                chestFwd,
                chestUp,
                sideSign: -1f);
        }
    }

    private void ApplySide(
        Transform clavicle,
        Vector3 clavicleBaseLocalPos,
        Transform upperArm,
        Vector3 upperArmBaseLocalPos,
        Vector3 chestFwd,
        Vector3 chestUp,
        float sideSign)
    {
        // Pull clavicle toward X=0 in UpperChest local space regardless of side sign
        float inwardDirX = clavicleBaseLocalPos.x < 0f ? 1f : -1f;
        clavicle.localPosition = clavicleBaseLocalPos + new Vector3(
            inwardDirX * clavicleInwardOffset,
            -shoulderLowerOffset,
            shoulderForwardOffset);

        if (upperArm != null && upperArmInwardOffset > 0.0001f)
        {
            float baseLen = upperArmBaseLocalPos.magnitude;
            if (baseLen > 0.001f)
            {
                float targetLen = Mathf.Max(0.02f, baseLen - upperArmInwardOffset);
                upperArm.localPosition = upperArmBaseLocalPos * (targetLen / baseLen);
            }
        }

        if (Mathf.Abs(shoulderDropAngle) > 0.01f || Mathf.Abs(shoulderForwardAngle) > 0.01f)
        {
            Quaternion armWorldBefore = upperArm != null ? upperArm.rotation : Quaternion.identity;

            clavicle.rotation =
                Quaternion.AngleAxis(sideSign * shoulderDropAngle, chestFwd) *
                Quaternion.AngleAxis(sideSign * shoulderForwardAngle, chestUp) *
                clavicle.rotation;

            if (upperArm != null && preserveUpperArmDirection > 0.001f)
            {
                upperArm.rotation = Quaternion.Slerp(upperArm.rotation, armWorldBefore, preserveUpperArmDirection);
            }
        }

        if (upperArm != null && Mathf.Abs(upperArmAdductionAngle) > 0.01f)
        {
            upperArm.rotation = Quaternion.AngleAxis(sideSign * upperArmAdductionAngle, chestFwd) * upperArm.rotation;
        }
    }
}
