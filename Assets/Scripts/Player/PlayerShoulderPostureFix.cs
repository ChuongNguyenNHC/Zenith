using UnityEngine;

/// <summary>
/// Corrects NewMC_Rigged's high, rear-set clavicles at runtime across all Humanoid animations
/// by lowering and shifting both shoulders slightly forward in UpperChest space while preserving
/// upper-arm swing direction so attacks, guards, and locomotion stay accurate.
/// </summary>
[DefaultExecutionOrder(20)]
[RequireComponent(typeof(Animator))]
public class PlayerShoulderPostureFix : MonoBehaviour
{
    [Header("Shoulder Bone Correction (Both Sides)")]
    [Tooltip("Hạ thấp 2 xương đòn xuống dưới (mét, theo trục Y của UpperChest)")]
    [Range(0f, 0.08f)]
    [SerializeField] private float shoulderLowerOffset = 0.030f;

    [Tooltip("Đưa 2 xương đòn xích lên phía trước (mét, theo trục Z của UpperChest)")]
    [Range(-0.04f, 0.08f)]
    [SerializeField] private float shoulderForwardOffset = 0.032f;

    [Tooltip("Góc hạ vai tự nhiên quanh trục trước-sau của ngực (độ)")]
    [Range(0f, 25f)]
    [SerializeField] private float shoulderDropAngle = 10.0f;

    [Tooltip("Góc xoay vai hướng nhẹ về trước (độ)")]
    [Range(-15f, 25f)]
    [SerializeField] private float shoulderForwardAngle = 8.0f;

    [Tooltip("Tỷ lệ giữ nguyên hướng cánh tay trên sau khi chỉnh xương đòn (tránh lệch đòn đánh/thủ)")]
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
        Vector3 localDelta = new Vector3(0f, -shoulderLowerOffset, shoulderForwardOffset);

        if (leftClavicle != null)
        {
            Quaternion armWorldBefore = leftUpperArm != null ? leftUpperArm.rotation : Quaternion.identity;

            leftClavicle.localPosition = leftClavicleBaseLocalPos + localDelta;
            leftClavicle.rotation =
                Quaternion.AngleAxis(shoulderDropAngle, chestFwd) *
                Quaternion.AngleAxis(shoulderForwardAngle, chestUp) *
                leftClavicle.rotation;

            if (leftUpperArm != null && preserveUpperArmDirection > 0.001f)
            {
                leftUpperArm.rotation = Quaternion.Slerp(leftUpperArm.rotation, armWorldBefore, preserveUpperArmDirection);
            }
        }

        if (rightClavicle != null)
        {
            Quaternion armWorldBefore = rightUpperArm != null ? rightUpperArm.rotation : Quaternion.identity;

            rightClavicle.localPosition = rightClavicleBaseLocalPos + localDelta;
            rightClavicle.rotation =
                Quaternion.AngleAxis(-shoulderDropAngle, chestFwd) *
                Quaternion.AngleAxis(-shoulderForwardAngle, chestUp) *
                rightClavicle.rotation;

            if (rightUpperArm != null && preserveUpperArmDirection > 0.001f)
            {
                rightUpperArm.rotation = Quaternion.Slerp(rightUpperArm.rotation, armWorldBefore, preserveUpperArmDirection);
            }
        }
    }
}
