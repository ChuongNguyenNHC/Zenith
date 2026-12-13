using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [Tooltip("Tốc độ đi bộ nhanh / jog nhẹ đầm kiểu hành động")]
    [SerializeField] private float walkSpeed = 2.7f;

    [Tooltip("Tốc độ chạy chính (upright athletic run, nhịp đầm)")]
    [SerializeField] private float sprintSpeed = 6.2f;

    [Tooltip("Tốc độ di chuyển khi đang thủ thế (Guard)")]
    [SerializeField] private float guardWalkSpeed = 2.2f;
    [SerializeField] private float maxClimbSlopeLimit = 36f;
    [SerializeField] private float steepSlopeSlideSpeed = 7.5f;
    private Vector3 groundContactNormal = Vector3.up;
    private Vector3 lastHitGroundNormal = Vector3.up;
    private int lastHitGroundFrame = -1;
    private bool isOnSteepSlope;

    [Tooltip("Gia tốc khởi động (vừa đủ đầm có quán tính mượt)")]
    [SerializeField] private float acceleration = 16.0f;

    [Tooltip("Lực hãm khi nhả phím di chuyển (dừng mượt có trọng lượng)")]
    [SerializeField] private float deceleration = 20.0f;

    [Tooltip("Thời gian làm mượt góc xoay tự do của nhân vật")]
    [SerializeField] private float rotationSmoothTime = 0.06f;

    [Tooltip("Độ nghiêng thân trên nhẹ khi chạy (độ)")]
    [SerializeField] private float sprintForwardLeanAngle = 4.0f;

    [Tooltip("Độ nghiêng thân khi cua gắt (độ)")]
    [SerializeField] private float turnBankAngle = 5.0f;

    [Header("Dodge / Step-Dodge Settings")]
    [Tooltip("Tốc độ lướt né đòn (Space / C)")]
    [SerializeField] private float dodgeSpeed = 13.2f;

    [Tooltip("Thời lượng lướt né đòn (giây)")]
    [SerializeField] private float dodgeDuration = 0.25f;

    [Tooltip("Thời gian bất tử khi né đòn (I-frames)")]
    [SerializeField] private float dodgeInvulnDuration = 0.19f;

    [Tooltip("Thời gian hồi giữa hai lần né liên tiếp (giây)")]
    [SerializeField] private float dodgeCooldown = 0.14f;

    [Header("Sifu Avoid (Hold Q + Flick WASD) & Structure Settings")]
    [Tooltip("Thời lượng động tác lách/hụp/nhảy tại chỗ (Sifu Avoid)")]
    [SerializeField] private float avoidDuration = 0.34f;

    [Tooltip("Khung thời gian Avoid có hiệu lực tránh đòn")]
    [SerializeField] private float avoidActiveWindow = 0.30f;

    [Tooltip("Thời gian hồi giữa hai lần Avoid liên tiếp")]
    [SerializeField] private float avoidCooldown = 0.06f;

    [Tooltip("Thời gian mở cửa sổ phản công sau khi Avoid thành công")]
    [SerializeField] private float avoidCounterWindow = 0.85f;

    [Tooltip("Lượng Structure hồi lại mỗi lần Avoid chuẩn")]
    [SerializeField] private float avoidStructureRestore = 24f;

    [Tooltip("Lượng Structure tích tụ khi đỡ thường (Block)")]
    [SerializeField] private float blockStructureDamage = 24f;

    [Tooltip("Tốc độ hồi Structure tự nhiên")]
    [SerializeField] private float structureRecoveryRate = 18f;

    [Tooltip("Độ trễ trước khi Structure bắt đầu hồi")]
    [SerializeField] private float structureRecoveryDelay = 1.8f;

    [Tooltip("Thời gian choáng nếu vỡ Structure (Guard Break)")]
    [SerializeField] private float guardBreakDuration = 0.65f;

    [Header("Manual Target Lock-On Settings")]
    [SerializeField] private float lockOnMaxRange = 13.5f;
    [SerializeField] private float lockOnBreakRange = 16.0f;
    [SerializeField] private float lockOnStrafeSpeed = 3.0f;
    [SerializeField] private float lockOnRotationSpeed = 720f;

    [Header("Guard & Deflect (Parry) Settings")]
    [Tooltip("Cửa sổ thời gian bấm Q để Phản Đòn hoàn hảo (Parry/Deflect)")]
    [SerializeField] private float parryWindowDuration = 0.24f;

    [Header("Combo Settings (Light & Heavy)")]
    [Tooltip("Chuỗi 5 đòn đánh nhẹ (LMB)")]
    [SerializeField] private string[] comboStateNames = new string[]
    {
        "hp_straight_A",
        "hp_straight_right_A",
        "ho_hook_left_A",
        "hp_upper_right_A",
        "hk_rh_right_A"
    };

    [Tooltip("Chuỗi 3 đòn đánh nặng / quét trụ (RMB)")]
    [SerializeField] private string[] heavyComboStateNames = new string[]
    {
        "knee strike",
        "spinning elbow",
        "front sweep"
    };

    [Tooltip("Bật hệ thống đòn biến hóa kiểu SIFU (đòn ngữ cảnh theo khoảng cách/lùi/chạy/phản đòn + Delay Combo + pool 18 đòn luân phiên Trái/Phải)")]
    [SerializeField] private bool useDynamicSifuCombos = true;

    [Tooltip("Khoảng khựng tối thiểu (giây) sau đòn trước để kích hoạt nhánh Delay Combo kiểu SIFU (L ... L)")]
    [SerializeField] private float delayComboMinPause = 0.16f;

    [Tooltip("Khoảng khựng tối đa (giây) cho phép vào nhánh Delay Combo kiểu SIFU")]
    [SerializeField] private float delayComboMaxPause = 0.65f;

    public enum AttackEasingStyle
    {
        SifuSnap,
        EaseInOutExpo,
        EaseOutExpo,
        Linear
    }

    [Tooltip("Kiểu easing đường cong tốc độ animation đòn đánh (SifuSnap = lấy đà nén lò xo -> bung EaseInExpo cực gắt -> ghìm EaseOutQuart đầm tay)")]
    [SerializeField] private AttackEasingStyle attackEasingStyle = AttackEasingStyle.SifuSnap;

    [Tooltip("Hệ số tăng tốc độ ra đòn (1.0 = bình thường, 1.25 -> 1.4 = nhanh, dứt khoát chuẩn Sifu)")]
    [Range(0.8f, 2.0f)]
    [SerializeField] private float attackSpeedMultiplier = 1.35f;

    [Tooltip("Cửa sổ thời gian cho phép bấm nối tiếp combo (giây)")]
    [SerializeField] private float comboWindowTime = 1.8f;

    [Tooltip("Thời gian chuyển mượt giữa các đòn đánh")]
    [SerializeField] private float transitionDuration = 0.08f;

    [Tooltip("Tỷ lệ % thời lượng đòn đánh cho phép ngắt recovery để di chuyển ngay (WASD)")]
    [Range(0.5f, 1.0f)]
    [SerializeField] private float recoveryCancelRatio = 0.72f;

    [Header("Soft-Lock Settings")]
    [Tooltip("Bán kính tối đa để tự động phát hiện và hút vào kẻ địch (mét)")]
    [SerializeField] private float attackRange = 5.0f;

    [Tooltip("Tốc độ xoay mượt mặt về phía kẻ địch khi đấm (độ/giây)")]
    [SerializeField] private float softLockRotationSpeed = 1200.0f;

    [Tooltip("Khoảng cách dừng cho đòn đánh nhẹ")]
    [SerializeField] private float[] stopDistancesPerHit = new float[] { 0.95f, 1.05f, 0.92f, 0.98f, 1.28f };

    [Tooltip("Khoảng cách dừng cho đòn đánh nặng")]
    [SerializeField] private float[] heavyStopDistances = new float[] { 0.95f, 1.05f, 1.35f };

    [Tooltip("Thời điểm trúng đòn nhẹ theo % animation")]
    [SerializeField] private float[] hitTimingRatios = new float[] { 0.40f, 0.33f, 0.48f, 0.48f, 0.45f };

    [Tooltip("Thời điểm trúng đòn nặng theo % animation")]
    [SerializeField] private float[] heavyHitTimingRatios = new float[] { 0.32f, 0.38f, 0.42f };

    [Tooltip("Thời gian khựng hình khi va chạm (Hitstop)")]
    [SerializeField] private float hitstopDuration = 0.065f;

    [Tooltip("Tốc độ lướt áp sát vào kẻ địch")]
    [SerializeField] private float dashSpeed = 10.5f;

    [Header("Gravity & Grounding")]
    [SerializeField] private float gravity = -19.62f;

    [Header("Jump Settings")]
    [SerializeField] private float jumpHeight = 1.65f;
    [SerializeField] private float airControlMultiplier = 0.65f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;
    [SerializeField] private float jumpLandDuration = 0.16f;
    [SerializeField] private float jumpCooldown = 0.12f;

    [Header("References")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Animator animator;

    private CharacterController characterController;
    private PlayerInput playerInput;
    private InputAction moveAction;
    private InputAction sprintAction;
    private InputAction sprintToggleAction;
    private InputAction dodgeAction;
    private InputAction jumpAction;
    private InputAction parryGuardAction;
    private InputAction attackAction;
    private InputAction lockOnAction;
    private InputAction inventoryAction;
    private InputAction[] skillActions;
    private InputAction[] itemActions;
    private ThirdPersonCamera thirdPersonCamera;
    private Transform spineBone;

    private Vector2 moveInput;
    private Vector2 previousMoveInput;
    private bool isSprinting;
    private bool isGuarding;
    private bool wasGuardingLastFrame;
    private float parryWindowTimer;
    private float critCounterTimer;
    private const float CritCounterDuration = 1.6f;
    private GameObject critCounterGlow;
    private Material critCounterGlowMaterial;
    public bool HasCritCounterBuff => critCounterTimer > 0f;
    public event System.Action CritCounterLanded;
    private float guardBufferTimer;
    private const float GuardBufferDuration = .20f;
    private bool useTestInputOverride;

    // Shift (Hold = Run, Tap = Dodge when bound together) & Ctrl (Tap = Toggle Run, Hold = Run) state
    private const float TapThreshold = 0.22f;
    private const float HoldSprintActivationTime = 0.18f;
    private bool shiftHeld;
    private float shiftHoldTimer;
    private bool shiftTriggeredDodgeOnPress;
    private bool ctrlHeld;
    private float ctrlHoldTimer;
    private bool ctrlSprintToggled;
    private bool ctrlToggledOnThisPress;
    private bool ctrlToggleHasMoved;
    private float ctrlIdleStopTimer;

    // Skills (Q, F, G, H, Z, X, C, V)
    public struct SkillSlot
    {
        public string ActionName;
        public string DisplayName;
        public string AnimStateName;
        public float Cooldown;
        public float CooldownRemaining;
        public string SkillId;
    }

    private SkillSlot[] skillSlots;
    private SkillSlot[] defaultSkillSlots;
    private string lastSkillUsed = "";
    private float lastSkillBannerTimer;
    private string activeSkillStateName = "";
    private SkillDefinitionSO activeSkillDef;

    // Items (1, 2, 3, 4) & Inventory (Tab)
    public struct ItemSlot
    {
        public string ActionName;
        public string DisplayName;
        public string Description;
        public int Count;
        public int MaxCount;
    }

    private string lastItemUsed = "";
    private float lastItemBannerTimer;
    private bool isInventoryOpen;
    private float inventoryPriorTimeScale = 1f;
    private bool hasInventoryTimeScaleLock;
    private bool cachedInBossArena;
    private bool checkedBossArena;
    private static PlayerController activeInventoryOwner;
    public static event System.Action<PlayerController, bool> OnInventoryStateChanged;

    public bool IsInBossArena
    {
        get
        {
            if (!checkedBossArena)
            {
                checkedBossArena = true;
                cachedInBossArena = FindAnyObjectByType<LavaBossController>() != null;
            }
            return cachedInBossArena;
        }
    }

    // Accessory combat modifiers & passive timers
    private AccessoryCombatModifiers activeAccessoryMods;
    private float emberParryCounterTimer;
    private float tigerShieldTimer;
    private float tigerShieldCooldownTimer;
    private float ironSkinTimer;
    private float hyperArmorTimer;
    public bool HasHyperArmor => hyperArmorTimer > 0f;
    public const float IronSkinDuration = 1.5f;
    public const float TigerShieldDuration = 3.0f;
    public const float EmberCounterDuration = 3.0f;

    public event System.Action<int, bool> OnItemUsedVisual;
    public event System.Action OnSkillsCooldownResetVisual;
    public event System.Action<int, bool> OnSkillUsedVisual;
    public event System.Action OnGuardBrokenVisual;
    public event System.Action OnParryVisual;
    public event System.Action OnPerfectAvoidVisual;
    public event System.Action<float> OnHealedVisual;

    public AccessoryCombatModifiers ActiveAccessoryModifiers => activeAccessoryMods;
    public PlayerHealth Health => playerHealth;
    public PlayerActionVFX ActionVFX => actionVfx;
    public PlayerSunburnController Sunburn
    {
        get
        {
            if (playerSunburn == null) playerSunburn = GetComponent<PlayerSunburnController>();
            return playerSunburn;
        }
    }
    private PlayerSunburnController ActiveSunburn
    {
        get
        {
            var sb = Sunburn;
            return sb != null && sb.IsActive ? sb : null;
        }
    }
    public float EffectivePostureBreakMultiplier => activeAccessoryMods.PostureBreakMultiplier * (ActiveSunburn != null ? ActiveSunburn.PostureBreakMultiplier : 1f);
    public float EffectiveStructureRecoveryMultiplier => activeAccessoryMods.StructureRecoveryMultiplier * (ActiveSunburn != null ? ActiveSunburn.StructureRecoveryMultiplier : 1f);
    public float BaseAttackSpeed => attackSpeedMultiplier;
    public float EffectiveLightAttackSpeed => GetEffectiveAttackSpeed(false);
    public float BaseStructureRecoveryRate => structureRecoveryRate;
    public float BaseStructureRecoveryDelay => structureRecoveryDelay;
    public bool HasEmberParryCounterBuff => emberParryCounterTimer > 0f;
    public float EmberCounterRemaining => emberParryCounterTimer;
    public bool IsTigerShieldActive => tigerShieldTimer > 0f;
    public float TigerShieldRemaining => tigerShieldTimer;
    public bool IsIronSkinActive => ironSkinTimer > 0f;
    public float IronSkinRemaining => ironSkinTimer;
    public float CritCounterRemaining => critCounterTimer;
    public int KunaisThrownCount { get; private set; }
    public ThrowingKunaiProjectile LastThrownKunai { get; private set; }
    public int LastShockwaveHits { get; private set; }
    public bool LastHitWasAccessoryCrit { get; private set; }
    public float CritRollOverrideForTests { get; set; } = -1f;

    public static bool IsInventoryOpenAny =>
        activeInventoryOwner != null && activeInventoryOwner.gameObject.activeInHierarchy && activeInventoryOwner.isInventoryOpen;

    public static void CloseActiveInventory()
    {
        if (activeInventoryOwner != null) activeInventoryOwner.SetInventoryOpen(false);
    }

    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float rotationVelocity;
    private float currentForwardLean;
    private float currentBankLean;
    private float lastYaw;

    private const float MaxPlayerStructure = 100f;

    // Dodge, Avoid & Structure state
    private bool isDodging;
    private float dodgeTimer;
    private float dodgeCooldownTimer;
    private Vector3 dodgeDirection;
    private bool isJumping;
    private bool isAirAnimPlaying;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float jumpCooldownTimer;
    private float jumpLandTimer;
    private float fallAirTime;
    private bool wasGroundedLastFrame = true;
    private float baseStepOffset = 0.30f;
    private bool isAvoiding;
    private float avoidTimer;
    private float avoidCooldownTimer;
    private AvoidDirection currentAvoidDirection = AvoidDirection.None;
    private AvoidDirection lastAvoidDirectionUsed = AvoidDirection.None;
    private float avoidCounterTimer;
    private float invulnerableTimer;
    private float hitReactionTimer;
    private Vector3 externalKnockback;
    private float playerStructure;
    private float timeSinceStructureDamaged = 99f;
    private float structureRecoveryFreezeTimer;
    private float guardBreakStunTimer;

    // Lock-On state
    private Transform lockedTarget;
    private float scrollSwitchCooldown;

    // Combat state
    private int comboStep = 0;
    private bool currentAttackIsHeavy = false;
    private float comboResetTimer = 0f;
    private bool isAttacking = false;
    private bool hasBufferedAttack = false;
    private bool bufferedAttackIsHeavy = false;
    private float pendingAttackBufferTimer = 0f;
    private bool pendingAttackBufferIsHeavy = false;
    private const float AttackInputBufferDuration = 0.22f;
    private float currentAttackDuration = 0f;
    private float attackTimer = 0f;
    private float hitstopTimer = 0f;
    private bool hasDealtDamage = false;
    private int skillHitsDelivered = 0;
    private bool skillCastCritConsumed = false;
    private bool skillCastWasCritical = false;
    private float skillCastDamageMultiplier = 1f;
    private bool skillCastTriggeredEmber = false;
    private bool skillCastStructureRestored = false;
    private Transform targetEnemy;
    private float currentAttackRootTravel = 0f;
    private readonly SifuComboResolver sifuComboResolver = new SifuComboResolver();
    private SifuResolvedAttack activeResolvedAttack;
    private float timeSinceLastAttackEnded = 99f;
    private PlayerRootMotionBridge rootMotionBridge;
    private readonly Collider[] combatEnemyOverlapBuffer = new Collider[24];
    private readonly Transform[] combatCheckedEnemies = new Transform[16];

    // Telemetry / HUD feedback
    private string lastDefenseEvent = "";
    private float defenseEventTimer = 0f;
    private readonly CombatFlashController hitFlashController = new CombatFlashController();
    private static readonly Color PlayerHitFlashColor = Color.red;

    public float HitFlashNormalized => hitFlashController.NormalizedRemaining;

    public int ComboStep => comboStep;
    public int MaxComboSteps => currentAttackIsHeavy
        ? (heavyComboStateNames != null ? heavyComboStateNames.Length : 0)
        : (comboStateNames != null ? comboStateNames.Length : 0);
    public bool IsHeavyAttack => currentAttackIsHeavy;
    public bool IsAttacking => isAttacking;
    public bool ShouldConsumeAttackRootMotion => isAttacking && !IsGrabbed && !IsCinematicLocked && hitstopTimer <= 0f;
    public bool HasDealtDamage => hasDealtDamage;
    public float AttackProgress => isAttacking && currentAttackDuration > 0.001f ? Mathf.Clamp01(attackTimer / currentAttackDuration) : 0f;
    public bool IsDodging => isDodging;
    public bool IsGrounded => characterController != null && characterController.isGrounded;
    public bool IsJumping => isJumping;
    public bool IsAirborne => !IsGrounded && (isJumping || fallAirTime > 0.14f);
    public bool IsAvoiding => isAvoiding;
    public AvoidDirection CurrentAvoidDirection => currentAvoidDirection;
    public AvoidDirection LastAvoidDirectionUsed => lastAvoidDirectionUsed;
    public bool HasAvoidCounterWindow => avoidCounterTimer > 0f;
    public float Structure => playerStructure;
    public float MaxStructure => MaxPlayerStructure;
    public float StructureNormalized => Mathf.Clamp01(playerStructure / MaxPlayerStructure);
    public bool IsStructureBroken => guardBreakStunTimer > 0f;
    public Transform LockedTarget => lockedTarget;
    public bool IsLockedOn => lockedTarget != null && lockedTarget.gameObject.activeInHierarchy;
    public bool IsActivelyLockOnStrafing => IsLockedOn && !IsSprinting && !isAttacking && !isDodging && !isAvoiding && !IsGuarding && !isJumping && !isAirAnimPlaying && hitReactionTimer <= 0f;
    public bool IsSprinting => isSprinting && !isGuarding && !isAttacking && !isDodging && !isAvoiding && !isJumping && !isAirAnimPlaying && moveInput.sqrMagnitude >= 0.01f;
    public bool IsGuarding => isGuarding && !isAttacking && !isDodging && !isAvoiding && guardBreakStunTimer <= 0f && hitReactionTimer <= 0f;
    public bool IsParryWindowActive => IsGuarding && parryWindowTimer > 0f;
    public bool IsInvulnerable => invulnerableTimer > 0f || ironSkinTimer > 0f;
    public bool IsGrabbed { get; private set; }
    public bool CanEvadeGrab => IsInvulnerable || (isAvoiding && avoidTimer <= avoidActiveWindow);
    public Animator GrabAnimator => animator;
    public bool HasBufferedAttack => hasBufferedAttack;
    public Transform TargetEnemy => targetEnemy;
    public float CurrentPlanarSpeed => new Vector3(planarVelocity.x, 0f, planarVelocity.z).magnitude;
    public float CurrentForwardLean => currentForwardLean;
    public string LastDefenseEvent => defenseEventTimer > 0f ? lastDefenseEvent : string.Empty;
    public string LastSkillUsed => lastSkillBannerTimer > 0f ? lastSkillUsed : string.Empty;
    public string LastItemUsed => lastItemBannerTimer > 0f ? lastItemUsed : string.Empty;
    public bool IsInventoryOpen => isInventoryOpen;
    public bool IsCtrlSprintToggled => ctrlSprintToggled;
    public int SkillCount => skillSlots != null ? skillSlots.Length : 0;
    public int ItemSlotCount => PlayerInventoryService.ConsumableSlotCount;
    public SkillSlot GetSkillSlot(int index) => (skillSlots != null && index >= 0 && index < skillSlots.Length) ? skillSlots[index] : default;
    public ItemSlot GetItemSlot(int index) => PlayerInventoryService.GetConsumable(index);
    public int ParriesLanded { get; private set; }
    public int EvadesLanded { get; private set; }
    public int AvoidsLanded { get; private set; }
    public int BlocksLanded { get; private set; }
    public SifuAttackContextTag CurrentAttackContextTag => activeResolvedAttack.ContextTag;
    public CombatLimbSide CurrentAttackLimbSide => activeResolvedAttack.Move.Side;
    public bool UseDynamicSifuCombos { get => useDynamicSifuCombos; set => useDynamicSifuCombos = value; }
    public string CurrentMoveName
    {
        get
        {
            if (!string.IsNullOrEmpty(activeSkillStateName) && isAttacking) return activeSkillStateName;
            if (comboStep <= 0) return "Idle";
            if (activeResolvedAttack.Move.IsValid) return activeResolvedAttack.Move.StateName;
            string[] list = currentAttackIsHeavy ? heavyComboStateNames : comboStateNames;
            if (list != null && comboStep <= list.Length) return list[comboStep - 1];
            return "Idle";
        }
    }

    private bool usingLockOnBlendState;
    private bool usingGuardIdleState;
    private bool testGuardHeld;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int LocomotionStateHash = Animator.StringToHash("Locomotion");
    private static readonly int LockOnLocomotionHash = Animator.StringToHash("LockOnLocomotion");
    private static readonly int FightIdleHash = Animator.StringToHash("Fight_Idle");
    private static readonly int QuickstepForwardHash = Animator.StringToHash("Quickstep_F");
    private static readonly int QuickstepBackwardHash = Animator.StringToHash("Quickstep_B");
    private static readonly int QuickstepLeftHash = Animator.StringToHash("Quickstep_L");
    private static readonly int QuickstepRightHash = Animator.StringToHash("Quickstep_R");
    private static readonly int JumpBeginHash = Animator.StringToHash("Jump_Begin");
    private static readonly int JumpFallHash = Animator.StringToHash("Jump_Fall");
    private static readonly int JumpLandHash = Animator.StringToHash("Jump_Land");
    private static readonly int AvoidLeftHash = Animator.StringToHash("Avoid_Left");
    private static readonly int AvoidRightHash = Animator.StringToHash("Avoid_Right");
    private static readonly int AvoidDuckHash = Animator.StringToHash("Avoid_Duck");
    private static readonly int AvoidHopHash = Animator.StringToHash("Avoid_Hop");
    private static readonly int GuardIdleHash = Animator.StringToHash("Guard_Idle");
    private static readonly int GuardHitHash = Animator.StringToHash("Guard_Hit");
    private static readonly int HitFrontHash = Animator.StringToHash("Hit_F");

    [Header("Combat feedback")]
    public GameObject parryEffect;
    public GameObject hitEffect;
    public ThrowingKunaiProjectile kunaiProjectilePrefab;
    private PlayerHealth playerHealth;
    private PlayerActionVFX actionVfx;
    private CombatAudioController combatAudio;
    private PlayerSunburnController playerSunburn;

    private void Awake()
    {
        combatAudio = GetComponent<CombatAudioController>();
        playerHealth = GetComponent<PlayerHealth>();
        if (playerHealth == null) playerHealth = gameObject.AddComponent<PlayerHealth>();
        actionVfx = GetComponent<PlayerActionVFX>();
        if (actionVfx == null) actionVfx = gameObject.AddComponent<PlayerActionVFX>();
        characterController = GetComponent<CharacterController>();
        if (characterController != null)
        {
            SunShadeMeshCaster.EnsureLayerCollisionsIgnored();
            characterController.minMoveDistance = 0f;
            characterController.slopeLimit = maxClimbSlopeLimit;
            characterController.excludeLayers |= SunShadeMeshCaster.ShadeLayerMask;
            baseStepOffset = Mathf.Max(0.15f, characterController.stepOffset);
        }
        playerInput = GetComponent<PlayerInput>();

        CacheInputActions();
        InitializeSkillsAndItems();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            thirdPersonCamera = cameraTransform.GetComponent<ThirdPersonCamera>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null)
        {
            // The local player's combat/IK pose must keep updating through camera occlusion.
            // Imported rigs can default to CullUpdateTransforms, freezing legs while procedural arms move.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            if (animator.isHuman)
            {
                spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (animator.GetComponent<PlayerFootIK>() == null)
                {
                    animator.gameObject.AddComponent<PlayerFootIK>();
                }
                if (animator.GetComponent<PlayerShoulderPostureFix>() == null)
                {
                    animator.gameObject.AddComponent<PlayerShoulderPostureFix>();
                }
            }
            rootMotionBridge = animator.GetComponent<PlayerRootMotionBridge>();
            if (rootMotionBridge == null)
            {
                rootMotionBridge = animator.gameObject.AddComponent<PlayerRootMotionBridge>();
            }
        }

        hitFlashController.Initialize(GetComponentsInChildren<Renderer>());

        lastYaw = transform.eulerAngles.y;
    }

    private void OnEnable()
    {
        GameSettingsService.OnSettingsChanged += HandleSettingsChanged;
        PlayerInventoryService.OnInventoryChanged += RefreshAccessoryModifiers;
        PlayerSkillService.OnSkillsChanged += SyncSkillSlotsFromService;
        if (playerHealth != null) playerHealth.OnDied += HandlePlayerDied;
        ApplySavedRebinds();
        CacheInputActions();
        RefreshAccessoryModifiers();
        SyncSkillSlotsFromService();
    }

    private void OnDisable()
    {
        GameSettingsService.OnSettingsChanged -= HandleSettingsChanged;
        PlayerInventoryService.OnInventoryChanged -= RefreshAccessoryModifiers;
        PlayerSkillService.OnSkillsChanged -= SyncSkillSlotsFromService;
        if (playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
        SetGrabbedState(false);
        bool wasOpen = isInventoryOpen;
        if (activeInventoryOwner == this)
        {
            isInventoryOpen = false;
            activeInventoryOwner = null;
        }
        else
        {
            isInventoryOpen = false;
        }
        RestoreInventoryTimeScale();
        if (wasOpen)
        {
            OnInventoryStateChanged?.Invoke(this, false);
        }
    }

    private void RestoreInventoryTimeScale()
    {
        if (!hasInventoryTimeScaleLock) return;
        float restore = inventoryPriorTimeScale > 0.001f ? inventoryPriorTimeScale : 1f;
        hasInventoryTimeScaleLock = false;
        if (!PauseMenuController.IsPaused)
        {
            Time.timeScale = restore;
        }
    }

    public void RefreshAccessoryModifiers()
    {
        activeAccessoryMods = PlayerInventoryService.GetCombatModifiers();
        if (playerHealth != null)
        {
            playerHealth.SetBonusMaxHP(activeAccessoryMods.BonusMaxHP);
        }
    }

    private float GetEffectiveAttackSpeed(bool isHeavy)
    {
        float spd = attackSpeedMultiplier * activeAccessoryMods.AttackSpeedMultiplier;
        if (!isHeavy && activeAccessoryMods.ThunderTier1LightComboSpeed)
        {
            spd *= 1.08f;
        }
        return spd;
    }

    private float ScaleIncomingDamage(float rawDamage)
    {
        if (rawDamage <= 0f) return 0f;
        float scaled = rawDamage * activeAccessoryMods.IncomingDamageMultiplier;
        if (tigerShieldTimer > 0f)
        {
            scaled *= 0.65f;
        }
        return scaled;
    }

    private void TryActivateTigerShield()
    {
        if (!activeAccessoryMods.TigerTier2HighStructShield) return;
        if (playerStructure < MaxPlayerStructure * 0.80f || tigerShieldCooldownTimer > 0f) return;
        tigerShieldTimer = TigerShieldDuration;
        tigerShieldCooldownTimer = 10.0f;
        hitFlashController.TriggerFlash(new Color(0.95f, 0.78f, 0.26f), 0.35f, pulseHz: 0f, baseBlend: 0.45f, emissionIntensity: 1.5f);
        actionVfx?.UpdateTigerShieldVisual(true);
    }

    private void HandleSettingsChanged()
    {
        ApplySavedRebinds();
        CacheInputActions();
    }

    private InputActionAsset GetActiveActionAsset()
    {
        return InputSystem.actions != null ? InputSystem.actions : (playerInput != null ? playerInput.actions : null);
    }

    private void ApplySavedRebinds()
    {
        var asset = GetActiveActionAsset();
        if (asset != null && GameSettingsService.Data != null)
        {
            KeybindRebindService.ApplyTo(asset);
        }
    }

    private void CacheInputActions()
    {
        var asset = GetActiveActionAsset();
        if (asset == null) return;

        var playerMap = asset.FindActionMap("Player", false);
        if (playerMap != null && !PauseMenuController.IsPaused && !KeybindRebindService.Listening && !playerMap.enabled)
        {
            playerMap.Enable();
        }

        moveAction = asset.FindAction("Player/Move", false);
        sprintAction = asset.FindAction("Player/Sprint", false);
        sprintToggleAction = asset.FindAction("Player/SprintToggle", false);
        dodgeAction = asset.FindAction("Player/Dodge", false);
        jumpAction = asset.FindAction("Player/Jump", false);
        parryGuardAction = asset.FindAction("Player/ParryGuard", false);
        attackAction = asset.FindAction("Player/Attack", false);
        lockOnAction = asset.FindAction("Player/LockOn", false);
        inventoryAction = asset.FindAction("Player/Inventory", false);

        if (skillActions == null || skillActions.Length != 8) skillActions = new InputAction[8];
        for (int i = 0; i < 8; i++)
        {
            skillActions[i] = asset.FindAction($"Player/Skill{i + 1}", false);
        }

        if (itemActions == null || itemActions.Length != 4) itemActions = new InputAction[4];
        for (int i = 0; i < 4; i++)
        {
            itemActions[i] = asset.FindAction($"Player/Item{i + 1}", false);
        }
    }

    private void InitializeSkillsAndItems()
    {
        defaultSkillSlots = new SkillSlot[]
        {
            new SkillSlot { ActionName = "Skill1", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill2", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill3", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill4", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill5", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill6", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill7", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty },
            new SkillSlot { ActionName = "Skill8", DisplayName = string.Empty, AnimStateName = string.Empty, Cooldown = 0f, SkillId = string.Empty }
        };
        skillSlots = (SkillSlot[])defaultSkillSlots.Clone();
        SyncSkillSlotsFromService();
    }

    public void SyncSkillSlotsFromService()
    {
        if (defaultSkillSlots == null || skillSlots == null) return;
        for (int i = 0; i < skillSlots.Length && i < defaultSkillSlots.Length; i++)
        {
            SkillDefinitionSO equipped = PlayerSkillService.GetSkillInSlot(i);
            string prevId = skillSlots[i].SkillId ?? string.Empty;
            if (equipped != null)
            {
                bool same = string.Equals(prevId, equipped.skillId, System.StringComparison.OrdinalIgnoreCase);
                skillSlots[i] = new SkillSlot
                {
                    ActionName = defaultSkillSlots[i].ActionName,
                    DisplayName = equipped.displayName,
                    AnimStateName = equipped.animStateName,
                    Cooldown = Mathf.Max(0.25f, equipped.cooldown),
                    CooldownRemaining = same ? skillSlots[i].CooldownRemaining : 0f,
                    SkillId = equipped.skillId
                };
            }
            else
            {
                bool wasStarter = string.IsNullOrEmpty(prevId);
                float cdRem = wasStarter ? skillSlots[i].CooldownRemaining : 0f;
                skillSlots[i] = defaultSkillSlots[i];
                skillSlots[i].CooldownRemaining = cdRem;
            }
        }
    }

    public string GetBindingDisplay(string actionName, string fallback = "")
    {
        var asset = GetActiveActionAsset();
        var action = asset != null ? asset.FindAction("Player/" + actionName, false) : null;
        if (action == null) return KeybindRebindService.GetDisplayLabel(actionName, fallback);

        for (int i = 0; i < action.bindings.Count; i++)
        {
            var b = action.bindings[i];
            if (!b.isComposite && (b.path.StartsWith("<Keyboard>/") ||
                (b.path.StartsWith("<Mouse>/") && b.path != "<Mouse>/delta" && b.path != "<Mouse>/position")))
            {
                string display = action.GetBindingDisplayString(i);
                return string.IsNullOrEmpty(display) ? fallback : display;
            }
        }
        return fallback;
    }

    public bool IsCinematicLocked { get; private set; }
    float cinematicAnimatorSpeed;
    private bool grabControllerWasEnabled, grabApplyRootMotion;
    private float grabAnimatorSpeed, grabUpperBodyWeight;
    private int grabUpperBodyLayer = -1;

    // A grabbed victim must keep animating and taking damage. CinematicLock intentionally
    // freezes/protects the player, so the paired grab uses its own reversible state.
    public void SetGrabbedState(bool grabbed)
    {
        if (IsGrabbed == grabbed) return;
        if (grabbed)
        {
            grabControllerWasEnabled = characterController && characterController.enabled;
            if (animator)
            {
                grabAnimatorSpeed = animator.speed;
                grabApplyRootMotion = animator.applyRootMotion;
                grabUpperBodyLayer = animator.GetLayerIndex("UpperBody");
                if (grabUpperBodyLayer >= 0)
                {
                    grabUpperBodyWeight = animator.GetLayerWeight(grabUpperBodyLayer);
                    animator.SetLayerWeight(grabUpperBodyLayer, 0f);
                }
                animator.speed = 1f;
                animator.applyRootMotion = false;
            }
            if (characterController) characterController.enabled = false;
        }

        IsGrabbed = grabbed;
        moveInput = Vector2.zero;
        planarVelocity = externalKnockback = Vector3.zero;
        verticalVelocity = 0f;
        currentForwardLean = currentBankLean = 0f;
        isSprinting = isGuarding = isAttacking = isDodging = isAvoiding = isJumping = isAirAnimPlaying = false;
        ResetSkillCastState();
        hasBufferedAttack = testGuardHeld = wasGuardingLastFrame = false;
        currentAvoidDirection = AvoidDirection.None;
        parryWindowTimer = guardBufferTimer = hitstopTimer = hitReactionTimer = invulnerableTimer = ironSkinTimer = hyperArmorTimer = 0f;
        jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
        wasGroundedLastFrame = true;
        actionVfx?.UpdateIronSkinVisual(false, 0f);
        attackTimer = comboResetTimer = avoidCounterTimer = 0f;
        pendingAttackBufferTimer = 0f;
        comboStep = 0;
        activeResolvedAttack = default;
        timeSinceLastAttackEnded = 99f;
        sifuComboResolver.ResetChainMemory();
        usingLockOnBlendState = false;
        usingGuardIdleState = false;
        if (thirdPersonCamera) thirdPersonCamera.SetSprinting(false);

        if (!grabbed)
        {
            if (characterController) characterController.enabled = grabControllerWasEnabled;
            if (animator)
            {
                animator.speed = grabAnimatorSpeed;
                animator.applyRootMotion = grabApplyRootMotion;
                if (grabUpperBodyLayer >= 0) animator.SetLayerWeight(grabUpperBodyLayer, grabUpperBodyWeight);
                if (isActiveAndEnabled && !(playerHealth && playerHealth.IsDead) && animator.HasState(0, LocomotionStateHash))
                    animator.CrossFadeInFixedTime(LocomotionStateHash, .08f, 0);
            }
        }
    }

    public void PlayGrabAnimation(string stateName)
    {
        if (!IsGrabbed || !animator || !animator.runtimeAnimatorController || string.IsNullOrEmpty(stateName)) return;
        int state = Animator.StringToHash(stateName);
        if (!animator.HasState(0, state)) return;
        if (grabUpperBodyLayer >= 0) animator.SetLayerWeight(grabUpperBodyLayer, 0f);
        animator.speed = 1f;
        animator.CrossFadeInFixedTime(state, .06f, 0, 0f);
    }

    public void ReceiveGrabFireball(float damage)
    {
        if (!IsGrabbed || damage <= 0f || !playerHealth || playerHealth.IsDead) return;
        combatAudio?.PlayHurt();
        playerHealth.TakeDamage(ScaleIncomingDamage(damage));
    }

    public void SetCinematicLock(bool locked)
    {
        if (IsCinematicLocked == locked) return;
        if (animator)
        {
            if (locked) cinematicAnimatorSpeed = animator.speed;
            animator.speed = locked ? 0 : cinematicAnimatorSpeed;
        }
        IsCinematicLocked = locked;
        if (playerHealth) playerHealth.CinematicInvulnerable = locked;
        if (locked) planarVelocity = Vector3.zero;
    }

    private void Update()
    {
        if (IsGrabbed)
        {
            if (isInventoryOpen) SetInventoryOpen(false);
            hitFlashController.Update(Time.unscaledDeltaTime);
            return;
        }
        if (playerHealth && playerHealth.IsDead)
        {
            if (isInventoryOpen) SetInventoryOpen(false);
            critCounterTimer = 0;
            if (critCounterGlow) critCounterGlow.SetActive(false);
            UpdatePlayerDeathCollapse();
            return;
        }
        if (BossCinematicDirector.BlocksPause || IsCinematicLocked || PauseMenuController.IsPaused)
        {
            if (isInventoryOpen) SetInventoryOpen(false);
            return;
        }
        if (MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen || WaystoneTeleportUI.IsOpen)
        {
            if (isInventoryOpen) SetInventoryOpen(false);
            planarVelocity = Vector3.zero;
            moveInput = Vector2.zero;
            isSprinting = false;
            isJumping = false;
            isAirAnimPlaying = false;
            jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
            ApplyGravity();
            UpdateAnimator();
            return;
        }
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;

        PollActionInputs();
        if (isInventoryOpen) return;
        UpdateTimers();
        ValidateLockOnTarget();
        UpdateJumpAndAirState();
        ApplyGravity();

        if (hitstopTimer > 0f)
        {
            SyncAttackRootMotionState();
            hitstopTimer -= Time.deltaTime;
            if (hitstopTimer <= 0f && animator != null)
            {
                float skillScale = (isAttacking && activeSkillDef != null && activeSkillDef.attackSpeedScale > 0.01f)
                    ? activeSkillDef.attackSpeedScale
                    : 1f;
                animator.speed = isAttacking ? GetEffectiveAttackSpeed(currentAttackIsHeavy) * skillScale : 1.0f;
            }
            return;
        }

        if (hitReactionTimer > 0f)
        {
            HandleHitReaction();
        }
        else if (isDodging)
        {
            HandleDodgeMovement();
        }
        else if (isAvoiding)
        {
            HandleAvoidMovement();
        }
        else if (isAttacking)
        {
            UpdateAttackState();
        }
        else
        {
            if (pendingAttackBufferTimer > 0f && !isJumping && fallAirTime <= 0.32f && !IsGrabbed && !IsCinematicLocked)
            {
                bool bufferedHeavy = pendingAttackBufferIsHeavy;
                pendingAttackBufferTimer = 0f;
                ExecuteNextComboStep(bufferedHeavy);
            }
            else
            {
                UpdateComboResetTimer();
                HandleFreeMovement();
            }
        }

        SyncAttackRootMotionState();

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.SetSprinting(IsSprinting);
            thirdPersonCamera.SetLockOnTarget(IsLockedOn ? lockedTarget : null);
        }

        float planarSpeed = CurrentPlanarSpeed;
        bool groundedRun = characterController != null && characterController.isGrounded &&
            !isJumping && !isAirAnimPlaying && !isAttacking && !isDodging && !isAvoiding && !isGuarding &&
            hitReactionTimer <= 0f && guardBreakStunTimer <= 0f && !IsGrabbed && !IsCinematicLocked &&
            planarSpeed > 0.65f;
        combatAudio?.UpdateRunFootsteps(groundedRun, IsSprinting, planarSpeed, Time.deltaTime, animator, transform);

        UpdateAnimator();
    }

    private void LateUpdate()
    {
        if (IsGrabbed || isInventoryOpen) return;
        ApplyProceduralSprintLean();
    }

    private void PollActionInputs()
    {
        if (useTestInputOverride)
        {
            UpdateGuardInput(testGuardHeld);
            return;
        }

        if (moveAction != null)
        {
            moveInput = moveAction.ReadValue<Vector2>();
        }

        // Toggle Inventory (default: Tab, rebindable)
        if (inventoryAction != null && inventoryAction.WasPressedThisFrame())
        {
            ToggleInventory();
        }

        // Dedicated Quest Journal hotkey ([J]) — opens directly to Quests tab or closes if already viewing Quests
        if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame &&
            !KeybindRebindService.Listening && KeybindRebindService.EndFrame != Time.frameCount &&
            !IntroCutscenePlayer.IsPlaying)
        {
            ToggleQuestJournal();
        }

        // Quick Items: Item1..Item4 (default: 1 2 3 4; blocked while Tab-paused inside Boss Arena)
        if ((!isInventoryOpen || !IsInBossArena) && itemActions != null)
        {
            for (int i = 0; i < itemActions.Length; i++)
            {
                if (itemActions[i] != null && itemActions[i].WasPressedThisFrame())
                {
                    UseItem(i);
                }
            }
        }

        // Suspend combat & locomotion key actions while Inventory is open
        if (isInventoryOpen)
        {
            moveInput = Vector2.zero;
            previousMoveInput = Vector2.zero;
            isSprinting = false;
            UpdateGuardInput(false);
            return;
        }

        PollSprintAndDodgeInputs(Time.deltaTime);

        if (jumpAction != null && jumpAction.WasPressedThisFrame() && !isDodging && !ActionsSharePrimaryBinding(dodgeAction, jumpAction))
        {
            QueueJump();
        }

        // Manual Target Lock-On toggle (default: MMB, rebindable)
        if (lockOnAction != null && lockOnAction.WasPressedThisFrame())
        {
            ToggleLockOn();
        }

        // Switch locked target (Scroll wheel or [ / ])
        if (IsLockedOn)
        {
            if (Mouse.current != null && scrollSwitchCooldown <= 0f)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) >= 5f)
                {
                    CycleLockOnTarget(scrollY > 0f ? -1 : 1);
                    scrollSwitchCooldown = 0.14f;
                }
            }
            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftBracketKey.wasPressedThisFrame)
                {
                    CycleLockOnTarget(-1);
                }
                else if (Keyboard.current.rightBracketKey.wasPressedThisFrame)
                {
                    CycleLockOnTarget(1);
                }
            }
        }

        // Guard / Deflect Parry (default: RMB, rebindable) + Sifu Avoid
        bool guardHeld = parryGuardAction != null && parryGuardAction.IsPressed();
        UpdateGuardInput(guardHeld);

        if (IsGuarding && !isAvoiding && avoidCooldownTimer <= 0f)
        {
            AvoidDirection avoidDir = PollAvoidFlickDirection();
            if (avoidDir != AvoidDirection.None)
            {
                TryStartAvoid(avoidDir);
            }
        }

        // Light Attack (default: LMB, rebindable)
        if (attackAction != null && attackAction.WasPressedThisFrame())
        {
            HandleAttackRequest(false);
        }

        // Martial Arts Skills: Skill1..Skill8 (default: Q F G H Z X C V, rebindable)
        if (skillActions != null)
        {
            for (int i = 0; i < skillActions.Length; i++)
            {
                if (skillActions[i] != null && skillActions[i].WasPressedThisFrame())
                {
                    UseSkill(i);
                    break;
                }
            }
        }

        previousMoveInput = moveInput;
    }

    private void PollSprintAndDodgeInputs(float dt)
    {
        bool togglePressed = sprintToggleAction != null && sprintToggleAction.WasPressedThisFrame();
        bool toggleDown = sprintToggleAction != null && sprintToggleAction.IsPressed();
        bool toggleReleased = sprintToggleAction != null && sprintToggleAction.WasReleasedThisFrame();

        // SprintToggle (default: Left Ctrl): Tap (< TapThreshold) toggles run; Hold (>= TapThreshold) holds run
        if (togglePressed)
        {
            ctrlHeld = true;
            ctrlHoldTimer = 0f;
            ctrlSprintToggled = !ctrlSprintToggled;
            ctrlToggledOnThisPress = ctrlSprintToggled;
            ctrlToggleHasMoved = moveInput.sqrMagnitude >= 0.01f;
            ctrlIdleStopTimer = 0f;
        }
        if (ctrlHeld && toggleDown)
        {
            ctrlHoldTimer += dt;
        }
        if (toggleReleased && ctrlHeld)
        {
            if (ctrlHoldTimer >= TapThreshold && ctrlToggledOnThisPress)
            {
                ctrlSprintToggled = false;
            }
            ctrlHeld = false;
            ctrlHoldTimer = 0f;
        }

        // Auto-disengage Ctrl sprint toggle only after moving then coming to a clear stop
        if (ctrlSprintToggled && !toggleDown)
        {
            if (moveInput.sqrMagnitude >= 0.01f)
            {
                ctrlToggleHasMoved = true;
                ctrlIdleStopTimer = 0f;
            }
            else if (ctrlToggleHasMoved)
            {
                ctrlIdleStopTimer += dt;
                if (ctrlIdleStopTimer >= 0.18f)
                {
                    ctrlSprintToggled = false;
                    ctrlToggleHasMoved = false;
                }
            }
        }

        bool ctrlHoldSprinting = ctrlHeld && toggleDown && ctrlHoldTimer >= HoldSprintActivationTime;
        bool sharedSprintDodge = ActionsSharePrimaryBinding(sprintAction, dodgeAction);

        if (sharedSprintDodge)
        {
            // Shared key (default: Shift) -> Hold = Run, Tap = Step-Dodge (or immediate Dodge when Ctrl-sprinting)
            bool pressed = (sprintAction != null && sprintAction.WasPressedThisFrame()) || (dodgeAction != null && dodgeAction.WasPressedThisFrame());
            bool down = (sprintAction != null && sprintAction.IsPressed()) || (dodgeAction != null && dodgeAction.IsPressed());
            bool released = (sprintAction != null && sprintAction.WasReleasedThisFrame()) || (dodgeAction != null && dodgeAction.WasReleasedThisFrame());

            if (pressed)
            {
                shiftHeld = true;
                shiftHoldTimer = 0f;
                if (ctrlSprintToggled || ctrlHoldSprinting)
                {
                    shiftTriggeredDodgeOnPress = true;
                    TryStartDodge();
                }
                else
                {
                    shiftTriggeredDodgeOnPress = false;
                }
            }

            if (shiftHeld && down)
            {
                shiftHoldTimer += dt;
            }

            if (released && shiftHeld)
            {
                if (!shiftTriggeredDodgeOnPress && shiftHoldTimer < TapThreshold)
                {
                    TryStartDodge();
                }
                shiftHeld = false;
                shiftHoldTimer = 0f;
                shiftTriggeredDodgeOnPress = false;
            }

            bool shiftHoldSprinting = shiftHeld && down && shiftHoldTimer >= HoldSprintActivationTime;
            isSprinting = shiftHoldSprinting || ctrlHoldSprinting || ctrlSprintToggled;
        }
        else
        {
            // Rebound to two separate keys -> 0ms dedicated Dodge + 0ms dedicated Sprint
            shiftHeld = false;
            shiftHoldTimer = 0f;
            shiftTriggeredDodgeOnPress = false;

            if (dodgeAction != null && dodgeAction.WasPressedThisFrame())
            {
                TryStartDodge();
            }

            bool dedicatedSprintDown = sprintAction != null && sprintAction.IsPressed();
            isSprinting = dedicatedSprintDown || ctrlHoldSprinting || ctrlSprintToggled;
        }
    }

    private static bool ActionsSharePrimaryBinding(InputAction a, InputAction b)
    {
        if (a == null || b == null) return false;
        string pathA = GetFirstNonCompositeEffectivePath(a);
        string pathB = GetFirstNonCompositeEffectivePath(b);
        return !string.IsNullOrEmpty(pathA) && string.Equals(pathA, pathB, System.StringComparison.OrdinalIgnoreCase);
    }

    private static string GetFirstNonCompositeEffectivePath(InputAction action)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var b = action.bindings[i];
            if (!b.isComposite && (b.effectivePath.StartsWith("<Keyboard>/") || b.effectivePath.StartsWith("<Mouse>/")))
            {
                return b.effectivePath;
            }
        }
        return null;
    }

    private AvoidDirection PollAvoidFlickDirection()
    {
        // Derive Avoid flick directly from bound Move axis edge so rebinding Move (WASD/ESDF/IJKL) works seamlessly!
        const float thresh = 0.45f;
        if (previousMoveInput.x > -thresh && moveInput.x <= -thresh) return AvoidDirection.Left;
        if (previousMoveInput.x < thresh && moveInput.x >= thresh) return AvoidDirection.Right;
        if (previousMoveInput.y > -thresh && moveInput.y <= -thresh) return AvoidDirection.Down;
        if (previousMoveInput.y < thresh && moveInput.y >= thresh) return AvoidDirection.Hop;
        return AvoidDirection.None;
    }

    private void UpdateGuardInput(bool guardHeld)
    {
        if (guardHeld && !wasGuardingLastFrame) guardBufferTimer = GuardBufferDuration;
        if (guardHeld && !isGuarding)
        {
            if (BeginGuard(grantParryWindow: guardBufferTimer > 0f)) guardBufferTimer = 0f;
        }
        else if (!guardHeld)
        {
            guardBufferTimer = 0f;
            EndGuard();
        }
        wasGuardingLastFrame = guardHeld;
    }

    private void UpdateTimers()
    {
        float dt = Time.deltaTime;
        critCounterTimer = Mathf.Max(0, critCounterTimer - dt);
        if (critCounterGlow) critCounterGlow.SetActive(HasCritCounterBuff);
        if (emberParryCounterTimer > 0f) emberParryCounterTimer = Mathf.Max(0f, emberParryCounterTimer - dt);
        if (tigerShieldTimer > 0f) tigerShieldTimer = Mathf.Max(0f, tigerShieldTimer - dt);
        if (tigerShieldCooldownTimer > 0f) tigerShieldCooldownTimer = Mathf.Max(0f, tigerShieldCooldownTimer - dt);
        if (ironSkinTimer > 0f) ironSkinTimer = Mathf.Max(0f, ironSkinTimer - dt);
        if (hyperArmorTimer > 0f) hyperArmorTimer = Mathf.Max(0f, hyperArmorTimer - dt);
        TryActivateTigerShield();
        if (actionVfx != null)
        {
            actionVfx.UpdateIronSkinVisual(ironSkinTimer > 0f, ironSkinTimer);
            actionVfx.UpdateTigerShieldVisual(tigerShieldTimer > 0f);
            actionVfx.UpdateEmberFistVisual(emberParryCounterTimer > 0f);
        }
        if (dodgeCooldownTimer > 0f) dodgeCooldownTimer -= dt;
        if (pendingAttackBufferTimer > 0f) pendingAttackBufferTimer = Mathf.Max(0f, pendingAttackBufferTimer - dt);
        if (jumpCooldownTimer > 0f) jumpCooldownTimer -= dt;
        if (jumpBufferTimer > 0f) jumpBufferTimer -= dt;
        if (jumpLandTimer > 0f)
        {
            jumpLandTimer -= dt;
            if (jumpLandTimer <= 0f && IsGrounded && !isAttacking && !isDodging && !isAvoiding && !IsGuarding && !isJumping && hitReactionTimer <= 0f)
            {
                RestoreLocomotionOrGuardState();
            }
        }
        if (avoidCooldownTimer > 0f) avoidCooldownTimer -= dt;
        if (avoidCounterTimer > 0f) avoidCounterTimer -= dt;
        if (invulnerableTimer > 0f) invulnerableTimer -= dt;
        if (parryWindowTimer > 0f) parryWindowTimer -= dt;
        if (guardBufferTimer > 0f) guardBufferTimer -= dt;
        if (defenseEventTimer > 0f) defenseEventTimer -= dt;
        if (lastSkillBannerTimer > 0f) lastSkillBannerTimer -= dt;
        if (lastItemBannerTimer > 0f) lastItemBannerTimer -= dt;
        if (skillSlots != null)
        {
            for (int i = 0; i < skillSlots.Length; i++)
            {
                if (skillSlots[i].CooldownRemaining > 0f)
                {
                    skillSlots[i].CooldownRemaining = Mathf.Max(0f, skillSlots[i].CooldownRemaining - dt);
                }
            }
        }
        if (guardBreakStunTimer > 0f) guardBreakStunTimer -= dt;
        if (scrollSwitchCooldown > 0f) scrollSwitchCooldown -= dt;
        if (structureRecoveryFreezeTimer > 0f) structureRecoveryFreezeTimer -= dt;
        hitFlashController.Update(dt);

        timeSinceStructureDamaged += dt;
        float effectiveRecoveryDelay = structureRecoveryDelay * activeAccessoryMods.StructureRecoveryDelayMultiplier;
        if (timeSinceStructureDamaged >= effectiveRecoveryDelay &&
            structureRecoveryFreezeTimer <= 0f &&
            guardBreakStunTimer <= 0f &&
            playerStructure > 0f)
        {
            float baseRecovery = IsGuarding ? structureRecoveryRate * 0.35f : structureRecoveryRate;
            float recovery = baseRecovery * EffectiveStructureRecoveryMultiplier;
            if (recovery > 0f)
            {
                playerStructure = Mathf.MoveTowards(playerStructure, 0f, recovery * dt);
            }
        }
    }

    private void UpdateComboResetTimer()
    {
        if (comboStep > 0)
        {
            timeSinceLastAttackEnded += Time.deltaTime;
            comboResetTimer -= Time.deltaTime;
            if (comboResetTimer <= 0f)
            {
                comboStep = 0;
                currentAttackIsHeavy = false;
                activeResolvedAttack = default;
                timeSinceLastAttackEnded = 99f;
                sifuComboResolver.ResetChainMemory();
                if (!IsLockedOn) targetEnemy = null;
            }
        }
        else
        {
            timeSinceLastAttackEnded = 99f;
        }
    }

    private bool BeginGuard(bool grantParryWindow = true)
    {
        if (IsGrabbed || IsCinematicLocked || IsAirborne || isDodging || isAvoiding || guardBreakStunTimer > 0f || hitReactionTimer > 0f) return false;
        if (isAttacking && attackTimer < currentAttackDuration * .15f) return false;

        if (isAttacking)
        {
            isAttacking = false;
            hasBufferedAttack = false;
        }

        isGuarding = true;
        parryWindowTimer = grantParryWindow ? parryWindowDuration : 0f;
        targetEnemy = IsLockedOn ? lockedTarget : FindBestTarget();

        if (animator != null)
        {
            animator.speed = 1.0f;
            if (CurrentPlanarSpeed > 0.12f)
            {
                usingGuardIdleState = false;
                bool useLockState = animator.HasState(0, LockOnLocomotionHash);
                usingLockOnBlendState = useLockState;
                int targetHash = useLockState ? LockOnLocomotionHash : LocomotionStateHash;
                if (animator.HasState(0, targetHash))
                {
                    animator.CrossFadeInFixedTime(targetHash, 0.08f, 0);
                }
            }
            else
            {
                usingLockOnBlendState = false;
                usingGuardIdleState = true;
                if (animator.HasState(0, GuardIdleHash))
                {
                    animator.CrossFadeInFixedTime(GuardIdleHash, 0.08f, 0);
                }
            }
        }
        return true;
    }

    private void EndGuard()
    {
        if (!isGuarding) return;
        isGuarding = false;
        usingGuardIdleState = false;
        parryWindowTimer = 0f;

        if (!isAttacking && !isDodging && !isAvoiding && animator != null)
        {
            animator.speed = 1.0f;
            RestoreLocomotionOrGuardState();
        }
    }

    private void HandleHitReaction()
    {
        hitReactionTimer -= Time.deltaTime;
        Vector3 step = externalKnockback * Time.deltaTime;
        externalKnockback = Vector3.MoveTowards(externalKnockback, Vector3.zero, 28f * Time.deltaTime);

        Vector3 moveVector = new Vector3(step.x, verticalVelocity * Time.deltaTime, step.z);
        MoveCharacter(moveVector);

        if (hitReactionTimer <= 0f && animator != null)
        {
            animator.speed = 1.0f;
            RestoreLocomotionOrGuardState();
        }
    }

    private float EvaluateAttackKineticSpeedMultiplier()
    {
        if (attackEasingStyle == AttackEasingStyle.Linear) return 1f;

        float p = AttackProgress;
        float hitP = Mathf.Clamp(GetCurrentHitTimingRatio(), 0.18f, 0.72f);
        bool heavyFeel = currentAttackIsHeavy
            || comboStep == MaxComboSteps
            || (activeResolvedAttack.Move.IsValid && activeResolvedAttack.TreatAsHeavyImpact);

        if (attackEasingStyle == AttackEasingStyle.EaseOutExpo)
        {
            float peak = heavyFeel ? 2.25f : 2.05f;
            float floor = heavyFeel ? 0.62f : 0.72f;
            float easeOut = 1f - Mathf.Pow(2f, -8f * p);
            return Mathf.Lerp(peak, floor, easeOut);
        }

        if (attackEasingStyle == AttackEasingStyle.EaseInOutExpo)
        {
            float distFromPeak = Mathf.Abs(p - hitP) / Mathf.Max(0.20f, Mathf.Max(hitP, 1f - hitP));
            float bell = Mathf.Pow(2f, -6.5f * distFromPeak * distFromPeak);
            float minSpd = heavyFeel ? 0.56f : 0.66f;
            float maxSpd = heavyFeel ? 2.65f : 2.35f;
            return Mathf.Lerp(minSpd, maxSpd, bell);
        }

        // Default: AttackEasingStyle.SifuSnap
        // Continuous smooth martial-arts curve (zero robotic jumps):
        // 1) Anticipation coil (EaseOutQuad dip to load kinetic tension)
        // 2) Explosive whip acceleration (EaseInExpo surge peaking right on the strike frame)
        // 3) Heavy physical follow-through (EaseOutQuart recoil settling smoothly into recovery)
        float coilEnd = hitP * 0.28f;
        float coilFloor = heavyFeel ? 0.68f : 0.76f;
        float whipPeak = heavyFeel ? 2.65f : 2.38f;
        float followFloor = heavyFeel ? 0.50f : 0.60f;
        float recoverEnd = heavyFeel ? 1.06f : 1.14f;

        if (p < coilEnd)
        {
            float t = Mathf.Clamp01(p / Mathf.Max(0.001f, coilEnd));
            float easeOutQuad = 1f - (1f - t) * (1f - t);
            return Mathf.Lerp(0.96f, coilFloor, easeOutQuad);
        }

        if (p < hitP)
        {
            float t = Mathf.Clamp01((p - coilEnd) / Mathf.Max(0.001f, hitP - coilEnd));
            // Smooth EaseInExpo (zero kink at t=0, blistering acceleration right into impact!)
            float easeInExpo = t <= 0.0001f ? 0f : Mathf.Pow(2f, 6.5f * (t - 1f));
            return Mathf.Lerp(coilFloor, whipPeak, easeInExpo);
        }

        float postT = Mathf.Clamp01((p - hitP) / Mathf.Max(0.001f, 1f - hitP));
        // Smooth EaseOutQuart deceleration out of hitstop into athletic recovery
        float inv = 1f - postT;
        float easeOutQuart = 1f - inv * inv * inv * inv;
        return Mathf.Lerp(followFloor, recoverEnd, easeOutQuart);
    }

    private void UpdateAttackState()
    {
        float kineticMul = activeSkillDef == null ? EvaluateAttackKineticSpeedMultiplier() : 1f;
        if (animator != null)
        {
            float skillScale = (activeSkillDef != null && activeSkillDef.attackSpeedScale > 0.01f)
                ? activeSkillDef.attackSpeedScale
                : 1f;
            animator.speed = GetEffectiveAttackSpeed(currentAttackIsHeavy) * skillScale * kineticMul;
        }

        attackTimer += Time.deltaTime * kineticMul;

        HandleCombatMovement();

        if (activeSkillDef != null)
        {
            int totalHits = activeSkillDef.HitCount;
            while (skillHitsDelivered < totalHits && attackTimer >= currentAttackDuration * activeSkillDef.GetHitTimingRatio(skillHitsDelivered))
            {
                int hitIdx = skillHitsDelivered;
                skillHitsDelivered++;
                hasDealtDamage = true;
                ApplyMasterSkillHit(activeSkillDef, hitIdx, totalHits);
            }
        }
        else if (!hasDealtDamage)
        {
            float hitTimingRatio = GetCurrentHitTimingRatio();
            if (attackTimer >= currentAttackDuration * hitTimingRatio)
            {
                CheckAndApplyHit();
            }
        }

        // Sifu-style recovery cancel: move out cleanly once all hits of the attack have landed.
        bool allHitsDone = activeSkillDef == null ? hasDealtDamage : (skillHitsDelivered >= activeSkillDef.HitCount);
        float cancelRatio = activeSkillDef != null
            ? Mathf.Max(recoveryCancelRatio, activeSkillDef.GetLastHitTimingRatio() + 0.08f)
            : recoveryCancelRatio;
        if (allHitsDone && !hasBufferedAttack && moveInput.sqrMagnitude >= 0.04f && attackTimer >= currentAttackDuration * cancelRatio)
        {
            CancelAttackToLocomotion();
            HandleFreeMovement();
            return;
        }

        if (attackTimer >= currentAttackDuration)
        {
            if (hasBufferedAttack)
            {
                bool nextIsHeavy = bufferedAttackIsHeavy;
                hasBufferedAttack = false;
                ExecuteNextComboStep(nextIsHeavy, fromBuffer: true);
            }
            else
            {
                if (animator != null) animator.speed = 1.0f;
                isAttacking = false;
                ResetSkillCastState();
                usingLockOnBlendState = false;
                comboResetTimer = comboWindowTime;
                timeSinceLastAttackEnded = 0f;
                RestoreLocomotionOrGuardState();
            }
        }
    }

    private void CancelAttackToLocomotion()
    {
        isAttacking = false;
        isJumping = false;
        isAirAnimPlaying = false;
        jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
        ResetSkillCastState();
        hasBufferedAttack = false;
        usingLockOnBlendState = false;
        comboResetTimer = comboWindowTime;
        timeSinceLastAttackEnded = 0f;

        if (animator != null)
        {
            animator.speed = 1.0f;
            RestoreLocomotionOrGuardState();
        }
    }

    private Vector3 GetCameraRelativeInputDirection()
    {
        Vector3 input = new Vector3(moveInput.x, 0.0f, moveInput.y);
        if (input.sqrMagnitude < 0.01f) return Vector3.zero;

        input.Normalize();
        float cameraAngleY = cameraTransform != null ? cameraTransform.eulerAngles.y : 0f;
        float targetAngle = Mathf.Atan2(input.x, input.z) * Mathf.Rad2Deg + cameraAngleY;
        return Quaternion.Euler(0.0f, targetAngle, 0.0f) * Vector3.forward;
    }

    private void HandleFreeMovement()
    {
        Vector3 desiredDir = GetCameraRelativeInputDirection();
        bool hasInput = desiredDir.sqrMagnitude > 0.01f;

        if (IsGuarding)
        {
            if (IsLockedOn) targetEnemy = lockedTarget;
            else if (targetEnemy == null) targetEnemy = FindBestTarget();

            if (targetEnemy != null)
            {
                FaceTransformPlanar(targetEnemy, softLockRotationSpeed * 0.75f);
            }

            Vector3 targetVelocity = hasInput ? desiredDir * guardWalkSpeed : Vector3.zero;
            float rate = hasInput ? acceleration : deceleration;
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, rate * Time.deltaTime);
        }
        else if (IsLockedOn && !IsSprinting)
        {
            FaceTransformPlanar(lockedTarget, lockOnRotationSpeed);
            Vector3 targetVelocity = hasInput ? desiredDir * lockOnStrafeSpeed : Vector3.zero;
            float rate = (hasInput ? acceleration : deceleration) * (IsGrounded ? 1f : airControlMultiplier);
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, rate * Time.deltaTime);
        }
        else if (hasInput)
        {
            float targetAngle = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            float angleDiff = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, targetAngle));

            float effectiveTurnTime = angleDiff > 100f ? rotationSmoothTime * 0.45f : rotationSmoothTime;
            float smoothAngle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref rotationVelocity, effectiveTurnTime);
            transform.rotation = Quaternion.Euler(0.0f, smoothAngle, 0.0f);

            float targetSpeed = isSprinting ? sprintSpeed : walkSpeed;
            float alignment = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(1.0f - (angleDiff / 180f)));
            Vector3 targetVelocity = desiredDir * (targetSpeed * alignment);
            float accelRate = acceleration * (IsGrounded ? 1f : airControlMultiplier);
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, accelRate * Time.deltaTime);
        }
        else
        {
            float decelRate = deceleration * (IsGrounded ? 1f : airControlMultiplier);
            planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, decelRate * Time.deltaTime);
        }

        Vector3 moveVector = new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.z) * Time.deltaTime;
        MoveCharacter(moveVector);
    }

    private void FaceTransformPlanar(Transform lookTarget, float degPerSec)
    {
        if (lookTarget == null) return;
        Vector3 toTarget = lookTarget.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(toTarget);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, degPerSec * Time.deltaTime);
        }
    }

    private void HandleDodgeMovement()
    {
        dodgeTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(dodgeTimer / Mathf.Max(0.05f, dodgeDuration));

        // Two-phase Step-Dodge: fast burst then sharp foot-plant brake down to zero tail slide.
        float speedFactor = progress < 0.58f
            ? 1.25f * Mathf.Sin((progress / 0.58f) * Mathf.PI * 0.52f + 0.30f)
            : Mathf.Pow(1f - ((progress - 0.58f) / 0.42f), 2.2f) * 0.65f;

        Vector3 stepVelocity = dodgeDirection * (dodgeSpeed * speedFactor);
        planarVelocity = progress < 0.85f ? stepVelocity * 0.35f : Vector3.zero;

        if (IsLockedOn)
        {
            FaceTransformPlanar(lockedTarget, softLockRotationSpeed * 0.65f);
        }

        Vector3 moveVector = new Vector3(stepVelocity.x, verticalVelocity, stepVelocity.z) * Time.deltaTime;
        MoveCharacter(moveVector);

        if (dodgeTimer >= dodgeDuration)
        {
            isDodging = false;
            planarVelocity = Vector3.zero;
            dodgeCooldownTimer = dodgeCooldown;
            if (animator != null) animator.speed = 1.0f;
            RestoreLocomotionOrGuardState();
        }
    }

    private void HandleAvoidMovement()
    {
        avoidTimer += Time.deltaTime;
        // Sifu Avoid stays firmly anchored in place inside melee pocket!
        planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, 65f * Time.deltaTime);

        Transform focusTarget = IsLockedOn ? lockedTarget : (targetEnemy != null ? targetEnemy : FindBestTarget());
        if (focusTarget != null)
        {
            FaceTransformPlanar(focusTarget, softLockRotationSpeed * 0.85f);
        }

        Vector3 moveVector = new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.z) * Time.deltaTime;
        MoveCharacter(moveVector);

        if (avoidTimer >= avoidDuration)
        {
            isAvoiding = false;
            currentAvoidDirection = AvoidDirection.None;
            avoidCooldownTimer = avoidCooldown;
            if (animator != null) animator.speed = 1.0f;

            bool stillGuarding = (useTestInputOverride && testGuardHeld) ||
                                 (!useTestInputOverride && parryGuardAction != null && parryGuardAction.IsPressed());
            if (stillGuarding && guardBreakStunTimer <= 0f)
            {
                if (BeginGuard(grantParryWindow: guardBufferTimer > 0f)) guardBufferTimer = 0f;
            }
            else
            {
                RestoreLocomotionOrGuardState();
            }
        }
    }

    private void RestoreLocomotionOrGuardState()
    {
        if (animator == null) return;
        usingGuardIdleState = false;
        bool useLockState = IsActivelyLockOnStrafing && animator.HasState(0, LockOnLocomotionHash);
        int targetHash = useLockState ? LockOnLocomotionHash : LocomotionStateHash;
        usingLockOnBlendState = useLockState;
        if (animator.HasState(0, targetHash))
        {
            animator.CrossFadeInFixedTime(targetHash, 0.10f);
        }
    }

    private void QueueJump()
    {
        jumpBufferTimer = jumpBufferTime;
    }

    private bool CanStartJump()
    {
        return !IsGrabbed && !IsCinematicLocked && !isInventoryOpen &&
               !isAttacking && !isDodging && !isAvoiding &&
               hitReactionTimer <= 0f && guardBreakStunTimer <= 0f;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Only record contacts genuinely underneath the player's feet (ignore side wall/pillar/curb bumps)
        if (characterController == null) return;
        float footBandMaxY = transform.position.y + characterController.radius * 0.55f;
        if (hit.point.y <= footBandMaxY && hit.normal.y > 0.30f && hit.normal.y < 0.995f)
        {
            lastHitGroundNormal = hit.normal;
            lastHitGroundFrame = Time.frameCount;
        }
    }

    private void EvaluateGroundSlope()
    {
        if (characterController == null || !characterController.isGrounded)
        {
            groundContactNormal = Vector3.up;
            isOnSteepSlope = false;
            return;
        }

        Vector3 bestNormal = Vector3.up;
        float slopeAngle = 0f;
        bool gotRaycastGround = false;

        int mask = ~SunShadeMeshCaster.ShadeLayerMask;
        Vector3 origin = transform.position + Vector3.up * 0.45f;
        float radius = Mathf.Max(0.12f, characterController.radius * 0.65f);
        if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, 0.80f, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && !hit.transform.IsChildOf(transform) && hit.normal.y > 0.25f)
            {
                gotRaycastGround = true;
                bestNormal = hit.normal;
                slopeAngle = Vector3.Angle(hit.normal, Vector3.up);
            }
        }

        if (!gotRaycastGround && Time.frameCount - lastHitGroundFrame <= 1)
        {
            bestNormal = lastHitGroundNormal;
            slopeAngle = Vector3.Angle(lastHitGroundNormal, Vector3.up);
        }

        groundContactNormal = bestNormal;
        // Steep terrain slope only (above maxClimbSlopeLimit and below vertical wall threshold)
        isOnSteepSlope = slopeAngle > maxClimbSlopeLimit && slopeAngle < 78f;
    }

    private void UpdateJumpAndAirState()
    {
        if (characterController == null) return;

        EvaluateGroundSlope();

        bool isGroundedNow = characterController.isGrounded;
        if (isGroundedNow)
        {
            if (isOnSteepSlope)
            {
                // Block jump-spamming up steep mountain slopes
                coyoteTimer = 0f;
                jumpBufferTimer = 0f;
            }
            else
            {
                coyoteTimer = coyoteTime;
            }
            fallAirTime = 0f;

            if ((isJumping || isAirAnimPlaying) && verticalVelocity <= 0.1f)
            {
                OnLanded();
            }
        }
        else
        {
            if (coyoteTimer > 0f) coyoteTimer -= Time.deltaTime;
            fallAirTime += Time.deltaTime;

            if (!isJumping && !isAirAnimPlaying && fallAirTime > 0.18f &&
                !isAttacking && !isDodging && !isAvoiding && !IsGuarding && hitReactionTimer <= 0f)
            {
                isAirAnimPlaying = true;
                usingLockOnBlendState = false;
                if (animator != null && animator.HasState(0, JumpFallHash))
                {
                    animator.speed = 1.0f;
                    animator.CrossFadeInFixedTime(JumpFallHash, 0.12f);
                }
            }
        }

        wasGroundedLastFrame = isGroundedNow;

        if (jumpBufferTimer > 0f && coyoteTimer > 0f && jumpCooldownTimer <= 0f && CanStartJump())
        {
            if (isGuarding)
            {
                isGuarding = false;
                parryWindowTimer = 0f;
            }

            verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * Mathf.Max(0.2f, jumpHeight));
            isJumping = true;
            isAirAnimPlaying = true;
            usingLockOnBlendState = false;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            jumpCooldownTimer = jumpCooldown;
            jumpLandTimer = 0f;
            fallAirTime = 0f;
            characterController.stepOffset = 0f;

            if (animator != null && animator.HasState(0, JumpBeginHash))
            {
                animator.speed = 1.0f;
                animator.CrossFadeInFixedTime(JumpBeginHash, 0.06f, 0, 0f);
            }
        }

        // Disable PhysX CCT stepOffset while airborne so jumping NEVER snags or steps onto phantom air edges.
        bool groundedStable = isGroundedNow && !isJumping && verticalVelocity <= 0.1f;
        characterController.stepOffset = groundedStable ? baseStepOffset : 0f;
    }

    private void OnLanded()
    {
        isJumping = false;
        isAirAnimPlaying = false;

        if (isAttacking || isDodging || isAvoiding || IsGuarding || hitReactionTimer > 0f || jumpBufferTimer > 0f)
        {
            return;
        }

        if (animator != null && CurrentPlanarSpeed <= walkSpeed * 0.75f && animator.HasState(0, JumpLandHash))
        {
            jumpLandTimer = jumpLandDuration;
            animator.speed = 1.0f;
            animator.CrossFadeInFixedTime(JumpLandHash, 0.06f, 0, 0f);
        }
        else
        {
            RestoreLocomotionOrGuardState();
        }
    }

    private void ApplyGravity()
    {
        if (characterController.isGrounded && verticalVelocity <= 0.0f)
        {
            // Strong grounded snap keeps feet firmly planted on desert/mountain slopes without mid-air flicker.
            verticalVelocity = -3.5f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }
    }

    private CollisionFlags MoveCharacter(Vector3 motion)
    {
        if (characterController == null) return CollisionFlags.None;

        if (isOnSteepSlope && characterController.isGrounded)
        {
            // Prevent climbing uphill on steep slopes and slide smoothly back down
            Vector3 downhillHoriz = new Vector3(groundContactNormal.x, 0f, groundContactNormal.z);
            if (downhillHoriz.sqrMagnitude > 0.0001f)
            {
                downhillHoriz.Normalize();
                Vector3 planar = new Vector3(motion.x, 0f, motion.z);
                float alongDownhill = Vector3.Dot(planar, downhillHoriz);
                if (alongDownhill < 0f)
                {
                    motion -= downhillHoriz * alongDownhill;
                }
                Vector3 slideDir = Vector3.ProjectOnPlane(Vector3.down, groundContactNormal).normalized;
                motion += slideDir * (steepSlopeSlideSpeed * Time.deltaTime);
            }
        }

        CollisionFlags flags = characterController.Move(motion);
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            // Immediately clear upward velocity on ceiling/canopy bump so Player never hovers on air.
            verticalVelocity = 0f;
        }
        return flags;
    }

    private void SyncAttackRootMotionState()
    {
        if (animator == null || IsGrabbed) return;
        bool wantRootMotion = ShouldConsumeAttackRootMotion;
        if (animator.applyRootMotion != wantRootMotion)
        {
            animator.applyRootMotion = wantRootMotion;
        }
    }

    public void ConsumeAttackRootMotion(Vector3 planarDelta)
    {
        if (!ShouldConsumeAttackRootMotion || characterController == null || !characterController.enabled) return;

        planarDelta.y = 0f;
        if (planarDelta.sqrMagnitude <= 0.0000001f) return;

        planarDelta = ClampCombatPlanarMotionAgainstEnemies(planarDelta);
        if (planarDelta.sqrMagnitude <= 0.0000001f) return;

        // Keep grounded contact steady on gentle downhill slopes during long sliding skills.
        if (characterController.isGrounded && verticalVelocity <= 0f)
        {
            planarDelta.y = -0.15f * Time.deltaTime;
        }

        MoveCharacter(planarDelta);
    }

    private Vector3 ClampCombatPlanarMotionAgainstEnemies(Vector3 planarDelta)
    {
        if (planarDelta.sqrMagnitude <= 0.0000001f) return planarDelta;

        float playerRadius = characterController != null ? characterController.radius : 0.35f;
        float stopDistFloor = GetCurrentStopDistance() * 0.85f;
        int checkedCount = 0;

        if (targetEnemy != null && IsLivingEnemyTransform(targetEnemy))
        {
            combatCheckedEnemies[checkedCount++] = targetEnemy;
            planarDelta = ApplySingleEnemyStopConstraint(planarDelta, targetEnemy, playerRadius, stopDistFloor, isPrimaryTarget: true);
        }

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, 2.8f, combatEnemyOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = combatEnemyOverlapBuffer[i];
            if (col == null || col.transform.IsChildOf(transform)) continue;

            Transform enemyRoot = ResolveLivingEnemyRoot(col);
            if (enemyRoot == null) continue;

            bool alreadyChecked = false;
            for (int j = 0; j < checkedCount; j++)
            {
                if (combatCheckedEnemies[j] == enemyRoot)
                {
                    alreadyChecked = true;
                    break;
                }
            }
            if (alreadyChecked) continue;

            if (checkedCount < combatCheckedEnemies.Length)
            {
                combatCheckedEnemies[checkedCount++] = enemyRoot;
            }

            planarDelta = ApplySingleEnemyStopConstraint(planarDelta, enemyRoot, playerRadius, stopDistFloor, isPrimaryTarget: false);
        }

        return planarDelta;
    }

    private Vector3 ApplySingleEnemyStopConstraint(Vector3 planarDelta, Transform enemy, float playerRadius, float stopDistFloor, bool isPrimaryTarget)
    {
        Vector3 toEnemy = enemy.position - transform.position;
        toEnemy.y = 0f;
        float distNow = toEnemy.magnitude;

        float enemyRadius = 0.42f;
        if (enemy.TryGetComponent(out CharacterController enemyCc))
        {
            enemyRadius = enemyCc.radius;
        }
        else if (enemy.TryGetComponent(out CapsuleCollider enemyCap))
        {
            enemyRadius = enemyCap.radius * Mathf.Max(Mathf.Abs(enemy.lossyScale.x), Mathf.Abs(enemy.lossyScale.z));
        }

        float minSep = playerRadius + enemyRadius + 0.16f;
        if (isPrimaryTarget)
        {
            minSep = Mathf.Max(minSep, stopDistFloor);
        }

        if (distNow < 0.001f)
        {
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
            {
                fwd.Normalize();
                float fwdDot = Vector3.Dot(planarDelta, fwd);
                if (fwdDot > 0f) planarDelta -= fwd * fwdDot;
            }
            return planarDelta;
        }

        Vector3 dirToEnemy = toEnemy / distNow;
        float toward = Vector3.Dot(planarDelta, dirToEnemy);
        if (toward <= 0f) return planarDelta;

        float allowedToward = Mathf.Max(0f, distNow - minSep);
        if (toward > allowedToward)
        {
            planarDelta -= dirToEnemy * (toward - allowedToward);

            // Prevent sliding off the enemy's shoulder and ending up behind them during close-range lunges.
            if (distNow <= minSep + 0.22f && (isPrimaryTarget || Vector3.Dot(transform.forward, dirToEnemy) > 0.55f))
            {
                Vector3 lateral = Vector3.ProjectOnPlane(planarDelta, dirToEnemy);
                planarDelta -= lateral * 0.65f;
            }
        }

        return planarDelta;
    }

    private static Transform ResolveLivingEnemyRoot(Collider col)
    {
        Transform t = col.transform;
        for (int depth = 0; depth < 5 && t != null; depth++)
        {
            if (t.CompareTag("Enemy"))
            {
                return IsLivingEnemyTransform(t) ? t : null;
            }
            t = t.parent;
        }
        return null;
    }

    private static bool IsLivingEnemyTransform(Transform enemy)
    {
        if (enemy == null || !enemy.gameObject.activeInHierarchy) return false;
        if (enemy.TryGetComponent(out DesertEnemyController desert) && desert.IsDead) return false;
        if (enemy.TryGetComponent(out LavaBossController boss) && boss.State == LavaBossController.Mode.Dead) return false;
        return true;
    }

    private void HandleCombatMovement()
    {
        Vector3 moveVector = Vector3.zero;
        bool hasStrongRootStride = currentAttackRootTravel >= 0.40f;

        if (targetEnemy != null)
        {
            Vector3 directionToEnemy = targetEnemy.position - transform.position;
            directionToEnemy.y = 0f;

            if (directionToEnemy.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(directionToEnemy);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, softLockRotationSpeed * Time.deltaTime);
            }

            float distance = directionToEnemy.magnitude;
            float currentStopDist = GetCurrentStopDistance();
            float remaining = distance - currentStopDist;
            float effectiveRange = activeSkillDef != null ? Mathf.Max(attackRange, activeSkillDef.lungeRange) : attackRange;

            // For long-sliding root-motion skills, let the animation's own stride cover the normal approach
            // and only supplement magnetism for the extra gap beyond what root motion will carry.
            float expectedRootCoverage = hasStrongRootStride
                ? currentAttackRootTravel * Mathf.Clamp01(1f - AttackProgress) * 0.65f
                : 0f;
            float lungeNeeded = remaining - expectedRootCoverage;

            // Chỉ lướt áp sát khi đứng trong tầm effectiveRange, ngoài tầm thì chỉ đánh animation tại chỗ
            if (lungeNeeded > 0.02f && distance <= effectiveRange)
            {
                float hitP = Mathf.Max(0.15f, GetCurrentHitTimingRatio());
                float approachT = Mathf.Clamp01(AttackProgress / hitP);
                // EaseOutExpo lunge: explosive snap into range, smoothly braking to a firm plant on impact
                float lungeEase = 1f - Mathf.Pow(2f, -6f * approachT);
                float burstSpeed = AttackProgress < hitP
                    ? Mathf.Lerp(dashSpeed * 1.75f, dashSpeed * 0.75f, lungeEase)
                    : dashSpeed * 0.42f;
                float step = Mathf.Min(lungeNeeded, burstSpeed * Time.deltaTime);
                moveVector = directionToEnemy.normalized * step;
            }
        }
        else if (!hasStrongRootStride)
        {
            // Smooth EaseOutExpo step-in burst that drives hips into the strike and plants cleanly on impact
            float hitP = Mathf.Max(0.15f, GetCurrentHitTimingRatio());
            if (AttackProgress < hitP)
            {
                float t = Mathf.Clamp01(AttackProgress / hitP);
                float burst = Mathf.Sin(t * Mathf.PI) * (1f - 0.35f * t);
                moveVector = transform.forward * ((1.8f + 4.8f * burst) * Time.deltaTime);
            }
        }

        moveVector = ClampCombatPlanarMotionAgainstEnemies(moveVector);
        moveVector.y = verticalVelocity * Time.deltaTime;
        MoveCharacter(moveVector);
    }

    private Transform FindBestTarget(float? rangeOverride = null)
    {
        if (IsLockedOn) return lockedTarget;

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        if (enemies == null || enemies.Length == 0) return null;

        float searchRange = rangeOverride ?? attackRange;
        Transform bestTarget = null;
        float highestScore = float.MinValue;

        Vector3 preferredDirection = GetCameraRelativeInputDirection();
        bool hasInput = preferredDirection.sqrMagnitude >= 0.01f;
        if (!hasInput)
        {
            preferredDirection = cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
                : transform.forward;
        }

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;

            Vector3 directionToEnemy = enemy.transform.position - transform.position;
            directionToEnemy.y = 0f;

            float distance = directionToEnemy.magnitude;
            if (distance <= searchRange)
            {
                float angle = Vector3.Angle(preferredDirection, directionToEnemy);
                float anglePenalty = angle / 180f;
                float score = (searchRange - distance) * 2.0f + (1.0f - anglePenalty) * 5.0f;

                if (hasInput && angle < 60f)
                {
                    score += 10.0f;
                }

                if (score > highestScore)
                {
                    highestScore = score;
                    bestTarget = enemy.transform;
                }
            }
        }

        return bestTarget;
    }

    private void ValidateLockOnTarget()
    {
        if (lockedTarget == null) return;
        if (!lockedTarget.gameObject.activeInHierarchy || !lockedTarget.CompareTag("Enemy"))
        {
            lockedTarget = null;
            return;
        }

        Vector3 flat = lockedTarget.position - transform.position;
        flat.y = 0f;
        if (flat.magnitude > lockOnBreakRange)
        {
            lockedTarget = null;
        }
    }

    private System.Collections.Generic.List<Transform> CollectLockOnCandidates()
    {
        System.Collections.Generic.List<Transform> list = new System.Collections.Generic.List<Transform>();
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        if (enemies == null) return list;

        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject go = enemies[i];
            if (go == null || !go.activeInHierarchy) continue;
            Vector3 flat = go.transform.position - transform.position;
            flat.y = 0f;
            if (flat.magnitude <= lockOnMaxRange)
            {
                list.Add(go.transform);
            }
        }

        // Deterministic screen/azimuth sort around camera forward -> right so 1/2 switching feels natural left-to-right.
        Vector3 refForward = cameraTransform != null
            ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
            : transform.forward;
        if (refForward.sqrMagnitude < 0.01f) refForward = transform.forward;

        list.Sort((a, b) =>
        {
            float angA = Vector3.SignedAngle(refForward, Vector3.ProjectOnPlane(a.position - transform.position, Vector3.up), Vector3.up);
            float angB = Vector3.SignedAngle(refForward, Vector3.ProjectOnPlane(b.position - transform.position, Vector3.up), Vector3.up);
            return angA.CompareTo(angB);
        });
        return list;
    }

    public void ToggleLockOn()
    {
        if (IsLockedOn)
        {
            lockedTarget = null;
            targetEnemy = null;
            if (!isAttacking && !isDodging && !isAvoiding && !IsGuarding && animator != null)
            {
                RestoreLocomotionOrGuardState();
            }
            return;
        }

        System.Collections.Generic.List<Transform> candidates = CollectLockOnCandidates();
        if (candidates.Count == 0) return;

        Vector3 camForward = cameraTransform != null
            ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized
            : transform.forward;

        Transform best = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            Transform c = candidates[i];
            Vector3 flat = c.position - transform.position;
            flat.y = 0f;
            float dist = flat.magnitude;
            float align = Vector3.Dot(camForward, flat.sqrMagnitude > 0.001f ? flat.normalized : camForward);
            float score = align * 6.0f + (lockOnMaxRange - dist);
            if (c.GetComponent<SparringEnemy>() != null || c.GetComponent<DesertEnemyController>() != null) score += 2.5f;
            if (score > bestScore)
            {
                bestScore = score;
                best = c;
            }
        }

        SetLockOnTarget(best);
    }

    public void CycleLockOnTarget(int directionStep)
    {
        System.Collections.Generic.List<Transform> candidates = CollectLockOnCandidates();
        if (candidates.Count == 0)
        {
            SetLockOnTarget(null);
            return;
        }

        if (candidates.Count == 1)
        {
            SetLockOnTarget(candidates[0]);
            return;
        }

        int currentIndex = lockedTarget != null ? candidates.IndexOf(lockedTarget) : -1;
        if (currentIndex < 0)
        {
            SetLockOnTarget(candidates[0]);
            return;
        }

        int step = directionStep >= 0 ? 1 : -1;
        int nextIndex = (currentIndex + step + candidates.Count) % candidates.Count;
        SetLockOnTarget(candidates[nextIndex]);
    }

    public void SetLockOnTarget(Transform target)
    {
        lockedTarget = target;
        if (lockedTarget != null)
        {
            targetEnemy = lockedTarget;
        }
        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.SetLockOnTarget(IsLockedOn ? lockedTarget : null);
        }
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        float planarSpeed = CurrentPlanarSpeed;
        float animTarget = 0f;
        bool isFreeMoveState = !isAttacking && !isDodging && !isAvoiding && !isJumping && !isAirAnimPlaying && jumpLandTimer <= 0f && hitReactionTimer <= 0f;

        if (isFreeMoveState)
        {
            if (IsGuarding)
            {
                if (planarSpeed > 0.12f)
                {
                    animTarget = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, walkSpeed));
                }
            }
            else if (planarSpeed > 0.1f)
            {
                // Map Idle (0) -> Walk (1.0) -> true Run_F clip (1.8) at natural 1.0x speed.
                animTarget = planarSpeed <= walkSpeed
                    ? Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, walkSpeed))
                    : 1.0f + Mathf.Clamp01((planarSpeed - walkSpeed) / Mathf.Max(0.1f, sprintSpeed - walkSpeed)) * 0.8f;
            }
        }

        animator.SetFloat(SpeedHash, animTarget, 0.12f, Time.deltaTime);

        Vector3 localVel = transform.InverseTransformDirection(planarVelocity);
        float maxStrafeRef = Mathf.Max(0.1f, lockOnStrafeSpeed);
        animator.SetFloat(MoveXHash, Mathf.Clamp(localVel.x / maxStrafeRef, -1f, 1f), 0.08f, Time.deltaTime);
        animator.SetFloat(MoveZHash, Mathf.Clamp(localVel.z / maxStrafeRef, -1f, 1f), 0.08f, Time.deltaTime);

        bool isPlayingGuardHit = IsGuarding &&
            (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == GuardHitHash ||
             (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == GuardHitHash));

        if (isFreeMoveState && hitstopTimer <= 0f)
        {
            // Dedicated Run_F clip plays at natural 1.0x cadence instead of accelerating Walk_F!
            animator.speed = 1.0f;

            if (IsGuarding)
            {
                if (!isPlayingGuardHit)
                {
                    if (planarSpeed > 0.12f)
                    {
                        usingGuardIdleState = false;
                        bool wantsLockState = animator.HasState(0, LockOnLocomotionHash);
                        int desiredHash = wantsLockState ? LockOnLocomotionHash : LocomotionStateHash;
                        var baseInfo = animator.GetCurrentAnimatorStateInfo(0);
                        var nextInfo = animator.GetNextAnimatorStateInfo(0);
                        bool inDesired = baseInfo.shortNameHash == desiredHash ||
                                         (animator.IsInTransition(0) && nextInfo.shortNameHash == desiredHash);
                        if (!inDesired || usingLockOnBlendState != wantsLockState)
                        {
                            usingLockOnBlendState = wantsLockState;
                            if (animator.HasState(0, desiredHash))
                            {
                                animator.CrossFadeInFixedTime(desiredHash, 0.10f, 0);
                            }
                        }
                    }
                    else
                    {
                        usingLockOnBlendState = false;
                        var baseInfo = animator.GetCurrentAnimatorStateInfo(0);
                        var nextInfo = animator.GetNextAnimatorStateInfo(0);
                        bool inGuardIdle = baseInfo.shortNameHash == GuardIdleHash ||
                                           (animator.IsInTransition(0) && nextInfo.shortNameHash == GuardIdleHash);
                        if (!usingGuardIdleState || !inGuardIdle)
                        {
                            usingGuardIdleState = true;
                            if (animator.HasState(0, GuardIdleHash))
                            {
                                animator.CrossFadeInFixedTime(GuardIdleHash, 0.10f, 0);
                            }
                        }
                    }
                }
            }
            else
            {
                usingGuardIdleState = false;
                bool wantsLockState = IsActivelyLockOnStrafing && animator.HasState(0, LockOnLocomotionHash);
                if (wantsLockState != usingLockOnBlendState)
                {
                    usingLockOnBlendState = wantsLockState;
                    int desiredHash = wantsLockState ? LockOnLocomotionHash : LocomotionStateHash;
                    if (animator.HasState(0, desiredHash))
                    {
                        animator.CrossFadeInFixedTime(desiredHash, 0.10f);
                    }
                }
            }
        }

        // UpperBody layer: active during Guard-Walk/Strafe AND Lock-On side strafing
        int upperBodyLayerIndex = animator.GetLayerIndex("UpperBody");
        if (upperBodyLayerIndex != -1)
        {
            bool isGuardingMove = isFreeMoveState && IsGuarding && planarSpeed > 0.12f && !isPlayingGuardHit;
            bool isLockOnSideWalking = IsActivelyLockOnStrafing
                                       && !IsSprinting
                                       && Mathf.Abs(moveInput.x) > 0.2f
                                       && !isAttacking && !isDodging && !isAvoiding && !isJumping && !isAirAnimPlaying
                                       && !IsGuarding && hitReactionTimer <= 0f;

            if (isGuardingMove || isLockOnSideWalking)
            {
                int desiredUpperHash = (isGuardingMove && animator.HasState(upperBodyLayerIndex, GuardIdleHash))
                    ? GuardIdleHash
                    : FightIdleHash;
                if (animator.HasState(upperBodyLayerIndex, desiredUpperHash))
                {
                    var upperInfo = animator.GetCurrentAnimatorStateInfo(upperBodyLayerIndex);
                    var upperNext = animator.GetNextAnimatorStateInfo(upperBodyLayerIndex);
                    bool alreadyUpper = upperInfo.shortNameHash == desiredUpperHash ||
                                        (animator.IsInTransition(upperBodyLayerIndex) && upperNext.shortNameHash == desiredUpperHash);
                    if (!alreadyUpper)
                    {
                        animator.CrossFadeInFixedTime(desiredUpperHash, 0.08f, upperBodyLayerIndex);
                    }
                }
            }

            float targetWeight = (isGuardingMove || isLockOnSideWalking) ? 1.0f : 0.0f;
            float currentWeight = animator.GetLayerWeight(upperBodyLayerIndex);
            float blendSpeed = isGuardingMove ? 12.0f : 8.0f;
            float newWeight = Mathf.MoveTowards(currentWeight, targetWeight, blendSpeed * Time.deltaTime);
            animator.SetLayerWeight(upperBodyLayerIndex, newWeight);
        }
    }

    private void ApplyProceduralSprintLean()
    {
        float dt = Time.deltaTime;
        float currentYaw = transform.eulerAngles.y;
        float yawRate = dt > 0.0001f ? Mathf.DeltaAngle(lastYaw, currentYaw) / dt : 0f;
        lastYaw = currentYaw;

        float targetForwardLean = IsSprinting ? sprintForwardLeanAngle : 0f;
        float speedFactor = Mathf.Clamp01(CurrentPlanarSpeed / Mathf.Max(0.1f, sprintSpeed));
        float targetBank = (!isAttacking && !isDodging && !isAvoiding && !IsGuarding)
            ? Mathf.Clamp(yawRate / 360f, -1f, 1f) * turnBankAngle * speedFactor
            : 0f;

        float alpha = 1f - Mathf.Exp(-12f * dt);
        currentForwardLean = Mathf.Lerp(currentForwardLean, targetForwardLean, alpha);
        currentBankLean = Mathf.Lerp(currentBankLean, targetBank, alpha);

        if (spineBone != null && (Mathf.Abs(currentForwardLean) > 0.05f || Mathf.Abs(currentBankLean) > 0.05f))
        {
            Quaternion pitch = Quaternion.AngleAxis(currentForwardLean, transform.right);
            Quaternion bank = Quaternion.AngleAxis(-currentBankLean, transform.forward);
            spineBone.rotation = pitch * bank * spineBone.rotation;
        }
    }

    #region Combat & Defense Resolution

    public void ReceiveEnemyAttack(Transform attacker, float knockbackForce, IEnemyAttackSource sourceEnemy, AttackHeight attackHeight = AttackHeight.HighMid, float hpDamage = 0f, bool isGuardCrush = false)
    {
        if (IsGrabbed || IsCinematicLocked) return;
        Vector3 awayDir = attacker != null ? (transform.position - attacker.position) : -transform.forward;
        awayDir.y = 0f;
        if (awayDir.sqrMagnitude < 0.001f) awayDir = -transform.forward;
        awayDir.Normalize();

        // 1. Sifu Avoid (Hold Q + Flick Direction): stays in pocket, checks High/Mid vs Low height match!
        if (isAvoiding && avoidTimer <= avoidActiveWindow)
        {
            if (DoesAvoidMatchAttackHeight(currentAvoidDirection, attackHeight))
            {
                AvoidsLanded++;
                GrantCritCounter();
                lastAvoidDirectionUsed = currentAvoidDirection;
                avoidCounterTimer = avoidCounterWindow;
                playerStructure = Mathf.Max(0f, playerStructure - avoidStructureRestore);
                structureRecoveryFreezeTimer = 0f;
                TriggerDefenseBanner("AVOID!");
                actionVfx?.PlayPerfectAvoidVFX(awayDir);
                OnPerfectAvoidVisual?.Invoke();
                ActiveSunburn?.NotifyPerfectAvoid();

                if (thirdPersonCamera != null)
                {
                    thirdPersonCamera.AddImpactShake(0.08f, 0.08f);
                    thirdPersonCamera.AddFovPunch(-2.0f, 0.14f);
                }

                hitstopTimer = 0.06f;
                if (animator != null) animator.speed = 0.15f;

                if (sourceEnemy != null)
                {
                    sourceEnemy.OpenCounterPunishWindow(avoidCounterWindow);
                    if (activeAccessoryMods.VoidTier2AfterimageSlow && sourceEnemy is IAccessoryStatusTarget slowTarget)
                    {
                        slowTarget.ApplyTempoSlow(0.60f, 2.2f);
                        SpawnVoidAfterimage();
                    }
                }
                return;
            }

            // Wrong height weave (e.g., Duck vs Low Sweep or Hop vs High Punch) gets caught!
            isAvoiding = false;
            currentAvoidDirection = AvoidDirection.None;
        }

        // 2. Step-Dodge startup i-frames: repositions cleanly, freezes Structure recovery briefly.
        if (IsInvulnerable)
        {
            EvadesLanded++;
            structureRecoveryFreezeTimer = 0.9f;
            if (ironSkinTimer > 0f)
            {
                actionVfx?.PulseIronSkinDeflect();
                combatAudio?.PlayBlock();
                hitFlashController.TriggerFlash(new Color(1f, 0.84f, 0.32f), 0.18f, pulseHz: 0f, baseBlend: 0.55f, emissionIntensity: 2.2f);
            }
            TriggerDefenseBanner("EVADE!");
            return;
        }

        // 3. Timed Deflect / Parry
        if (IsParryWindowActive)
        {
            ParriesLanded++;
            combatAudio?.PlayParry();
            int deflectStreak = combatAudio != null ? combatAudio.DeflectStreak : 1;
            GrantCritCounter();
            SpawnContactEffect(parryEffect, awayDir);
            Vector3 parryPos = actionVfx != null
                ? actionVfx.GetGuardContactPosition(awayDir)
                : (transform.position + Vector3.up * 0.55f - awayDir * 0.62f);
            actionVfx?.PlayParryDeflectVFX(parryPos, awayDir, deflectStreak);
            OnParryVisual?.Invoke();
            ActiveSunburn?.NotifyPerfectParry();
            TriggerDefenseBanner("PARRY!");
            PlayGuardImpactFeedback(attacker);

            if (thirdPersonCamera != null)
            {
                thirdPersonCamera.AddImpactShake(0.16f, 0.12f);
                thirdPersonCamera.AddFovPunch(-2.8f, 0.12f);
            }

            hitstopTimer = 0.08f;
            if (animator != null) animator.speed = 0.1f;

            if (activeAccessoryMods.EmberTier2FireCounter)
            {
                emberParryCounterTimer = 3.0f;
            }

            if (sourceEnemy != null)
            {
                sourceEnemy.TakeParryStagger(-awayDir);
                if (sourceEnemy is IAccessoryStatusTarget parryTarget &&
                    (activeAccessoryMods.ParryPostureBonusPct > 0f || activeAccessoryMods.EmberTier1ParryPosture))
                {
                    float baseParryPosture = (sourceEnemy is LavaBossController lb && lb.CurrentMove == LavaBossController.Move.Slam)
                        ? 38f
                        : (sourceEnemy is SparringEnemy ? 38f : 28f);
                    float bonusPosture = baseParryPosture * (activeAccessoryMods.ParryPostureBonusPct * 0.01f)
                        + (activeAccessoryMods.EmberTier1ParryPosture ? 12f : 0f);
                    parryTarget.ApplyBonusStructureDamage(bonusPosture, -awayDir);
                }
            }
            return;
        }

        // 4. Held Guard Block (builds Player Structure and triggers Guard Break at 100)
        if (IsGuarding)
        {
            BlocksLanded++;
            PlayGuardImpactFeedback(attacker);

            float rawStructGain = attackHeight == AttackHeight.Low ? blockStructureDamage * 1.25f : blockStructureDamage;
            if (isGuardCrush) rawStructGain *= 1.65f;
            float structGain = rawStructGain * activeAccessoryMods.GuardStructureLossMultiplier;
            playerStructure += structGain;
            timeSinceStructureDamaged = 0f;
            ActiveSunburn?.NotifyPassiveBlock();
            TryActivateTigerShield();

            bool ironHeavyReflect = activeAccessoryMods.IronTier2HeavyGuardReflect &&
                (knockbackForce >= 7f || hpDamage >= 18f || attackHeight == AttackHeight.Low);
            if (ironHeavyReflect && sourceEnemy is IAccessoryStatusTarget reflectTarget)
            {
                reflectTarget.ApplyBonusStructureDamage(rawStructGain * 0.15f, -awayDir);
            }

            if (playerStructure >= MaxPlayerStructure)
            {
                playerStructure = 0f;
                isGuarding = false;
                usingGuardIdleState = false;
                isJumping = false;
                isAirAnimPlaying = false;
                jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
                guardBreakStunTimer = guardBreakDuration;
                hitReactionTimer = 0.55f;
                externalKnockback = ironHeavyReflect ? Vector3.zero : awayDir * (knockbackForce * 1.15f);
                TriggerDefenseBanner("GUARD BROKEN!");
                OnGuardBrokenVisual?.Invoke();
                combatAudio?.PlayGuardBreak();
                actionVfx?.PlayGuardBreakVFX(actionVfx.GetChestPosition(), awayDir);

                if (animator != null && animator.HasState(0, HitFrontHash))
                {
                    animator.speed = 1.0f;
                    animator.Play(HitFrontHash, 0, 0f);
                }
                if (thirdPersonCamera != null)
                {
                    thirdPersonCamera.AddImpactShake(0.22f, 0.18f);
                    thirdPersonCamera.AddFovPunch(-4.5f, 0.22f);
                }
                return;
            }

            TriggerDefenseBanner("BLOCKED");
            if (ironHeavyReflect)
            {
                SpawnContactEffect(parryEffect != null ? parryEffect : hitEffect, awayDir);
                actionVfx?.PlayParryDeflectVFX(actionVfx.GetGuardContactPosition(awayDir), awayDir, 1);
                hitFlashController.TriggerFlash(new Color(0.95f, 0.72f, 0.25f), 0.16f, pulseHz: 0f, baseBlend: 0.45f, emissionIntensity: 1.8f);
            }
            else
            {
                actionVfx?.PlayBlockVFX(actionVfx.GetGuardContactPosition(awayDir), awayDir);
            }
            combatAudio?.PlayBlock();
            externalKnockback = ironHeavyReflect ? Vector3.zero : awayDir * (knockbackForce * (isGuardCrush ? 0.78f : 0.45f));
            if (thirdPersonCamera != null)
            {
                thirdPersonCamera.AddImpactShake(0.06f, 0.08f);
            }
            return;
        }

        // 5. Unblocked Hit
        if (actionVfx != null)
        {
            actionVfx.PlayPlayerHurtVFX(actionVfx.GetGuardContactPosition(awayDir), awayDir);
        }
        else
        {
            SpawnContactEffect(hitEffect, awayDir);
        }
        ApplyUnblockedHit(awayDir, knockbackForce, hpDamage);
    }

    private void SpawnContactEffect(GameObject prefab, Vector3 direction)
    {
        if (!prefab) return;
        var contact = actionVfx != null
            ? actionVfx.GetGuardContactPosition(direction)
            : (transform.position + Vector3.up * .55f - direction * .62f);
        Destroy(Instantiate(prefab, contact, Quaternion.LookRotation(direction)), 1f);
    }

    public void ReceiveUnblockableAoE(Vector3 origin, float hpDamage, float knockbackForce)
    {
        if (IsGrabbed || IsCinematicLocked) return;
        if (IsInvulnerable)
        {
            EvadesLanded++;
            if (ironSkinTimer > 0f)
            {
                actionVfx?.PulseIronSkinDeflect();
                combatAudio?.PlayBlock();
            }
            TriggerDefenseBanner("EVADE!");
            return;
        }
        Vector3 away = Vector3.ProjectOnPlane(transform.position - origin, Vector3.up);
        Vector3 direction = away.sqrMagnitude > .001f ? away.normalized : -transform.forward;
        if (hpDamage <= 0)
        {
            if (hyperArmorTimer <= 0f) externalKnockback = direction * knockbackForce;
            if (thirdPersonCamera) thirdPersonCamera.AddImpactShake(.09f, .14f);
            return;
        }
        ApplyUnblockedHit(direction, knockbackForce, hpDamage);
    }

    private void ApplyUnblockedHit(Vector3 awayDir, float knockbackForce, float hpDamage)
    {
        combatAudio?.PlayHurt();
        float damageScale = hyperArmorTimer > 0f ? 0.5f : 1f;
        if (hpDamage > 0) playerHealth?.TakeDamage(ScaleIncomingDamage(hpDamage * damageScale));
        if (playerHealth != null && playerHealth.IsDead)
        {
            HandlePlayerDied();
            return;
        }
        if (hyperArmorTimer > 0f)
        {
            hitFlashController.TriggerFlash(new Color(0.98f, 0.72f, 0.22f), 0.22f, pulseHz: 0f, baseBlend: 0.45f, emissionIntensity: 1.5f);
            return;
        }
        isAttacking = false;
        isJumping = false;
        isAirAnimPlaying = false;
        jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
        ResetSkillCastState();
        hasBufferedAttack = false;
        hitReactionTimer = 0.42f;
        externalKnockback = awayDir * knockbackForce;
        playerStructure = Mathf.Min(90f, playerStructure + 14f);
        timeSinceStructureDamaged = 0f;
        TryActivateTigerShield();

        if (animator != null && animator.HasState(0, HitFrontHash))
        {
            animator.speed = 1.0f;
            animator.Play(HitFrontHash, 0, 0f);
        }

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.AddImpactShake(0.11f, 0.10f);
        }
    }

    private bool deathHandled;
    private float deathElapsed;
    private Quaternion deathStartRot;
    public bool HasCollapsedOnDeath => deathHandled && deathElapsed > 0.12f;

    private void HandlePlayerDied()
    {
        if (deathHandled) return;
        deathHandled = true;
        deathElapsed = 0f;
        deathStartRot = transform.rotation;

        isAttacking = false;
        isDodging = false;
        isAvoiding = false;
        isGuarding = false;
        isJumping = false;
        isAirAnimPlaying = false;
        hitReactionTimer = 0f;
        guardBreakStunTimer = 0f;
        hitstopTimer = 0f;
        planarVelocity = Vector3.zero;
        externalKnockback = Vector3.zero;
        lockedTarget = null;
        targetEnemy = null;
        ResetSkillCastState();

        if (isInventoryOpen) SetInventoryOpen(false);
        if (critCounterGlow) critCounterGlow.SetActive(false);

        combatAudio?.PlayGuardBreak();

        if (animator != null)
        {
            animator.speed = 0.65f;
            int hitBackHash = Animator.StringToHash("Hit_B");
            int hash = animator.HasState(0, hitBackHash) ? hitBackHash : HitFrontHash;
            if (animator.HasState(0, hash))
            {
                animator.Play(hash, 0, 0f);
            }
        }

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.AddImpactShake(0.24f, 0.20f);
            thirdPersonCamera.AddFovPunch(-4.5f, 0.25f);
        }
    }

    private void UpdatePlayerDeathCollapse()
    {
        if (!deathHandled) HandlePlayerDied();

        float udt = Time.unscaledDeltaTime;
        deathElapsed += udt;
        hitFlashController.Update(udt);

        float fallT = Mathf.Clamp01(deathElapsed / 0.48f);
        float ease = 1f - Mathf.Pow(1f - fallT, 3f);
        Quaternion fallenRot = Quaternion.Euler(-84f, deathStartRot.eulerAngles.y, 0f);
        transform.rotation = Quaternion.Slerp(deathStartRot, fallenRot, ease);

        if (animator != null && deathElapsed > 0.42f)
        {
            animator.speed = Mathf.MoveTowards(animator.speed, 0f, udt * 4f);
        }
    }

    public void ResetBonfirePosture()
    {
        playerStructure = 0f;
        timeSinceStructureDamaged = 99f;
        structureRecoveryFreezeTimer = 0f;
        guardBreakStunTimer = 0f;
    }

    public void WarpToBonfire(Vector3 worldPos, Quaternion rot)
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        if (characterController != null) characterController.enabled = false;
        transform.SetPositionAndRotation(worldPos, rot);
        if (characterController != null) characterController.enabled = true;
        Physics.SyncTransforms();

        lastYaw = rot.eulerAngles.y;
        moveInput = Vector2.zero;
        planarVelocity = Vector3.zero;
        externalKnockback = Vector3.zero;
        verticalVelocity = 0f;
    }

    public void ResetBonfireState(Vector3 worldPos, Quaternion rot)
    {
        ResetBonfirePosture();
        deathHandled = false;
        deathElapsed = 0f;

        isSprinting = isGuarding = isAttacking = isDodging = isAvoiding = isJumping = isAirAnimPlaying = false;
        ResetSkillCastState();
        hasBufferedAttack = testGuardHeld = wasGuardingLastFrame = false;
        currentAvoidDirection = AvoidDirection.None;
        parryWindowTimer = guardBufferTimer = hitstopTimer = hitReactionTimer = invulnerableTimer = ironSkinTimer = hyperArmorTimer = 0f;
        jumpBufferTimer = jumpLandTimer = fallAirTime = 0f;
        wasGroundedLastFrame = true;
        attackTimer = comboResetTimer = avoidCounterTimer = 0f;
        pendingAttackBufferTimer = 0f;
        comboStep = 0;
        activeResolvedAttack = default;
        timeSinceLastAttackEnded = 99f;
        sifuComboResolver.ResetChainMemory();
        usingLockOnBlendState = false;
        usingGuardIdleState = false;
        lockedTarget = null;
        targetEnemy = null;
        if (critCounterGlow) critCounterGlow.SetActive(false);
        actionVfx?.UpdateIronSkinVisual(false, 0f);
        hitFlashController.Update(99f);

        WarpToBonfire(worldPos, rot);

        if (animator != null)
        {
            animator.speed = 1f;
            if (animator.HasState(0, LocomotionStateHash))
            {
                animator.CrossFadeInFixedTime(LocomotionStateHash, 0.06f, 0);
            }
        }

        enabled = true;
        if (playerInput != null) playerInput.ActivateInput();
    }

    private static bool DoesAvoidMatchAttackHeight(AvoidDirection dir, AttackHeight height)
    {
        if (height == AttackHeight.Low)
        {
            return dir == AvoidDirection.Hop;
        }

        return dir == AvoidDirection.Left ||
               dir == AvoidDirection.Right ||
               dir == AvoidDirection.Down;
    }

    private void PlayGuardImpactFeedback(Transform attacker)
    {
        if (attacker != null)
        {
            Vector3 toAttacker = attacker.position - transform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toAttacker);
            }
        }

        usingGuardIdleState = false;
        if (animator != null && animator.HasState(0, GuardHitHash))
        {
            int upperLayer = animator.GetLayerIndex("UpperBody");
            if (upperLayer >= 0) animator.SetLayerWeight(upperLayer, 0f);
            animator.speed = 1.0f;
            animator.Play(GuardHitHash, 0, 0f);
        }
    }

    private void TriggerDefenseBanner(string label)
    {
        lastDefenseEvent = label;
        defenseEventTimer = 0.9f;
    }

    #endregion

    #region Input Handlers & Scriptable Test Hooks

    public void OnMove(InputValue value)
    {
        if (IsGrabbed) return;
        if (moveAction == null && !isInventoryOpen) moveInput = value.Get<Vector2>();
    }

    public void OnSprint(InputValue value)
    {
        // Sprint & Dodge share configurable logic inside PollSprintAndDodgeInputs
    }

    public void OnAttack(InputValue value)
    {
        if (attackAction == null && !isInventoryOpen && !PauseMenuController.IsPaused && !MasterNpcDialogueUI.IsOpen && !AccessoryUpgradeUI.IsOpen && !WaystoneTeleportUI.IsOpen
            && !KeybindRebindService.Listening && KeybindRebindService.EndFrame != Time.frameCount && value.isPressed)
        {
            HandleAttackRequest(false);
        }
    }

    public bool CanOpenInventory()
    {
        if (BossCinematicDirector.BlocksPause || IsCinematicLocked || IsGrabbed) return false;
        if (PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen || WaystoneTeleportUI.IsOpen) return false;
        if (playerHealth != null && playerHealth.IsDead) return false;
        return true;
    }

    public void ToggleInventory()
    {
        if (!isInventoryOpen && !CanOpenInventory()) return;
        if (!isInventoryOpen)
        {
            InventoryPanelUI.RequestInitialTab(InventoryPanelUI.InventoryTab.Items);
        }
        SetInventoryOpen(!isInventoryOpen);
    }

    public void ToggleQuestJournal()
    {
        if (!isInventoryOpen)
        {
            if (!CanOpenInventory()) return;
            InventoryPanelUI.RequestInitialTab(InventoryPanelUI.InventoryTab.Quests);
            SetInventoryOpen(true);
        }
        else if (InventoryPanelUI.Instance != null && InventoryPanelUI.Instance.ActiveTab != InventoryPanelUI.InventoryTab.Quests)
        {
            InventoryPanelUI.Instance.SelectTab(InventoryPanelUI.InventoryTab.Quests, playAudio: true);
        }
        else
        {
            SetInventoryOpen(false);
        }
    }

    public bool UseItemFromInventory(int slotIndex)
    {
        if (IsInBossArena) return false;
        return UseItem(slotIndex);
    }

    public void SetInventoryOpen(bool open)
    {
        if (open && !CanOpenInventory()) return;

        bool changed = isInventoryOpen != open;
        isInventoryOpen = open;
        if (isInventoryOpen)
        {
            activeInventoryOwner = this;
            if (!hasInventoryTimeScaleLock)
            {
                inventoryPriorTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
                hasInventoryTimeScaleLock = true;
            }
            Time.timeScale = 0f;
            isSprinting = false;
            UpdateGuardInput(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (activeInventoryOwner == this) activeInventoryOwner = null;
            RestoreInventoryTimeScale();
            if (!PauseMenuController.IsPaused && !MasterNpcDialogueUI.IsOpen && !AccessoryUpgradeUI.IsOpen && !MasterSkillLearnUI.IsOpen && !WaystoneTeleportUI.IsOpen &&
                !(playerHealth != null && playerHealth.IsDead))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
        if (changed)
        {
            UIAudioHooks.Play(UISound.PauseOpen);
            OnInventoryStateChanged?.Invoke(this, isInventoryOpen);
        }
    }

    public bool UseSkill(int slotIndex)
    {
        if (skillSlots == null || slotIndex < 0 || slotIndex >= skillSlots.Length) return false;
        if (IsGrabbed || IsCinematicLocked || isInventoryOpen || isDodging || hitReactionTimer > 0f || guardBreakStunTimer > 0f) return false;
        if (string.IsNullOrEmpty(skillSlots[slotIndex].AnimStateName) || string.IsNullOrEmpty(skillSlots[slotIndex].SkillId)) return false;

        if (skillSlots[slotIndex].CooldownRemaining > 0f)
        {
            UIAudioHooks.Play(UISound.Error);
            OnSkillUsedVisual?.Invoke(slotIndex, false);
            return false;
        }

        if (isAvoiding)
        {
            if (avoidCounterTimer <= 0f && avoidTimer < avoidDuration * 0.45f) return false;
            isAvoiding = false;
            currentAvoidDirection = AvoidDirection.None;
        }

        if (isGuarding)
        {
            EndGuard();
        }

        skillSlots[slotIndex].CooldownRemaining = skillSlots[slotIndex].Cooldown;
        string displayKey = GetBindingDisplay(skillSlots[slotIndex].ActionName, $"S{slotIndex + 1}");
        lastSkillUsed = $"[{displayKey}] {skillSlots[slotIndex].DisplayName.ToUpper()}";
        lastSkillBannerTimer = 1.2f;
        OnSkillUsedVisual?.Invoke(slotIndex, true);

        SkillDefinitionSO learnedDef = PlayerSkillService.FindSkill(skillSlots[slotIndex].SkillId);
        ExecuteSkillAttack(skillSlots[slotIndex].AnimStateName, learnedDef);
        return true;
    }

    private void ResetSkillCastState()
    {
        activeSkillStateName = "";
        activeSkillDef = null;
        skillHitsDelivered = 0;
        skillCastCritConsumed = false;
        skillCastWasCritical = false;
        skillCastDamageMultiplier = 1f;
        skillCastTriggeredEmber = false;
        skillCastStructureRestored = false;
    }

    private void ExecuteSkillAttack(string animStateName, SkillDefinitionSO skillDef = null)
    {
        planarVelocity = Vector3.zero;
        ResetSkillCastState();
        activeSkillStateName = animStateName;
        activeSkillDef = skillDef;
        currentAttackIsHeavy = true;
        comboStep = Mathf.Clamp(comboStep + 1, 1, MaxComboSteps > 0 ? MaxComboSteps : 1);

        float speedScale = skillDef != null && skillDef.attackSpeedScale > 0.01f ? skillDef.attackSpeedScale : 1f;
        float effectiveSpeed = GetEffectiveAttackSpeed(isHeavy: true) * speedScale;
        if (animator != null)
        {
            animator.speed = effectiveSpeed;
            if (animator.HasState(0, Animator.StringToHash(animStateName)))
            {
                animator.CrossFadeInFixedTime(animStateName, transitionDuration);
            }
        }

        float searchRange = skillDef != null ? Mathf.Max(attackRange, skillDef.lungeRange) : attackRange;
        targetEnemy = FindBestTarget(searchRange);
        isAttacking = true;
        usingLockOnBlendState = false;
        hasBufferedAttack = false;
        hasDealtDamage = false;
        attackTimer = 0f;
        currentAttackDuration = GetStateDuration(animStateName) / effectiveSpeed;
        currentAttackRootTravel = GetClipRootTravelDistance(animStateName);
        SyncAttackRootMotionState();

        if (skillDef != null)
        {
            if (skillDef.startupInvulnDuration > 0f)
            {
                invulnerableTimer = Mathf.Max(invulnerableTimer, skillDef.startupInvulnDuration);
            }
            if (skillDef.grantsHyperArmor)
            {
                float minArmor = Mathf.Max(1.5f, currentAttackDuration * skillDef.GetLastHitTimingRatio());
                hyperArmorTimer = Mathf.Max(hyperArmorTimer, minArmor);
                hitFlashController.TriggerFlash(new Color(0.95f, 0.72f, 0.25f), 0.45f, pulseHz: 0f, baseBlend: 0.42f, emissionIntensity: 1.4f);
            }
            if (skillDef.structureRestoreOnCast > 0f)
            {
                playerStructure = Mathf.Max(0f, playerStructure - skillDef.structureRestoreOnCast);
            }
            if (skillDef.castSfx != null)
            {
                combatAudio?.PlayCustomClip("SkillCast", skillDef.castSfx, 0.92f, 64, Random.Range(0.96f, 1.04f));
            }
            else
            {
                combatAudio?.PlaySwing(5, true);
            }
            actionVfx?.PlayMasterSkillCastVFX(skillDef.vfxStyle);
        }
        else
        {
            combatAudio?.PlaySwing(5, true);
        }
    }

    public bool UseItem(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= PlayerInventoryService.ConsumableSlotCount) return false;
        if (IsGrabbed || IsCinematicLocked) return false;

        ItemSlot slot = PlayerInventoryService.GetConsumable(slotIndex);
        string keyLabel = GetBindingDisplay(slot.ActionName, (slotIndex + 1).ToString());
        if (!PlayerInventoryService.TryConsumeItem(slotIndex))
        {
            UIAudioHooks.Play(UISound.Error);
            OnItemUsedVisual?.Invoke(slotIndex, false);
            return false;
        }

        lastItemUsed = $"[{keyLabel}] {slot.DisplayName.ToUpper()}";
        lastItemBannerTimer = 1.4f;
        OnItemUsedVisual?.Invoke(slotIndex, true);

        switch (slotIndex)
        {
            case 0: // Herbal Poultice: Restore Structure + Heal HP with jade healing surge VFX (lit by real 3D PointLight)
                playerStructure = Mathf.Max(0f, playerStructure - 35f);
                if (playerHealth != null) playerHealth.Heal(25f);
                ActiveSunburn?.NotifyConsumableUsed(0);
                OnHealedVisual?.Invoke(25f);
                actionVfx?.PlayHerbalPoulticeVFX();
                UIAudioHooks.PlayGameplaySfx("SFX_PotionDrink", 0.88f, 0.96f, 1.04f, UISound.RebindComplete);
                break;

            case 1: // Focus Tea: Reset all skill cooldowns + Qi clarity burst VFX (lit by real 3D PointLight)
                if (skillSlots != null)
                {
                    for (int i = 0; i < skillSlots.Length; i++)
                    {
                        skillSlots[i].CooldownRemaining = 0f;
                    }
                }
                avoidCounterTimer = avoidCounterWindow;
                ActiveSunburn?.NotifyConsumableUsed(1);
                OnSkillsCooldownResetVisual?.Invoke();
                actionVfx?.PlayFocusTeaVFX();
                thirdPersonCamera?.AddFovPunch(-2.4f, 0.22f);
                UIAudioHooks.PlayGameplaySfx("SFX_PotionDrink", 0.86f, 1.03f, 1.09f, UISound.Confirm);
                break;

            case 2: // Iron Skin Tonic: 1.5s Golden Bell (Kim Chung Trao) Fresnel aura (lit by real 3D PointLight)
                ironSkinTimer = Mathf.Max(ironSkinTimer, IronSkinDuration);
                ActiveSunburn?.NotifyConsumableUsed(2);
                actionVfx?.UpdateIronSkinVisual(true, ironSkinTimer);
                thirdPersonCamera?.AddImpactShake(0.04f, 0.07f);
                UIAudioHooks.PlayGameplaySfx("SFX_IronSkin", 0.90f, 0.96f, 1.04f, UISound.Confirm);
                break;

            case 3: // Throwing Kunai: Real sculpted 3D projectile with trail, sparks, impact damage & wall embedding!
                LaunchThrowingKunai();
                break;
        }

        return true;
    }

    private void LaunchThrowingKunai()
    {
        Transform target = IsLockedOn && lockedTarget != null && lockedTarget.gameObject.activeInHierarchy
            ? lockedTarget
            : FindKunaiAimTarget(16.0f);

        Vector3 aimDir;
        Vector3 spawnPos = ResolveRightHandPosition();
        if (target != null)
        {
            Vector3 targetCenter = target.position + Vector3.up * 1.18f;
            var tAnim = target.GetComponentInChildren<Animator>();
            if (tAnim != null && tAnim.isHuman)
            {
                var chest = tAnim.GetBoneTransform(HumanBodyBones.Chest);
                if (chest != null) targetCenter = chest.position;
            }
            aimDir = (targetCenter - spawnPos).normalized;
            Vector3 flatTurn = new Vector3(aimDir.x, 0f, aimDir.z);
            if (flatTurn.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flatTurn.normalized, Vector3.up);
                spawnPos = ResolveRightHandPosition();
                aimDir = (targetCenter - spawnPos).normalized;
            }
        }
        else
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                // Free-aim down camera sightline so player can throw straight at walls/dummies/pillars!
                Vector3 camFwd = cam.transform.forward;
                Vector3 flat = new Vector3(camFwd.x, 0f, camFwd.z);
                if (flat.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    spawnPos = ResolveRightHandPosition();
                }
                Ray ray = new Ray(cam.transform.position, camFwd);
                Vector3 farPoint = cam.transform.position + camFwd * 24f;
                if (Physics.Raycast(ray, out RaycastHit camHit, 24f, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore) &&
                    camHit.distance > 2.2f && !camHit.transform.IsChildOf(transform))
                {
                    farPoint = camHit.point;
                }
                aimDir = (farPoint - spawnPos).normalized;
            }
            else
            {
                aimDir = transform.forward;
            }
        }

        spawnPos += aimDir * 0.28f;

        // Snappy throw flick pose if player isn't mid-combo or defending
        if (animator != null && !isAttacking && !isGuarding && !isDodging && !isAvoiding)
        {
            int throwHash = Animator.StringToHash("Atk_P_1");
            if (animator.HasState(0, throwHash))
            {
                animator.speed = 1.95f;
                animator.CrossFadeInFixedTime(throwHash, 0.04f, 0, 0.10f);
            }
        }

        float kunaiHp = 34f * activeAccessoryMods.DamageMultiplier * (ActiveSunburn != null ? ActiveSunburn.DamageMultiplier : 1f);
        float kunaiPosture = 20f * EffectivePostureBreakMultiplier;
        LastThrownKunai = ThrowingKunaiProjectile.Spawn(
            kunaiProjectilePrefab,
            spawnPos,
            aimDir,
            transform,
            target,
            kunaiHp,
            kunaiPosture,
            activeAccessoryMods.PostureBreakBonusPct,
            HasAvoidCounterWindow,
            hitEffect,
            combatAudio,
            thirdPersonCamera);
        KunaisThrownCount++;

        actionVfx?.PlayKunaiReleaseFX(spawnPos);
        combatAudio?.PlaySwing();
        thirdPersonCamera?.AddImpactShake(0.03f, 0.05f);
    }

    private Vector3 ResolveRightHandPosition()
    {
        if (animator != null && animator.isHuman)
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand != null) return hand.position;
        }
        return transform.position + Vector3.up * 1.32f + transform.right * 0.26f + transform.forward * 0.28f;
    }

    private Transform FindKunaiAimTarget(float maxRange)
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        if (enemies == null || enemies.Length == 0) return null;

        Camera cam = Camera.main;
        Vector3 refForward = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : transform.forward;
        if (refForward.sqrMagnitude < 0.01f) refForward = transform.forward;

        Transform best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject go = enemies[i];
            if (go == null || !go.activeInHierarchy) continue;
            Vector3 flat = go.transform.position - transform.position;
            flat.y = 0f;
            float dist = flat.magnitude;
            if (dist < 0.4f || dist > maxRange) continue;

            float dot = Vector3.Dot(flat / dist, refForward);
            // Require enemy reasonably in front of camera view (within ~58 deg cone), or very close (<5m)
            if (dot < 0.52f && dist > 5.0f) continue;

            float score = dist * (1.45f - dot * 0.65f);
            if (score < bestScore)
            {
                bestScore = score;
                best = go.transform;
            }
        }
        return best;
    }

    public void RestockItems()
    {
        PlayerInventoryService.RestockConsumables();
    }

    private Transform FindNearestEnemyWithinRange(float maxRange)
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        if (enemies == null) return null;
        Transform best = null;
        float bestDist = maxRange;
        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject go = enemies[i];
            if (go == null || !go.activeInHierarchy) continue;
            Vector3 flat = go.transform.position - transform.position;
            flat.y = 0f;
            float d = flat.magnitude;
            if (d <= bestDist)
            {
                bestDist = d;
                best = go.transform;
            }
        }
        return best;
    }

    public void SimulateCtrlTapToggle()
    {
        ctrlSprintToggled = !ctrlSprintToggled;
        ctrlToggleHasMoved = moveInput.sqrMagnitude >= 0.01f;
        ctrlIdleStopTimer = 0f;
        isSprinting = ctrlSprintToggled;
    }

    public void SetTestInputs(Vector2 move, bool sprint, bool guard)
    {
        if (IsGrabbed) return;
        useTestInputOverride = true;
        moveInput = move;
        isSprinting = sprint;
        testGuardHeld = guard;

        UpdateGuardInput(guard);
    }

    public void ClearTestInputOverride()
    {
        useTestInputOverride = false;
        testGuardHeld = false;
    }

    public void TriggerLightAttack() => HandleAttackRequest(false);
    public void TriggerHeavyAttack() => HandleAttackRequest(true);
    public void TriggerDodge() => TryStartDodge();
    public void TriggerJump() => QueueJump();
    public void TriggerAvoid(AvoidDirection direction) => TryStartAvoid(direction);

    private void HandleAttackRequest(bool isHeavy)
    {
        if (IsGrabbed || IsCinematicLocked) return;

        // Only treat the player as airborne if genuinely jumping or falling off a ledge,
        // NOT brief grounded flickers when running down terrain slopes/stairs with WASD.
        if (isJumping || fallAirTime > 0.32f)
        {
            pendingAttackBufferTimer = AttackInputBufferDuration;
            pendingAttackBufferIsHeavy = isHeavy;
            return;
        }

        if (isDodging || hitReactionTimer > 0f || guardBreakStunTimer > 0f)
        {
            pendingAttackBufferTimer = AttackInputBufferDuration;
            pendingAttackBufferIsHeavy = isHeavy;
            return;
        }

        if (isAvoiding)
        {
            // Sifu signature cancel: strike immediately during an Avoid Counter window or late weave!
            if (avoidCounterTimer <= 0f && avoidTimer < avoidDuration * 0.35f)
            {
                pendingAttackBufferTimer = AttackInputBufferDuration;
                pendingAttackBufferIsHeavy = isHeavy;
                return;
            }
            isAvoiding = false;
            currentAvoidDirection = AvoidDirection.None;
        }

        if (isGuarding)
        {
            EndGuard();
        }

        if (isAttacking)
        {
            // Buffer immediately at any point during an attack so rapid WASD+LMB never drops clicks
            hasBufferedAttack = true;
            bufferedAttackIsHeavy = isHeavy;
            return;
        }

        pendingAttackBufferTimer = 0f;
        ExecuteNextComboStep(isHeavy);
    }

    private void TryStartDodge()
    {
        if (IsGrabbed || IsCinematicLocked || IsAirborne) return;
        if (isDodging || dodgeCooldownTimer > 0f || hitReactionTimer > 0f || guardBreakStunTimer > 0f) return;

        isAttacking = false;
        hasBufferedAttack = false;
        isAvoiding = false;
        currentAvoidDirection = AvoidDirection.None;
        isGuarding = false;
        usingGuardIdleState = false;
        parryWindowTimer = 0f;
        hitstopTimer = 0f;
        comboResetTimer = comboWindowTime;

        Vector3 inputDir = GetCameraRelativeInputDirection();
        bool hasInput = inputDir.sqrMagnitude > 0.01f;

        int targetAnimHash;
        string targetAnimName;
        if (IsLockedOn)
        {
            FaceTransformPlanar(lockedTarget, 3600f);
            dodgeDirection = hasInput ? inputDir : -transform.forward;

            if (!hasInput)
            {
                targetAnimHash = QuickstepBackwardHash;
                targetAnimName = "Quickstep_B";
            }
            else
            {
                float dotForward = Vector3.Dot(dodgeDirection, transform.forward);
                float dotRight = Vector3.Dot(dodgeDirection, transform.right);
                if (dotForward > 0.55f)
                {
                    targetAnimHash = QuickstepForwardHash;
                    targetAnimName = "Quickstep_F";
                }
                else if (dotForward < -0.55f)
                {
                    targetAnimHash = QuickstepBackwardHash;
                    targetAnimName = "Quickstep_B";
                }
                else if (dotRight >= 0f)
                {
                    targetAnimHash = QuickstepRightHash;
                    targetAnimName = "Quickstep_R";
                }
                else
                {
                    targetAnimHash = QuickstepLeftHash;
                    targetAnimName = "Quickstep_L";
                }
            }
        }
        else
        {
            if (hasInput)
            {
                dodgeDirection = inputDir;
                transform.rotation = Quaternion.LookRotation(dodgeDirection);
                targetAnimHash = QuickstepForwardHash;
                targetAnimName = "Quickstep_F";
            }
            else
            {
                dodgeDirection = -transform.forward;
                targetAnimHash = QuickstepBackwardHash;
                targetAnimName = "Quickstep_B";
            }
        }

        isDodging = true;
        combatAudio?.PlayDodge(false);
        actionVfx?.PlayDodgeVFX(dodgeDirection);
        usingLockOnBlendState = false;
        dodgeTimer = 0f;
        invulnerableTimer = dodgeInvulnDuration;

        if (animator != null)
        {
            float clipLen = GetRawClipLength(targetAnimName, 0.45f);
            animator.speed = Mathf.Clamp((clipLen * 0.88f) / Mathf.Max(0.12f, dodgeDuration), 1.15f, 2.85f);
            if (animator.HasState(0, targetAnimHash))
            {
                animator.CrossFadeInFixedTime(targetAnimHash, 0.035f);
            }
            else if (animator.HasState(0, LocomotionStateHash))
            {
                animator.CrossFadeInFixedTime(LocomotionStateHash, 0.04f);
            }
        }
    }

    private void TryStartAvoid(AvoidDirection direction)
    {
        if (IsGrabbed || IsCinematicLocked || IsAirborne) return;
        bool canChainAvoid = isAvoiding && avoidCounterTimer > 0f && avoidTimer >= 0.12f;
        if (direction == AvoidDirection.None || isDodging || (isAvoiding && !canChainAvoid) || (!canChainAvoid && avoidCooldownTimer > 0f) || hitReactionTimer > 0f || guardBreakStunTimer > 0f)
        {
            return;
        }

        if (isAttacking && attackTimer < currentAttackDuration * 0.45f) return;

        isAttacking = false;
        hasBufferedAttack = false;
        isGuarding = false;
        usingGuardIdleState = false;
        parryWindowTimer = 0f;
        hitstopTimer = 0f;
        comboResetTimer = comboWindowTime;

        isAvoiding = true;
        combatAudio?.PlayDodge(true);
        actionVfx?.PlayAvoidSlipVFX(direction);
        usingLockOnBlendState = false;
        avoidTimer = 0f;
        currentAvoidDirection = direction;
        lastAvoidDirectionUsed = direction;

        Transform focus = IsLockedOn ? lockedTarget : (targetEnemy != null ? targetEnemy : FindBestTarget());
        if (focus != null)
        {
            targetEnemy = focus;
            FaceTransformPlanar(focus, 3600f);
        }

        int targetAnimHash;
        string targetAnimName;
        switch (direction)
        {
            case AvoidDirection.Left:
                targetAnimHash = AvoidLeftHash;
                targetAnimName = "Avoid_Left";
                break;
            case AvoidDirection.Right:
                targetAnimHash = AvoidRightHash;
                targetAnimName = "Avoid_Right";
                break;
            case AvoidDirection.Hop:
                targetAnimHash = AvoidHopHash;
                targetAnimName = "Avoid_Hop";
                break;
            default:
                targetAnimHash = AvoidDuckHash;
                targetAnimName = "Avoid_Duck";
                break;
        }

        if (animator != null)
        {
            float clipLen = GetRawClipLength(targetAnimName, 0.36f);
            animator.speed = Mathf.Clamp((clipLen * 0.92f) / Mathf.Max(0.15f, avoidDuration), 0.95f, 4.0f);
            if (animator.HasState(0, targetAnimHash))
            {
                animator.CrossFadeInFixedTime(targetAnimHash, 0.035f);
            }
        }
    }

    private void ExecuteNextComboStep(bool isHeavy, bool fromBuffer = false)
    {
        bool wasSprintingNow = isSprinting && moveInput.sqrMagnitude >= 0.01f;
        planarVelocity = Vector3.zero;
        ResetSkillCastState();
        string[] activeList = isHeavy ? heavyComboStateNames : comboStateNames;
        if (activeList == null || activeList.Length == 0) return;

        int previousLightStep = (!currentAttackIsHeavy && comboStep > 0) ? comboStep : 0;
        if (currentAttackIsHeavy != isHeavy)
        {
            // Smoothly mix from Light -> Heavy or Heavy -> Light mid-chain!
            comboStep = 1;
            currentAttackIsHeavy = isHeavy;
        }
        else
        {
            comboStep++;
            if (comboStep > activeList.Length)
            {
                comboStep = 1;
            }
        }

        targetEnemy = FindBestTarget();

        // When attacking without a nearby soft-lock target, snap-face held WASD direction immediately!
        if (targetEnemy == null)
        {
            Vector3 desiredDir = GetCameraRelativeInputDirection();
            if (desiredDir.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.LookRotation(desiredDir.normalized);
            }
        }

        string targetState;
        string clipLookupName;
        float stateSpeed = 1f;
        bool heavyVisual = currentAttackIsHeavy;
        bool? vfxMirrorOverride = null;

        if (useDynamicSifuCombos)
        {
            float targetDist = -1f;
            bool holdingBack = false;
            if (targetEnemy != null)
            {
                Vector3 toTarget = targetEnemy.position - transform.position;
                toTarget.y = 0f;
                targetDist = toTarget.magnitude;
                Vector3 inputDir = GetCameraRelativeInputDirection();
                if (targetDist > 0.05f && inputDir.sqrMagnitude > 0.25f)
                {
                    holdingBack = Vector3.Dot(inputDir.normalized, toTarget / targetDist) < -0.55f;
                }
            }

            bool isDelayBeat = !fromBuffer && comboStep > 1 && !currentAttackIsHeavy
                && timeSinceLastAttackEnded >= delayComboMinPause
                && timeSinceLastAttackEnded <= delayComboMaxPause;

            var ctx = new SifuAttackRequestContext
            {
                Step = comboStep,
                PreviousLightStep = currentAttackIsHeavy ? previousLightStep : 0,
                IsHeavy = currentAttackIsHeavy,
                WasSprinting = wasSprintingNow,
                IsCounterWindow = HasAvoidCounterWindow || HasCritCounterBuff || HasEmberParryCounterBuff,
                HoldingBackFromTarget = holdingBack,
                IsDelayBeat = isDelayBeat,
                TargetDistance = targetDist,
                HasTarget = targetEnemy != null
            };

            activeResolvedAttack = sifuComboResolver.Resolve(
                ctx,
                stateName => animator == null || animator.HasState(0, Animator.StringToHash(stateName))
            );
            targetState = activeResolvedAttack.Move.StateName;
            clipLookupName = activeResolvedAttack.Move.ClipName;
            stateSpeed = activeResolvedAttack.Move.StateSpeed;
            heavyVisual = currentAttackIsHeavy || activeResolvedAttack.TreatAsHeavyImpact;
            vfxMirrorOverride = activeResolvedAttack.Move.Side == CombatLimbSide.Right;
        }
        else
        {
            activeResolvedAttack = default;
            targetState = activeList[comboStep - 1];
            clipLookupName = targetState;
        }

        float effectiveSpeed = GetEffectiveAttackSpeed(currentAttackIsHeavy);
        float combatCrossfade = Mathf.Min(transitionDuration, fromBuffer ? 0.035f : 0.042f);
        if (animator != null)
        {
            animator.speed = effectiveSpeed * 1.20f;
            if (animator.HasState(0, Animator.StringToHash(targetState)))
            {
                animator.CrossFadeInFixedTime(targetState, combatCrossfade);
            }
        }

        isAttacking = true;
        usingLockOnBlendState = false;
        hasBufferedAttack = false;
        hasDealtDamage = false;
        attackTimer = 0f;
        timeSinceLastAttackEnded = 0f;

        currentAttackDuration = GetStateDuration(clipLookupName, stateSpeed) / effectiveSpeed;
        currentAttackRootTravel = GetClipRootTravelDistance(clipLookupName);
        SyncAttackRootMotionState();
        combatAudio?.PlaySwing(comboStep, heavyVisual);
    }

    private void GrantCritCounter()
    {
        critCounterTimer = CritCounterDuration;
        if (!critCounterGlow && animator && animator.isHuman)
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand)
            {
                critCounterGlow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                critCounterGlow.name = "Critical counter hand ember";
                var collider = critCounterGlow.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                critCounterGlow.transform.SetParent(hand, false);
                critCounterGlow.transform.localPosition = new Vector3(0, .04f, 0);
                var scale = hand.lossyScale;
                critCounterGlow.transform.localScale = new Vector3(.065f / Mathf.Max(.0001f, Mathf.Abs(scale.x)),
                    .065f / Mathf.Max(.0001f, Mathf.Abs(scale.y)), .065f / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
                critCounterGlowMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var gold = new Color(229f / 255, 169f / 255, 60f / 255);
                critCounterGlowMaterial.color = gold;
                critCounterGlowMaterial.EnableKeyword("_EMISSION");
                critCounterGlowMaterial.SetColor("_EmissionColor", gold * 3);
                var renderer = critCounterGlow.GetComponent<Renderer>();
                renderer.sharedMaterial = critCounterGlowMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
        if (critCounterGlow) critCounterGlow.SetActive(true);
    }

    public bool ConsumeCritCounter()
    {
        if (!HasCritCounterBuff) return false;
        critCounterTimer = 0;
        if (critCounterGlow) critCounterGlow.SetActive(false);
        return true;
    }

    private void ShowCritCounterImpact(Vector3 position, Vector3 direction)
    {
        if (parryEffect)
        {
            var burst = Instantiate(parryEffect, position, Quaternion.LookRotation(direction));
            burst.transform.localScale *= .85f;
            Destroy(burst, 1.2f);
        }
        thirdPersonCamera?.AddFovPunch(-4, .16f);
        TriggerDefenseBanner(LocalizationService.Get("critCounter"));
        CritCounterLanded?.Invoke();
    }

    private void OnDestroy()
    {
        SetGrabbedState(false);
        RestoreInventoryTimeScale();
        if (critCounterGlowMaterial) Destroy(critCounterGlowMaterial);
    }

    private void CheckAndApplyHit()
    {
        hasDealtDamage = true;

        if (activeSkillDef != null)
        {
            ApplyMasterSkillHit(activeSkillDef);
            return;
        }

        if (targetEnemy != null)
        {
            Vector3 toTarget = targetEnemy.position - transform.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;
            float maxReach = GetCurrentStopDistance() + 0.70f;

            if (distToTarget <= maxReach)
            {
                IDamageable damageable = targetEnemy.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    bool isFinisher = comboStep == MaxComboSteps;
                    bool hasDynamicMove = activeResolvedAttack.Move.IsValid;
                    bool heavyImpact = currentAttackIsHeavy || (hasDynamicMove && activeResolvedAttack.TreatAsHeavyImpact);
                    float moveDmgScale = hasDynamicMove ? activeResolvedAttack.Move.DamageScale : 1f;
                    float movePostureScale = hasDynamicMove ? activeResolvedAttack.Move.PostureScale : 1f;
                    float moveKbScale = hasDynamicMove ? activeResolvedAttack.Move.KnockbackScale : 1f;

                    float knockbackForce = (currentAttackIsHeavy
                        ? (isFinisher ? 16.0f : 11.0f)
                        : (isFinisher ? 14.0f : 7.0f)) * moveKbScale;

                    Vector3 hitDir = distToTarget > 0.001f ? toTarget / distToTarget : transform.forward;
                    if (damageable is LavaBossController lava && !lava.CanReceiveCombatHit) return;
                    bool critical = ConsumeCritCounter();
                    float dmgMul = ComputeAttackDamageMultiplier(isFinisher, currentAttackIsHeavy, critical, out bool triggeredEmberCounter) * moveDmgScale;

                    if (damageable is IBossDamageable boss)
                    {
                        float hp = (currentAttackIsHeavy ? (isFinisher ? 68 : 46) : (isFinisher ? 52 : 28)) * dmgMul;
                        float posture = (currentAttackIsHeavy ? (isFinisher ? 26 : 18) : (isFinisher ? 18 : 10)) * movePostureScale * EffectivePostureBreakMultiplier;
                        boss.TakeCombatHit(hitDir, knockbackForce, hp, posture, heavyImpact, HasAvoidCounterWindow, critical);
                    }
                    else if (damageable is SparringEnemy sparring)
                    {
                        sparring.TakeHit(hitDir, knockbackForce, false);
                        float extraPosture = knockbackForce * 2.2f * (EffectivePostureBreakMultiplier * movePostureScale - 1f);
                        if (extraPosture > 0.01f) sparring.ApplyBonusStructureDamage(extraPosture, hitDir);
                    }
                    else damageable.TakeHit(hitDir, knockbackForce);

                    if (isFinisher && activeAccessoryMods.JadeTier2FinisherStructure)
                    {
                        playerStructure = Mathf.Max(0f, playerStructure - 14f);
                    }

                    if (triggeredEmberCounter)
                    {
                        SpawnContactEffect(hitEffect ? hitEffect : parryEffect, -hitDir);
                        actionVfx?.UpdateEmberFistVisual(false);
                        thirdPersonCamera?.AddImpactShake(0.14f, 0.11f);
                    }
                    else if (LastHitWasAccessoryCrit && !critical)
                    {
                        SpawnContactEffect(parryEffect ? parryEffect : hitEffect, -hitDir);
                    }

                    if (!currentAttackIsHeavy && comboStep == 5 && activeAccessoryMods.ThunderTier2FifthHitShock)
                    {
                        TriggerThunderShockwave(targetEnemy.position, targetEnemy, hitDir);
                    }

                    if (thirdPersonCamera != null)
                    {
                        float shake = critical ? 0.20f : (heavyImpact || isFinisher ? 0.16f : 0.085f);
                        float shakeDur = heavyImpact || isFinisher ? 0.12f : 0.085f;
                        thirdPersonCamera.AddImpactShake(shake, shakeDur);
                        if (!critical)
                        {
                            thirdPersonCamera.AddFovPunch(heavyImpact || isFinisher ? -2.6f : -1.25f, heavyImpact || isFinisher ? 0.12f : 0.085f);
                        }
                    }

                    Vector3 contactPos = ResolveTargetHitPosition(targetEnemy, hitDir);
                    actionVfx?.PlayMeleeHitVFX(contactPos, hitDir, heavyImpact, isFinisher, critical);

                    bool isPushStrike = knockbackForce >= 11.5f
                        || isFinisher
                        || (hasDynamicMove && activeResolvedAttack.ContextTag == SifuAttackContextTag.BackPush);
                    if (isPushStrike)
                    {
                        SifuCombatVFX.PlayPushBackVFX(contactPos, targetEnemy.position, hitDir);
                    }
                    if (critical)
                    {
                        SifuCombatVFX.PlayDizzyImpact(targetEnemy);
                    }

                    if (critical)
                    {
                        combatAudio?.PlayCritCounter();
                        ShowCritCounterImpact(contactPos, hitDir);
                    }
                    else if (heavyImpact) combatAudio?.PlayHeavyHit();
                    else combatAudio?.PlayLightHit();

                    float hitstop = critical
                        ? 0.105f
                        : (heavyImpact || isFinisher ? Mathf.Max(hitstopDuration * 1.38f, 0.085f) : Mathf.Max(hitstopDuration * 0.90f, 0.052f));
                    if (hitstop > 0f)
                    {
                        hitstopTimer = hitstop;
                        if (animator != null) animator.speed = 0.02f;
                        if (targetEnemy.TryGetComponent(out DesertEnemyController desertTarget))
                        {
                            desertTarget.ApplyImpactFreeze(hitstop);
                        }
                        else if (targetEnemy.TryGetComponent(out SparringEnemy sparringTarget))
                        {
                            sparringTarget.ApplyImpactFreeze(hitstop);
                        }
                    }
                }
            }
        }

        // Also shatter nearby breakable environmental props (WaterJarInteractable, CanopyRopeAnchor) in melee reach!
        float propReach = GetCurrentStopDistance() + 1.15f;
        float propForce = currentAttackIsHeavy ? 11.0f : 7.0f;
        int brokenProps = BreakNearbyEnvironmentalInteractables(transform.position + Vector3.up * 0.65f, transform.forward, propReach, minForwardDot: 0.05f, propForce);
        if (brokenProps > 0 && targetEnemy == null)
        {
            thirdPersonCamera?.AddImpactShake(0.08f, 0.08f);
        }
    }

    private readonly Collider[] breakablePropOverlapBuffer = new Collider[24];

    /// <summary>
    /// Breaks nearby WaterJarInteractable / CanopyRopeAnchor props inside melee or skill sweep arc.
    /// Zero-GC using pre-allocated OverlapSphereNonAlloc buffer.
    /// </summary>
    public int BreakNearbyEnvironmentalInteractables(Vector3 origin, Vector3 forward, float reach, float minForwardDot, float knockbackForce)
    {
        int count = Physics.OverlapSphereNonAlloc(origin, Mathf.Max(1.2f, reach), breakablePropOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        if (count <= 0) return 0;

        Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
        if (flatFwd.sqrMagnitude > 0.0001f) flatFwd.Normalize();
        else flatFwd = transform.forward;

        int broken = 0;
        for (int i = 0; i < count; i++)
        {
            Collider col = breakablePropOverlapBuffer[i];
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;

            var jar = col.GetComponentInParent<WaterJarInteractable>();
            if (jar != null && !jar.IsBroken)
            {
                Vector3 toProp = jar.transform.position - transform.position;
                toProp.y = 0f;
                float dist = toProp.magnitude;
                if (dist <= reach + 0.55f)
                {
                    Vector3 dir = dist > 0.01f ? toProp / dist : flatFwd;
                    if (dist <= 1.25f || Vector3.Dot(flatFwd, dir) >= minForwardDot)
                    {
                        jar.TakeHit(dir, knockbackForce);
                        broken++;
                    }
                }
                continue;
            }

            var anchor = col.GetComponentInParent<CanopyRopeAnchor>();
            if (anchor != null && !anchor.IsReleased)
            {
                Vector3 toAnchor = anchor.transform.position - transform.position;
                toAnchor.y = 0f;
                float dist = toAnchor.magnitude;
                if (dist <= reach + 0.75f)
                {
                    Vector3 dir = dist > 0.01f ? toAnchor / dist : flatFwd;
                    if (dist <= 1.4f || Vector3.Dot(flatFwd, dir) >= minForwardDot)
                    {
                        anchor.TakeHit(dir, knockbackForce);
                        broken++;
                    }
                }
            }
        }
        return broken;
    }

    private float ComputeAttackDamageMultiplier(bool isFinisher, bool isHeavy, bool isCrit, out bool triggeredEmberCounter)
    {
        LastHitWasAccessoryCrit = false;
        LastShockwaveHits = 0;
        triggeredEmberCounter = false;

        float dmgMul = activeAccessoryMods.DamageMultiplier;
        if (ActiveSunburn != null)
        {
            dmgMul *= ActiveSunburn.DamageMultiplier;
        }
        if (activeAccessoryMods.JadeTier1NormalFinisherDmg)
        {
            if (isFinisher) dmgMul *= 1.20f;
            else if (!isHeavy) dmgMul *= 1.12f;
        }
        if (HasAvoidCounterWindow)
        {
            dmgMul *= activeAccessoryMods.AvoidCounterDamageMultiplier;
        }
        if (activeAccessoryMods.EmberTier2FireCounter && emberParryCounterTimer > 0f)
        {
            emberParryCounterTimer = 0f;
            dmgMul *= 1.30f;
            triggeredEmberCounter = true;
        }
        if (activeAccessoryMods.CritChancePct > 0f)
        {
            float roll = CritRollOverrideForTests >= 0f ? CritRollOverrideForTests : UnityEngine.Random.value;
            if (roll * 100f < activeAccessoryMods.CritChancePct)
            {
                dmgMul *= 1.35f;
                LastHitWasAccessoryCrit = true;
            }
        }
        return dmgMul;
    }

    private void ApplyMasterSkillHit(SkillDefinitionSO skill, int hitIndex = 0, int totalHits = 1)
    {
        bool isFinalHit = hitIndex >= totalHits - 1;
        float share = skill.GetHitDamageShare(hitIndex);

        if (!skillCastCritConsumed)
        {
            bool hadAvoidOrCritWindow = HasAvoidCounterWindow || HasCritCounterBuff;
            skillCastWasCritical = ConsumeCritCounter();
            skillCastDamageMultiplier = ComputeAttackDamageMultiplier(isFinisher: true, isHeavy: true, isCrit: skillCastWasCritical, out skillCastTriggeredEmber);
            if (hadAvoidOrCritWindow && skill.avoidCounterBonusPct > 0f)
            {
                skillCastDamageMultiplier *= 1f + skill.avoidCounterBonusPct * 0.01f;
            }
            skillCastCritConsumed = true;
        }

        bool critical = skillCastWasCritical;
        bool triggeredEmberCounter = skillCastTriggeredEmber;
        float hp = skill.hpDamage * share * skillCastDamageMultiplier;
        float posture = skill.postureDamage * share * EffectivePostureBreakMultiplier;
        float effectiveKnockback = (totalHits > 1 && !isFinalHit)
            ? Mathf.Max(2.0f, skill.knockbackForce * skill.multiHitNonFinalKnockbackScale)
            : skill.knockbackForce;

        int hitsLanded = 0;
        Vector3 primaryContact = transform.position + transform.forward * 1.15f + Vector3.up * 1.1f;
        Vector3 primaryDir = transform.forward;

        if (skill.aoeRadius > 0.05f)
        {
            Vector3 center = skill.vfxStyle == SkillVfxStyle.SuperBlast
                ? transform.position + transform.forward * 1.0f
                : transform.position;
            GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
            for (int i = 0; i < enemies.Length; i++)
            {
                GameObject go = enemies[i];
                if (!go || !go.activeInHierarchy) continue;
                Vector3 flat = go.transform.position - center;
                flat.y = 0f;
                if (flat.magnitude > skill.aoeRadius) continue;

                Vector3 hitDir = flat.sqrMagnitude > 0.001f ? flat.normalized : transform.forward;
                if (DispatchSkillDamageToTarget(go.transform, hitDir, skill, hp, posture, effectiveKnockback, critical))
                {
                    if (hitsLanded == 0)
                    {
                        primaryContact = ResolveTargetHitPosition(go.transform, hitDir);
                        primaryDir = hitDir;
                    }
                    hitsLanded++;
                }
            }
        }
        else if (targetEnemy != null)
        {
            Vector3 toTarget = targetEnemy.position - transform.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;
            float maxReach = Mathf.Max(GetCurrentStopDistance() + 0.95f, skill.stopDistance + 0.95f);
            if (distToTarget <= maxReach)
            {
                Vector3 hitDir = distToTarget > 0.001f ? toTarget / distToTarget : transform.forward;
                if (DispatchSkillDamageToTarget(targetEnemy, hitDir, skill, hp, posture, effectiveKnockback, critical))
                {
                    primaryContact = ResolveTargetHitPosition(targetEnemy, hitDir);
                    primaryDir = hitDir;
                    hitsLanded++;
                }
            }
        }

        // Also shatter nearby WaterJarInteractable / CanopyRopeAnchor props caught in martial art skills!
        float skillPropReach = skill.aoeRadius > 0.05f ? skill.aoeRadius : Mathf.Max(GetCurrentStopDistance() + 1.25f, skill.stopDistance + 1.25f);
        float skillMinDot = skill.aoeRadius > 0.05f ? -1.0f : 0.0f;
        int skillBrokenProps = BreakNearbyEnvironmentalInteractables(transform.position + Vector3.up * 0.65f, transform.forward, skillPropReach, skillMinDot, effectiveKnockback);
        if (skillBrokenProps > 0 && hitsLanded == 0)
        {
            thirdPersonCamera?.AddImpactShake(0.11f, 0.10f);
        }

        if (hitsLanded > 0)
        {
            if (!skillCastStructureRestored && skill.structureRestoreOnHit > 0f)
            {
                skillCastStructureRestored = true;
                playerStructure = Mathf.Max(0f, playerStructure - skill.structureRestoreOnHit);
            }
            if (isFinalHit && triggeredEmberCounter)
            {
                actionVfx?.UpdateEmberFistVisual(false);
            }

            float pitch = Mathf.Clamp(0.94f + hitIndex * 0.06f, 0.85f, 1.25f);
            if (isFinalHit && critical)
            {
                combatAudio?.PlayCritCounter();
                ShowCritCounterImpact(primaryContact, primaryDir);
            }
            else if (skill.impactSfx != null)
            {
                float vol = (totalHits > 1 && !isFinalHit) ? 0.80f : 0.98f;
                combatAudio?.PlayCustomClip("SkillImpact", skill.impactSfx, vol, 44, pitch);
            }
            else
            {
                combatAudio?.PlayHeavyHit();
            }

            float hitstop = (totalHits > 1 && !isFinalHit)
                ? 0.022f
                : (critical ? 0.075f : hitstopDuration * 1.35f);
            if (hitstop > 0f)
            {
                hitstopTimer = hitstop;
                if (animator != null) animator.speed = 0.05f;
            }
        }
        else if (skill.aoeRadius > 0.05f && skill.impactSfx != null)
        {
            float pitch = Mathf.Clamp(0.92f + hitIndex * 0.05f, 0.85f, 1.20f);
            combatAudio?.PlayCustomClip("SkillImpact", skill.impactSfx, isFinalHit ? 0.72f : 0.50f, 58, pitch);
        }

        if (hitsLanded > 0 || skill.aoeRadius > 0.05f)
        {
            actionVfx?.PlayMasterSkillImpactVFX(skill.vfxStyle, primaryContact, primaryDir, skill.aoeRadius, skill.customImpactPrefab);
            if (thirdPersonCamera != null)
            {
                float shake = (totalHits > 1 && !isFinalHit)
                    ? 0.065f
                    : (skill.vfxStyle == SkillVfxStyle.SuperBlast ? 0.24f : 0.16f);
                thirdPersonCamera.AddImpactShake(shake, (totalHits > 1 && !isFinalHit) ? 0.09f : 0.14f);
                if (isFinalHit && skill.vfxStyle == SkillVfxStyle.SuperBlast) thirdPersonCamera.AddFovPunch(-3.5f, 0.22f);
            }
        }
    }

    private bool DispatchSkillDamageToTarget(Transform target, Vector3 hitDir, SkillDefinitionSO skill, float hp, float posture, float knockbackForce, bool critical)
    {
        IDamageable damageable = target.GetComponent<IDamageable>();
        if (damageable == null) return false;
        if (damageable is LavaBossController lava && !lava.CanReceiveCombatHit) return false;

        if (damageable is IBossDamageable boss)
        {
            boss.TakeCombatHit(hitDir, knockbackForce, hp, posture, true, HasAvoidCounterWindow, critical);
        }
        else if (damageable is SparringEnemy sparring)
        {
            sparring.TakeHit(hitDir, knockbackForce, false);
            float basePostureFromHit = knockbackForce * 2.2f;
            float extraPosture = Mathf.Max(0f, posture - basePostureFromHit);
            if (extraPosture > 0.01f)
            {
                sparring.ApplyBonusStructureDamage(extraPosture, hitDir);
            }
        }
        else
        {
            damageable.TakeHit(hitDir, knockbackForce);
        }

        if (skill.tempoSlowDuration > 0f && target.TryGetComponent(out IAccessoryStatusTarget statusTarget))
        {
            statusTarget.ApplyTempoSlow(skill.tempoSlowMultiplier, skill.tempoSlowDuration);
        }
        return true;
    }

    private void TriggerThunderShockwave(Vector3 center, Transform primaryTarget, Vector3 forwardDir)
    {
        float radius = 3.2f;
        if (CooledPuddle.TryGetWetShockwaveBonus(center, radius, out float wetRadius))
        {
            radius = wetRadius;
        }
        int hits = 0;
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject go = enemies[i];
            if (!go || !go.activeInHierarchy) continue;
            Vector3 flat = go.transform.position - center;
            flat.y = 0f;
            if (flat.magnitude > radius) continue;

            Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : forwardDir;
            bool isPrimary = go.transform == primaryTarget;
            if (go.TryGetComponent(out LavaBossController lava))
            {
                if (!lava.CanReceiveCombatHit) continue;
                lava.TakeCombatHit(dir, isPrimary ? 2f : 6f, isPrimary ? 12f : 20f, isPrimary ? 8f : 12f, true, false, false);
                hits++;
            }
            else if (go.TryGetComponent(out IBossDamageable combatTarget))
            {
                combatTarget.TakeCombatHit(dir, isPrimary ? 2.5f : 7.0f, isPrimary ? 14f : 24f, isPrimary ? 10f : 16f, true, false, false);
                hits++;
            }
            else if (go.TryGetComponent(out SparringEnemy sparring))
            {
                if (isPrimary) sparring.ApplyBonusStructureDamage(10f, dir);
                else sparring.TakeHit(dir, 6.5f, false);
                hits++;
            }
            else if (!isPrimary && go.TryGetComponent(out IDamageable dmg))
            {
                dmg.TakeHit(dir, 6.0f);
                hits++;
            }
        }
        LastShockwaveHits = hits;
        actionVfx?.SpawnThunderShockwave(center, radius);
        thirdPersonCamera?.AddImpactShake(0.18f, 0.14f);
    }

    private static Vector3 ResolveTargetHitPosition(Transform target, Vector3 hitDir)
    {
        if (target == null) return Vector3.zero;
        Vector3 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector3.forward;
        var anim = target.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null) return chest.position - dir * 0.34f;
        }
        var cc = target.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
        {
            return cc.bounds.center + Vector3.up * 0.16f - dir * Mathf.Min(0.45f, cc.radius + 0.12f);
        }
        return target.position + Vector3.up * 1.18f - dir * 0.34f;
    }

    private void SpawnVoidAfterimage()
    {
        actionVfx?.SpawnVoidAfterimage();
    }

    private float GetCurrentHitTimingRatio()
    {
        if (activeSkillDef != null) return activeSkillDef.hitTimingRatio;
        if (activeResolvedAttack.Move.IsValid) return activeResolvedAttack.Move.HitTimingRatio;
        float[] table = currentAttackIsHeavy ? heavyHitTimingRatios : hitTimingRatios;
        if (table != null && table.Length >= comboStep && comboStep > 0)
        {
            return table[comboStep - 1];
        }
        return 0.35f;
    }

    private float GetCurrentStopDistance()
    {
        if (activeSkillDef != null) return activeSkillDef.stopDistance;
        if (activeResolvedAttack.Move.IsValid) return activeResolvedAttack.Move.StopDistance;
        float[] table = currentAttackIsHeavy ? heavyStopDistances : stopDistancesPerHit;
        if (table != null && table.Length >= comboStep && comboStep > 0)
        {
            return table[comboStep - 1];
        }
        return 1.1f;
    }

    private float GetClipRootTravelDistance(string stateName)
    {
        if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(stateName))
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name.Equals(stateName, System.StringComparison.OrdinalIgnoreCase))
                {
                    Vector2 avgPlanar = new Vector2(clip.averageSpeed.x, clip.averageSpeed.z);
                    return avgPlanar.magnitude * clip.length;
                }
            }
        }

        return 0f;
    }

    private float GetRawClipLength(string stateName, float fallbackLength)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name.Equals(stateName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return clip.length;
                }
            }
        }

        return fallbackLength;
    }

    private float GetStateDuration(string stateName, float stateSpeed = 1f)
    {
        float raw = GetRawClipLength(stateName, 0f);
        if (raw > 0f)
        {
            float effectiveRaw = raw / Mathf.Max(0.25f, stateSpeed);
            return Mathf.Max(0.35f, effectiveRaw * 0.80f);
        }

        return 0.50f;
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
