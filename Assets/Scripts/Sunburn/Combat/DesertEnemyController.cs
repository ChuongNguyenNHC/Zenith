using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Production action-RPG enemy controller for Stage 1 & Stage 2 combat encounters.
/// Features real HP, Structure, Guard Break (x1.5 dmg stagger), Death collapse + Ink & Ember dissolve +
/// physical WorldLootPickup drops, Patrol/Aggro/Leash, Anti-Gank Attack Token coordination,
/// AttackWarningSignal, EnemyAnimator locomotion/attack/hit playback, and diegetic overhead micro-bars.
/// Strictly NEVER applies Sunburn (Sunburn is player-only).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class DesertEnemyController : MonoBehaviour, IDamageable, IBossDamageable, IEnemyAttackSource, IAccessoryStatusTarget
{
    public enum AIState
    {
        Patrol,
        CombatStrafe,
        Approach,
        Windup,
        Attack,
        HitStun,
        Parried,
        GuardBroken,
        LeashReturn,
        Dead
    }

    [Header("Archetype & Home")]
    [SerializeField] private EnemyArchetypeId archetype = EnemyArchetypeId.SunDuelist;
    [SerializeField] private float patrolRadius = 3.2f;
    [SerializeField] private float leashRadius = 28.0f;
    [SerializeField] private float gravity = -19.62f;
    [SerializeField] private float rotationSpeed = 540f;
    [SerializeField] private float knockbackFriction = 8.0f;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Renderer[] flashRenderers;
    [SerializeField] private EncounterZoneController encounterZone;

    public event Action<DesertEnemyController> OnDied;

    public static DesertEnemyController LastDamagedEnemy { get; private set; }
    public static float LastDamagedTime { get; private set; } = -99f;

    public EnemyArchetypeId Archetype => archetype;
    public EnemyArchetypeStats Stats => stats;
    public string DisplayName => LocalizationService.TryGet(stats.LocalizationKey, out string loc) ? loc : stats.FallbackName;
    public AIState CurrentState => state;
    public float HP => currentHP;
    public float MaxHP => stats.MaxHP;
    public float HPNormalized => stats.MaxHP > 0.01f ? Mathf.Clamp01(currentHP / stats.MaxHP) : 0f;
    public float Structure => currentStructure;
    public float MaxStructure => stats.MaxStructure;
    public float StructureNormalized => stats.MaxStructure > 0.01f ? Mathf.Clamp01(currentStructure / stats.MaxStructure) : 0f;
    public float DisplayedHpFill => hpFillImg != null ? hpFillImg.fillAmount : -1f;
    public float DisplayedStructureFill => structFillImg != null ? structFillImg.fillAmount : -1f;
    public bool HasValidOverheadBarSprites => hpFillImg != null && hpFillImg.sprite != null && structFillImg != null && structFillImg.sprite != null;
    public float CurrentAnimMoveX => smoothedAnimMoveX;
    public float CurrentAnimMoveZ => smoothedAnimMoveZ;
    public bool IsDead => state == AIState.Dead;
    public bool IsGuardBroken => state == AIState.GuardBroken;
    public bool IsAggroed => aggroed && !IsDead;
    public bool IsTempoSlowed => tempoSlowTimer > 0f;
    public float TempoSlowMultiplier => tempoSlowTimer > 0f ? tempoSlowMultiplier : 1f;
    public int HitCount { get; private set; }
    public int ParryStaggerCount { get; private set; }
    public int StructureBreakCount { get; private set; }
    public bool SpawnedDropsOnDeath { get; private set; }
    public AttackHeight PendingAttackHeight => pendingAttackHeight;
    public bool IsLowSweep => pendingAttackHeight == AttackHeight.Low;
    public float WindupNormalized => state == AIState.Windup && activeWindupDuration > 0.001f
        ? 1f - Mathf.Clamp01(stateTimer / activeWindupDuration)
        : 0f;

    private EnemyArchetypeStats stats;
    private CharacterController controller;
    private PlayerController playerTarget;
    private CombatAudioController combatAudio;
    private readonly CombatFlashController flashController = new CombatFlashController();
    private AttackWarningSignal warningSignal;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 patrolTarget;
    private float patrolWaitTimer;

    private AIState state = AIState.Patrol;
    private bool aggroed;
    private float currentHP;
    private float currentStructure;
    private float timeSinceStructureHit = 99f;
    private float timeSinceDamaged = 99f;
    private float stateTimer;
    private float cooldownTimer = 0.65f;
    private float activeWindupDuration = 0.48f;
    private bool hasDealtAttackHit;
    private AttackHeight pendingAttackHeight = AttackHeight.HighMid;
    private AttackHeight? forcedNextAttackHeight;
    private int attackIndex;
    private int strafeDir = 1;
    private float strafeFlipTimer;

    private Vector3 knockbackVelocity;
    private Vector3 currentMoveVelocity;
    private float verticalVelocity;
    private float tempoSlowTimer;
    private float tempoSlowMultiplier = 1f;
    private float impactFreezeTimer;
    private float preFreezeAnimSpeed = 1f;

    public void ApplyImpactFreeze(float duration)
    {
        if (IsDead || duration <= 0f) return;
        if (impactFreezeTimer <= 0f && animator != null)
        {
            preFreezeAnimSpeed = Mathf.Max(0.45f, animator.speed);
            animator.speed = 0.02f;
        }
        impactFreezeTimer = Mathf.Max(impactFreezeTimer, duration);
    }
    private float deathElapsed;
    private bool hasToken;
    private bool hasCombatLocomotionState;
    private bool hasMoveXYParams;
    private float smoothedAnimMoveX;
    private float smoothedAnimMoveZ;

    // Minimal diegetic world-space overhead HP + delayed damage trail + Structure bar (hidden during exploration)
    private Canvas overheadCanvas;
    private CanvasGroup overheadGroup;
    private Image hpTrailImg;
    private Image hpFillImg;
    private Image structFillImg;
    private float displayedHpTrail = 1f;
    private float hpTrailDelay;
    private float showBarTimer;
    private Camera cachedCamera;
    private static Sprite cachedWhiteSprite;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int AttackStateHash = Animator.StringToHash("Atk_P_1");
    private static readonly int LowSweepStateHash = Animator.StringToHash("front sweep");
    private static readonly int HitFrontHash = Animator.StringToHash("Hit_F");
    private static readonly int HitBackHash = Animator.StringToHash("Hit_B");
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    private static readonly int CombatLocomotionHash = Animator.StringToHash("CombatLocomotion");

    private static readonly Color HitFlashColor = new Color(0.95f, 0.16f, 0.10f, 1f);
    private static readonly Color ParryFlashColor = new Color(1.0f, 0.82f, 0.22f, 1f);
    private static readonly Color LowSweepCueColor = new Color(1.0f, 0.04f, 0.24f, 1f);
    private static readonly Color HighCueColor = new Color(1.0f, 0.16f, 0.04f, 1f);

    public void Configure(EnemyArchetypeId archetypeId, EncounterZoneController zone, float customPatrolRadius = 3.2f, float customLeashRadius = 28f)
    {
        archetype = archetypeId;
        encounterZone = zone;
        patrolRadius = customPatrolRadius;
        leashRadius = customLeashRadius;
        stats = EnemyArchetypeStats.Get(archetype);
        currentHP = stats.MaxHP;
        currentStructure = 0f;
    }

    public void SetEncounterZone(EncounterZoneController zone)
    {
        encounterZone = zone;
    }

    public void SetForcedAttackHeight(AttackHeight? forced)
    {
        forcedNextAttackHeight = forced;
    }

    public void AlertFromZone(PlayerController target)
    {
        if (IsDead) return;
        if (target != null) playerTarget = target;
        aggroed = true;
        if (state == AIState.Patrol || state == AIState.LeashReturn)
        {
            state = AIState.CombatStrafe;
            strafeFlipTimer = UnityEngine.Random.Range(1.2f, 2.6f);
        }
    }

    private void Awake()
    {
        stats = EnemyArchetypeStats.Get(archetype);
        currentHP = stats.MaxHP;
        currentStructure = 0f;
        homePosition = transform.position;
        homeRotation = transform.rotation;
        patrolTarget = homePosition;
        strafeDir = ((Mathf.RoundToInt(homePosition.x + homePosition.z) & 1) == 0) ? 1 : -1;

        controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.minMoveDistance = 0f;
        }

        combatAudio = GetComponent<CombatAudioController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheAnimatorCapabilities();
            if (hasCombatLocomotionState)
            {
                animator.Play(CombatLocomotionHash, 0, 0f);
            }
        }

        if (flashRenderers == null || flashRenderers.Length == 0)
        {
            flashRenderers = GetComponentsInChildren<Renderer>();
        }
        flashController.Initialize(flashRenderers);
        warningSignal = new AttackWarningSignal(transform, compact: !stats.IsElite);

        BuildDiegeticOverheadBar();
    }

    private void CacheAnimatorCapabilities()
    {
        hasCombatLocomotionState = animator != null && animator.HasState(0, CombatLocomotionHash);
        hasMoveXYParams = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        bool hasX = false;
        bool hasZ = false;
        foreach (var p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Float)
            {
                if (p.nameHash == MoveXHash) hasX = true;
                else if (p.nameHash == MoveZHash) hasZ = true;
            }
        }
        hasMoveXYParams = hasX && hasZ;
    }

    private void Start()
    {
        playerTarget = FindAnyObjectByType<PlayerController>();
        if (encounterZone == null)
        {
            encounterZone = GetComponentInParent<EncounterZoneController>();
        }
        encounterZone?.RegisterEnemy(this);
    }

    private void OnDestroy()
    {
        if (LastDamagedEnemy == this) LastDamagedEnemy = null;
        ReleaseAttackToken();
        warningSignal?.Dispose();
    }

    private void Update()
    {
        if (IsDead)
        {
            UpdateDeathCollapse(Time.deltaTime);
            return;
        }

        float dt = Time.deltaTime;
        if (impactFreezeTimer > 0f)
        {
            impactFreezeTimer -= dt;
            if (impactFreezeTimer <= 0f && animator != null)
            {
                animator.speed = preFreezeAnimSpeed;
            }
            return;
        }
        if (playerTarget == null)
        {
            playerTarget = FindAnyObjectByType<PlayerController>();
        }

        ApplyGravity(dt);

        if (tempoSlowTimer > 0f)
        {
            tempoSlowTimer = Mathf.Max(0f, tempoSlowTimer - dt);
            if (tempoSlowTimer <= 0f) tempoSlowMultiplier = 1f;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= tempoSlowTimer > 0f ? dt * tempoSlowMultiplier : dt;
        }

        if (showBarTimer > 0f) showBarTimer = Mathf.Max(0f, showBarTimer - dt);

        timeSinceDamaged += dt;
        timeSinceStructureHit += dt;
        if (timeSinceStructureHit >= 3.2f && state != AIState.Parried && state != AIState.GuardBroken && state != AIState.HitStun)
        {
            currentStructure = Mathf.MoveTowards(currentStructure, 0f, 9f * dt);
        }

        flashController.Update(dt);

        Vector3 knockbackStep = UpdateKnockback(dt);
        Vector3 desiredPlanarVel = UpdateAIState(dt);

        // Smooth acceleration & crisp foot-plant braking so movement never teleports or ice-skates
        bool isLocomotionState = state == AIState.Patrol || state == AIState.LeashReturn || state == AIState.CombatStrafe || state == AIState.Approach;
        float accelRate = desiredPlanarVel.sqrMagnitude > 0.01f ? 14.0f : 22.0f;
        currentMoveVelocity = isLocomotionState
            ? Vector3.MoveTowards(currentMoveVelocity, desiredPlanarVel, accelRate * dt)
            : Vector3.zero;

        if (tempoSlowTimer > 0f && animator != null && (state == AIState.Windup || state == AIState.Attack))
        {
            animator.speed = Mathf.Min(animator.speed, 0.90f * tempoSlowMultiplier);
            stateTimer += dt * (1f - tempoSlowMultiplier);
        }

        Vector3 actualLocomotionVel = Vector3.zero;
        if (controller != null && controller.enabled)
        {
            Vector3 posBefore = transform.position;
            Vector3 totalMove = new Vector3(
                knockbackStep.x + currentMoveVelocity.x * dt,
                verticalVelocity * dt,
                knockbackStep.z + currentMoveVelocity.z * dt);
            controller.Move(totalMove);

            if (dt > 0.0001f && isLocomotionState)
            {
                Vector3 actualDisp = transform.position - posBefore - knockbackStep;
                actualDisp.y = 0f;
                actualLocomotionVel = actualDisp / dt;
            }
        }

        UpdateLocomotionAnimator(actualLocomotionVel, isLocomotionState, dt);

        warningSignal?.UpdateVisual(state == AIState.Windup, WindupNormalized, IsLowSweep, Camera.main);
        SifuCombatVFX.SetDizzyState(transform, state == AIState.GuardBroken || state == AIState.Parried);
        UpdateOverheadBar(dt);
    }

    private Vector3 UpdateAIState(float dt)
    {
        Vector3 desiredVel = Vector3.zero;
        bool playerAlive = playerTarget != null && (playerTarget.Health == null || !playerTarget.Health.IsDead);
        float distPlayer = playerAlive ? PlanarDistance(transform.position, playerTarget.transform.position) : float.MaxValue;
        float distHome = PlanarDistance(transform.position, homePosition);

        // Leash check when player disengages far from camp anchor (never interrupts active hitstun/stagger or fresh ranged hits!)
        bool inReactionState = state == AIState.HitStun || state == AIState.Parried || state == AIState.GuardBroken;
        if (aggroed && state != AIState.LeashReturn && !inReactionState && timeSinceDamaged > 3.5f &&
            (!playerAlive || distHome > leashRadius || distPlayer > leashRadius * 1.15f))
        {
            ReleaseAttackToken();
            aggroed = false;
            state = AIState.LeashReturn;
        }

        switch (state)
        {
            case AIState.Patrol:
                if (timeSinceDamaged >= 6.0f && currentHP < stats.MaxHP)
                {
                    currentHP = Mathf.MoveTowards(currentHP, stats.MaxHP, stats.MaxHP * 0.15f * dt);
                }
                if (playerAlive && distPlayer <= stats.AggroRange)
                {
                    aggroed = true;
                    encounterZone?.NotifySquadAlert(playerTarget);
                    state = AIState.CombatStrafe;
                    break;
                }
                desiredVel = UpdatePatrol(dt);
                break;

            case AIState.LeashReturn:
                if (playerAlive && distPlayer <= stats.AggroRange * 0.65f && distHome < leashRadius * 0.7f)
                {
                    aggroed = true;
                    state = AIState.CombatStrafe;
                    break;
                }
                Vector3 toHome = homePosition - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude <= 0.8f)
                {
                    currentStructure = 0f;
                    state = AIState.Patrol;
                }
                else
                {
                    Vector3 dir = toHome.normalized;
                    RotateToward(dir, dt);
                    desiredVel = dir * (stats.MoveSpeed * 0.85f);
                }
                break;

            case AIState.CombatStrafe:
                if (!playerAlive)
                {
                    state = AIState.LeashReturn;
                    break;
                }

                // Attempt to claim an anti-gank Attack Token when ready
                if (cooldownTimer <= 0f && TryAcquireAttackToken())
                {
                    state = AIState.Approach;
                    break;
                }

                // Hold threatening 3.6-4.6m ring with grounded footwork (true 8-way strafe when close, forward jog when far)
                float idealRing = stats.IsElite ? 4.4f : 3.7f;
                Vector3 toP = playerTarget.transform.position - transform.position;
                toP.y = 0f;
                Vector3 fwd = toP.sqrMagnitude > 0.001f ? toP.normalized : transform.forward;
                Vector3 tangent = new Vector3(-fwd.z * strafeDir, 0f, fwd.x * strafeDir);

                strafeFlipTimer -= dt;
                if (strafeFlipTimer <= 0f)
                {
                    strafeFlipTimer = UnityEngine.Random.Range(2.0f, 3.6f);
                    strafeDir = -strafeDir;
                }

                // Grounded combat strafe speed matched cleanly to HumanM@Walk01_Left/Right stride (~1.65 m/s)
                float groundedStrafeSpd = Mathf.Min(stats.StrafeSpeed, stats.IsElite ? 1.55f : 1.95f);
                if (distPlayer > idealRing + 1.8f)
                {
                    // Closing from far -> turn & run forward naturally instead of sliding sideways
                    Vector3 chaseDir = (fwd * 0.88f + tangent * 0.25f).normalized;
                    RotateToward(chaseDir, dt);
                    desiredVel = chaseDir * (stats.MoveSpeed * 0.82f);
                }
                else
                {
                    FacePlayer(dt);
                    desiredVel = tangent * groundedStrafeSpd;
                    if (distPlayer > idealRing + 0.7f)
                    {
                        desiredVel += fwd * 1.45f;
                    }
                    else if (distPlayer < idealRing - 0.75f)
                    {
                        desiredVel -= fwd * 1.35f;
                    }
                }
                break;

            case AIState.Approach:
                if (!playerAlive)
                {
                    ReleaseAttackToken();
                    state = AIState.LeashReturn;
                    break;
                }
                FacePlayer(dt);
                if (distPlayer > stats.StopDistance + 0.08f)
                {
                    Vector3 dir = playerTarget.transform.position - transform.position;
                    dir.y = 0f;
                    float gap = distPlayer - stats.StopDistance;
                    float approachSpd = gap < 1.2f ? Mathf.Lerp(1.6f, stats.MoveSpeed, gap / 1.2f) : stats.MoveSpeed;
                    desiredVel = (dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward) * approachSpd;
                }
                else
                {
                    EnterWindup();
                }
                break;

            case AIState.Windup:
                FacePlayer(dt);
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    BeginAttack();
                }
                break;

            case AIState.Attack:
                stateTimer += dt;
                float activeDuration = IsLowSweep ? 0.82f : 0.70f;
                if (!hasDealtAttackHit && stateTimer >= activeDuration * 0.38f)
                {
                    hasDealtAttackHit = true;
                    TryHitPlayer();
                }
                if (stateTimer >= activeDuration)
                {
                    ReleaseAttackToken();
                    cooldownTimer = stats.AttackCooldown * UnityEngine.Random.Range(0.92f, 1.15f);
                    ReturnToCombatStance();
                }
                break;

            case AIState.HitStun:
            case AIState.Parried:
            case AIState.GuardBroken:
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    cooldownTimer = Mathf.Max(cooldownTimer, 0.65f);
                    ReturnToCombatStance();
                }
                break;
        }

        return desiredVel;
    }

    private Vector3 UpdatePatrol(float dt)
    {
        if (patrolRadius <= 0.35f)
        {
            return Vector3.zero;
        }

        Vector3 toPatrol = patrolTarget - transform.position;
        toPatrol.y = 0f;
        if (toPatrol.magnitude <= 0.65f)
        {
            patrolWaitTimer -= dt;
            if (patrolWaitTimer <= 0f)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float r = UnityEngine.Random.Range(0.5f, patrolRadius);
                patrolTarget = homePosition + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                patrolWaitTimer = UnityEngine.Random.Range(1.8f, 3.6f);
            }
            return Vector3.zero;
        }

        Vector3 dir = toPatrol.normalized;
        RotateToward(dir, dt * 0.65f);
        // Natural grounded patrol walk speed (~1.55 m/s matching Walk01_Forward stride)
        return dir * Mathf.Min(1.65f, stats.MoveSpeed * 0.48f);
    }

    private bool TryAcquireAttackToken()
    {
        if (hasToken) return true;
        if (encounterZone == null)
        {
            hasToken = true;
            return true;
        }
        hasToken = encounterZone.TryAcquireAttackToken(this);
        return hasToken;
    }

    private void ReleaseAttackToken()
    {
        if (!hasToken) return;
        hasToken = false;
        encounterZone?.ReleaseAttackToken(this);
    }

    private void EnterWindup()
    {
        state = AIState.Windup;
        if (forcedNextAttackHeight.HasValue)
        {
            pendingAttackHeight = forcedNextAttackHeight.Value;
        }
        else
        {
            // Deterministic alternating mix weighted by archetype low-sweep frequency
            float hash = ((attackIndex * 37) % 100) * 0.01f;
            pendingAttackHeight = hash < stats.LowSweepChance ? AttackHeight.Low : AttackHeight.HighMid;
        }
        attackIndex++;

        activeWindupDuration = IsLowSweep ? stats.LowSweepWindupDuration : stats.WindupDuration;
        stateTimer = activeWindupDuration;
    }

    private void BeginAttack()
    {
        combatAudio?.PlaySwing();
        state = AIState.Attack;
        stateTimer = 0f;
        hasDealtAttackHit = false;

        int stateHash = IsLowSweep && animator != null && animator.HasState(0, LowSweepStateHash)
            ? LowSweepStateHash
            : AttackStateHash;
        if (animator != null && animator.HasState(0, stateHash))
        {
            animator.speed = stats.IsElite ? 0.84f : 0.96f;
            animator.CrossFadeInFixedTime(stateHash, 0.08f);
        }
    }

    private void TryHitPlayer()
    {
        if (playerTarget == null || IsDead) return;
        float dist = PlanarDistance(transform.position, playerTarget.transform.position);
        if (dist <= stats.StopDistance + 0.85f)
        {
            float dmg = IsLowSweep ? stats.LowSweepDamage : stats.HighMidDamage;
            playerTarget.ReceiveEnemyAttack(transform, stats.KnockbackForce, this, pendingAttackHeight, dmg);
        }
    }

    private void ReturnToCombatStance()
    {
        state = aggroed ? AIState.CombatStrafe : AIState.Patrol;
        if (animator != null)
        {
            animator.speed = 1.0f;
            int locoHash = hasCombatLocomotionState ? CombatLocomotionHash : LocomotionHash;
            if (animator.HasState(0, locoHash))
            {
                animator.CrossFadeInFixedTime(locoHash, 0.12f);
            }
        }
    }

    // =========================================================================
    // Combat Damage Interfaces (100% compatible with PlayerController, Skills, Kunai, Relics)
    // =========================================================================

    public void TakeHit(Vector3 hitDirection, float knockbackForce)
    {
        TakeCombatHit(hitDirection, knockbackForce, hpDamage: 28f, structureDamage: knockbackForce * 2.2f, isHeavy: knockbackForce >= 10f, isAvoidCounter: false, isCritCounter: false);
    }

    public void TakeCombatHit(Vector3 direction, float force, float hpDamage, float structureDamage, bool isHeavy, bool isAvoidCounter, bool isCritCounter = false)
    {
        if (IsDead) return;

        HitCount++;
        aggroed = true;
        timeSinceDamaged = 0f;
        showBarTimer = 5.5f;
        encounterZone?.NotifySquadAlert(playerTarget);

        // Guard Broken enemies suffer x1.5 stagger punish damage!
        float finalHp = hpDamage * (state == AIState.GuardBroken ? 1.5f : 1.0f);
        if (isCritCounter) finalHp *= 1.35f;
        currentHP = Mathf.Max(0f, currentHP - Mathf.Max(1f, finalHp));
        hpTrailDelay = 0.28f;
        LastDamagedEnemy = this;
        LastDamagedTime = Time.time;
        if (hpFillImg != null) hpFillImg.fillAmount = HPNormalized;

        Vector3 pushDir = new Vector3(direction.x, 0f, direction.z);
        if (pushDir.sqrMagnitude < 0.001f) pushDir = -transform.forward;
        pushDir.Normalize();

        float kbScale = stats.IsElite ? 0.55f : 1.0f;
        knockbackVelocity = pushDir * (force * kbScale);

        if (currentHP <= 0f)
        {
            Die(pushDir);
            return;
        }

        // Elites resist light hitstun mid-windup unless heavy, crit, or avoid-counter!
        bool canInterrupt = !stats.IsElite || isHeavy || isCritCounter || isAvoidCounter || state != AIState.Windup;
        if (canInterrupt && state != AIState.GuardBroken)
        {
            ReleaseAttackToken();
            state = AIState.HitStun;
            stateTimer = isHeavy ? 0.62f : 0.44f;
            cooldownTimer = Mathf.Max(cooldownTimer, 0.75f);
            if (animator != null)
            {
                animator.speed = 1.0f;
                if (animator.HasState(0, HitFrontHash)) animator.Play(HitFrontHash, 0, 0f);
            }
        }

        ApplyStructureDamageInternal(structureDamage, pushDir);
    }

    public void TakeParryStagger(Vector3 pushDirection)
    {
        if (IsDead) return;

        ReleaseAttackToken();
        ParryStaggerCount++;
        showBarTimer = 5.5f;

        Vector3 push = new Vector3(pushDirection.x, 0f, pushDirection.z);
        if (push.sqrMagnitude > 0.001f) knockbackVelocity = push.normalized * (stats.IsElite ? 4.5f : 6.5f);

        state = AIState.Parried;
        stateTimer = stats.IsElite ? 1.15f : 1.35f;
        cooldownTimer = stats.AttackCooldown + 0.5f;
        SifuCombatVFX.PlayDizzyImpact(transform);
        SifuCombatVFX.SetDizzyState(transform, true);

        if (animator != null)
        {
            animator.speed = 0.85f;
            int hash = animator.HasState(0, HitBackHash) ? HitBackHash : HitFrontHash;
            if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
        }

        ApplyStructureDamageInternal(38f, push);
    }

    public void OpenCounterPunishWindow(float punishDuration)
    {
        if (IsDead) return;
        ReleaseAttackToken();
        showBarTimer = 5.0f;
        cooldownTimer = Mathf.Max(cooldownTimer, stats.AttackCooldown + punishDuration);
        flashController.TriggerFlash(new Color(0.25f, 0.92f, 1.0f), 0.24f, pulseHz: 0f, baseBlend: 0.55f, emissionIntensity: 2.0f);
        if (animator != null && state == AIState.Attack) animator.speed = 0.50f;
    }

    public void ApplyBonusStructureDamage(float amount, Vector3 pushDirection)
    {
        if (IsDead || amount <= 0f) return;
        showBarTimer = 5.0f;
        ApplyStructureDamageInternal(amount, pushDirection);
    }

    public void ApplyTempoSlow(float speedMultiplier, float duration)
    {
        if (IsDead || duration <= 0f) return;
        tempoSlowMultiplier = Mathf.Clamp(speedMultiplier, 0.25f, 1f);
        tempoSlowTimer = Mathf.Max(tempoSlowTimer, duration);
        if (animator != null) animator.speed = Mathf.Min(animator.speed, tempoSlowMultiplier);
        flashController.TriggerFlash(new Color(0.28f, 0.78f, 0.96f), Mathf.Min(0.45f, duration), pulseHz: 0f, baseBlend: 0.42f, emissionIntensity: 1.4f);
    }

    private void ApplyStructureDamageInternal(float amount, Vector3 pushDir)
    {
        if (amount <= 0f || IsDead) return;
        timeSinceStructureHit = 0f;
        currentStructure += amount;

        if (currentStructure >= stats.MaxStructure)
        {
            currentStructure = 0f;
            StructureBreakCount++;
            ReleaseAttackToken();
            combatAudio?.PlayGuardBreak();
            state = AIState.GuardBroken;
            stateTimer = 2.2f;
            cooldownTimer = stats.AttackCooldown + 1.0f;
            SifuCombatVFX.PlayDizzyImpact(transform);
            SifuCombatVFX.SetDizzyState(transform, true);
            if (animator != null)
            {
                animator.speed = 0.72f;
                int hash = animator.HasState(0, HitBackHash) ? HitBackHash : HitFrontHash;
                if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
            }
        }
    }

    public void SetLastManStandingVisual(bool active)
    {
        SifuCombatVFX.SetLastManStanding(transform, active && !IsDead);
    }

    private void Die(Vector3 hitDir)
    {
        state = AIState.Dead;
        deathElapsed = 0f;
        ReleaseAttackToken();
        warningSignal?.UpdateVisual(false, 0f, false, null);
        SifuCombatVFX.SetDizzyState(transform, false);
        SifuCombatVFX.SetLastManStanding(transform, false);
        if (overheadGroup != null) overheadGroup.alpha = 0f;

        // Immediately remove Enemy tag so Lock-On / Auto-Target snaps cleanly to living foes!
        gameObject.tag = "Untagged";

        if (controller != null) controller.enabled = false;
        foreach (var col in GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }

        combatAudio?.PlayGuardBreak();
        if (animator != null)
        {
            animator.speed = 0.75f;
            int hash = animator.HasState(0, HitBackHash) ? HitBackHash : HitFrontHash;
            if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
        }

        SpawnDeathDissolveVfx();
        SpawnLootDrops(hitDir);

        OnDied?.Invoke(this);
        encounterZone?.NotifyEnemyDied(this);
    }

    private void UpdateDeathCollapse(float dt)
    {
        deathElapsed += dt;
        // Dramatic martial fall & sink into sand/ash before clean deactivation
        float tiltProgress = Mathf.Clamp01(deathElapsed / 0.45f);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(-82f, transform.eulerAngles.y, 0f), dt * 6.5f);
        if (deathElapsed > 0.75f)
        {
            transform.position += Vector3.down * (0.65f * dt);
        }
        if (deathElapsed >= 1.65f)
        {
            gameObject.SetActive(false);
        }
    }

    private void SpawnDeathDissolveVfx()
    {
        var fxGo = new GameObject("EnemyDeathEmberBurst");
        fxGo.transform.position = transform.position + Vector3.up * 0.95f;
        var ps = fxGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.85f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        main.startColor = stats.IsElite
            ? new Color(0.98f, 0.56f, 0.14f, 0.92f)
            : new Color(0.88f, 0.28f, 0.14f, 0.88f);
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, stats.IsElite ? 28 : 18) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.55f;
        var rend = fxGo.GetComponent<ParticleSystemRenderer>();
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (sh != null)
        {
            var m = new Material(sh);
            m.color = main.startColor.color;
            rend.sharedMaterial = m;
        }
        ps.Play();
        Destroy(fxGo, 1.5f);
    }

    private void SpawnLootDrops(Vector3 hitDir)
    {
        if (SpawnedDropsOnDeath) return;
        SpawnedDropsOnDeath = true;

        Vector3 basePos = transform.position;
        Vector3 right = Vector3.Cross(Vector3.up, hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector3.forward);

        // 1. Always drops a physical Gold Sun-Coin Pouch
        WorldLootPickup.SpawnDrop(WorldLootKind.GoldPouch, stats.DropGold, basePos, right + Vector3.forward * 0.4f);

        // 2. Archetype-specific stone / tactical refill orb
        switch (archetype)
        {
            case EnemyArchetypeId.DuneAssassin:
            case EnemyArchetypeId.ForestScout:
                WorldLootPickup.SpawnDrop(WorldLootKind.ThrowingKunai, 1, basePos, -right + Vector3.back * 0.35f);
                break;

            case EnemyArchetypeId.SunDuelist:
            case EnemyArchetypeId.ForestSwordsman:
                WorldLootPickup.SpawnDrop(WorldLootKind.StoneTier1, 2, basePos, -right + Vector3.forward * 0.3f);
                WorldLootPickup.SpawnDrop(WorldLootKind.HerbalPoultice, 1, basePos, hitDir * 0.6f);
                break;

            case EnemyArchetypeId.SolarEnforcer:
            case EnemyArchetypeId.ForestBrute:
                WorldLootPickup.SpawnDrop(WorldLootKind.StoneTier2, 2, basePos, -right + Vector3.forward * 0.25f);
                WorldLootPickup.SpawnDrop(WorldLootKind.FocusTea, 1, basePos, hitDir * 0.7f);
                break;
        }
    }

    // =========================================================================
    // Diegetic Minimal Overhead Micro-Bar (HP + Gold Damage Trail + Structure)
    // =========================================================================

    private static Sprite GetWhiteSprite()
    {
        if (cachedWhiteSprite != null) return cachedWhiteSprite;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        cachedWhiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
        return cachedWhiteSprite;
    }

    private void BuildDiegeticOverheadBar()
    {
        Sprite fillSprite = GetWhiteSprite();

        var canvasGo = new GameObject("EnemyOverheadBar", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        canvasGo.transform.localPosition = new Vector3(0f, stats.IsElite ? 2.48f : 2.18f, 0f);

        overheadCanvas = canvasGo.GetComponent<Canvas>();
        overheadCanvas.renderMode = RenderMode.WorldSpace;
        overheadCanvas.sortingOrder = 14;

        overheadGroup = canvasGo.GetComponent<CanvasGroup>();
        overheadGroup.alpha = 0f;
        overheadGroup.interactable = false;
        overheadGroup.blocksRaycasts = false;

        var rt = canvasGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(stats.IsElite ? 176f : 134f, 24f);
        rt.localScale = Vector3.one * 0.0085f;

        // Forged gold thin border
        var borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
        borderGo.transform.SetParent(rt, false);
        var borderImg = borderGo.GetComponent<Image>();
        borderImg.sprite = fillSprite;
        borderImg.color = stats.IsElite ? new Color(0.92f, 0.68f, 0.24f, 0.85f) : new Color(0.75f, 0.58f, 0.28f, 0.60f);
        var borderRt = borderGo.GetComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;
        borderRt.offsetMin = Vector2.zero;
        borderRt.offsetMax = Vector2.zero;

        // Ink backing
        var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(borderRt, false);
        var bgImg = bgGo.GetComponent<Image>();
        bgImg.sprite = fillSprite;
        bgImg.color = new Color(0.04f, 0.04f, 0.055f, 0.92f);
        var bgRt = bgGo.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = new Vector2(1.5f, 1.5f);
        bgRt.offsetMax = new Vector2(-1.5f, -1.5f);

        // Delayed golden damage trail (top 12px) — CRITICAL: sprite MUST be assigned for Image.Type.Filled to render fillAmount!
        var trailGo = new GameObject("HpTrail", typeof(RectTransform), typeof(Image));
        trailGo.transform.SetParent(bgRt, false);
        hpTrailImg = trailGo.GetComponent<Image>();
        hpTrailImg.sprite = fillSprite;
        hpTrailImg.color = new Color(0.98f, 0.78f, 0.28f, 0.92f);
        hpTrailImg.type = Image.Type.Filled;
        hpTrailImg.fillMethod = Image.FillMethod.Horizontal;
        hpTrailImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpTrailImg.fillAmount = 1f;
        var trailRt = hpTrailImg.rectTransform;
        trailRt.anchorMin = new Vector2(0f, 0.42f);
        trailRt.anchorMax = new Vector2(1f, 1f);
        trailRt.offsetMin = new Vector2(1.5f, 1f);
        trailRt.offsetMax = new Vector2(-1.5f, -1.5f);

        // Live HP bar (top 12px)
        var hpGo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
        hpGo.transform.SetParent(bgRt, false);
        hpFillImg = hpGo.GetComponent<Image>();
        hpFillImg.sprite = fillSprite;
        hpFillImg.color = stats.IsElite ? new Color(0.92f, 0.30f, 0.14f, 1f) : new Color(0.84f, 0.18f, 0.14f, 1f);
        hpFillImg.type = Image.Type.Filled;
        hpFillImg.fillMethod = Image.FillMethod.Horizontal;
        hpFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpFillImg.fillAmount = 1f;
        var hpRt = hpFillImg.rectTransform;
        hpRt.anchorMin = new Vector2(0f, 0.42f);
        hpRt.anchorMax = new Vector2(1f, 1f);
        hpRt.offsetMin = new Vector2(1.5f, 1f);
        hpRt.offsetMax = new Vector2(-1.5f, -1.5f);

        // Structure bar (bottom 6px)
        var stGo = new GameObject("StructFill", typeof(RectTransform), typeof(Image));
        stGo.transform.SetParent(bgRt, false);
        structFillImg = stGo.GetComponent<Image>();
        structFillImg.sprite = fillSprite;
        structFillImg.color = new Color(0.92f, 0.68f, 0.22f, 1f);
        structFillImg.type = Image.Type.Filled;
        structFillImg.fillMethod = Image.FillMethod.Horizontal;
        structFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        structFillImg.fillAmount = 0f;
        var stRt = structFillImg.rectTransform;
        stRt.anchorMin = new Vector2(0f, 0f);
        stRt.anchorMax = new Vector2(1f, 0.38f);
        stRt.offsetMin = new Vector2(1.5f, 1.5f);
        stRt.offsetMax = new Vector2(-1.5f, -1f);
    }

    private void UpdateOverheadBar(float dt)
    {
        if (overheadCanvas == null || overheadGroup == null) return;
        float hpNorm = HPNormalized;
        if (hpTrailDelay > 0f) hpTrailDelay -= dt;
        else displayedHpTrail = Mathf.MoveTowards(displayedHpTrail, hpNorm, dt * 1.15f);
        if (displayedHpTrail < hpNorm) displayedHpTrail = hpNorm;

        if (hpFillImg != null) hpFillImg.fillAmount = hpNorm;
        if (hpTrailImg != null) hpTrailImg.fillAmount = displayedHpTrail;
        if (structFillImg != null)
        {
            structFillImg.fillAmount = StructureNormalized;
            structFillImg.color = state == AIState.GuardBroken
                ? new Color(1.0f, 0.90f, 0.35f, 1f)
                : Color.Lerp(new Color(0.92f, 0.68f, 0.22f, 1f), new Color(0.95f, 0.25f, 0.14f, 1f), StructureNormalized);
        }

        bool isLockedTarget = playerTarget != null && (playerTarget.LockedTarget == transform || playerTarget.TargetEnemy == transform);
        bool show = !IsDead && (showBarTimer > 0f || currentHP < stats.MaxHP - 0.5f || currentStructure > 1f || isLockedTarget);
        overheadGroup.alpha = Mathf.MoveTowards(overheadGroup.alpha, show ? 1f : 0f, dt * 8f);
        if (overheadGroup.alpha <= 0.01f) return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
        if (cachedCamera != null) overheadCanvas.transform.rotation = cachedCamera.transform.rotation;
    }

    // =========================================================================
    // Motion, Grounded 8-Way Stride Matching & Utility Helpers
    // =========================================================================

    private void UpdateLocomotionAnimator(Vector3 actualWorldVel, bool isLocomotionState, float dt)
    {
        if (animator == null) return;

        const float WalkStrideRef = 1.75f;
        const float RunStrideRef = 3.85f;

        if (!isLocomotionState)
        {
            smoothedAnimMoveX = Mathf.MoveTowards(smoothedAnimMoveX, 0f, dt * 10f);
            smoothedAnimMoveZ = Mathf.MoveTowards(smoothedAnimMoveZ, 0f, dt * 10f);
            animator.SetFloat(SpeedHash, 0f, 0.08f, dt);
            if (hasMoveXYParams)
            {
                animator.SetFloat(MoveXHash, smoothedAnimMoveX);
                animator.SetFloat(MoveZHash, smoothedAnimMoveZ);
            }
            return;
        }

        Vector3 localVel = transform.InverseTransformDirection(actualWorldVel);
        float planarSpeed = new Vector2(localVel.x, localVel.z).magnitude;

        // Map real ground speed cleanly: 0..1.75 m/s -> 0..0.5 (Walk ring), 1.75..3.85 m/s -> 0.5..1.0 (Run ring)
        float blendMag;
        if (planarSpeed <= 0.08f)
        {
            blendMag = 0f;
        }
        else if (planarSpeed <= WalkStrideRef)
        {
            blendMag = 0.5f * (planarSpeed / WalkStrideRef);
        }
        else
        {
            blendMag = 0.5f + 0.5f * Mathf.Clamp01((planarSpeed - WalkStrideRef) / (RunStrideRef - WalkStrideRef));
        }

        Vector2 dir2D = planarSpeed > 0.08f ? new Vector2(localVel.x, localVel.z) / planarSpeed : Vector2.zero;
        float targetX = dir2D.x * blendMag;
        float targetZ = dir2D.y * blendMag;

        float damp = 1f - Mathf.Exp(-12f * dt);
        smoothedAnimMoveX = Mathf.Lerp(smoothedAnimMoveX, targetX, damp);
        smoothedAnimMoveZ = Mathf.Lerp(smoothedAnimMoveZ, targetZ, damp);

        animator.SetFloat(SpeedHash, blendMag, 0.08f, dt);
        if (hasMoveXYParams)
        {
            animator.SetFloat(MoveXHash, smoothedAnimMoveX);
            animator.SetFloat(MoveZHash, smoothedAnimMoveZ);
        }

        // Match footstep cadence to actual ground travel speed so boots plant with ZERO ice-skating!
        float expectedClipSpeed = blendMag <= 0.5f
            ? Mathf.Max(0.4f, (blendMag / 0.5f) * WalkStrideRef)
            : Mathf.Lerp(WalkStrideRef, RunStrideRef, (blendMag - 0.5f) / 0.5f);
        float cadence = planarSpeed > 0.12f
            ? Mathf.Clamp(planarSpeed / Mathf.Max(0.45f, expectedClipSpeed), 0.78f, 1.32f)
            : 1.0f;
        if (tempoSlowTimer > 0f) cadence *= tempoSlowMultiplier;
        animator.speed = cadence;
    }

    private Vector3 UpdateKnockback(float dt)
    {
        if (knockbackVelocity.sqrMagnitude <= 0.01f) return Vector3.zero;
        Vector3 step = knockbackVelocity * dt;
        knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, knockbackFriction * 5.0f * dt);
        return step;
    }

    private void FacePlayer(float dt)
    {
        if (playerTarget == null) return;
        Vector3 dir = playerTarget.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) RotateToward(dir.normalized, dt);
    }

    private void RotateToward(Vector3 dir, float dt)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * dt);
    }

    private void ApplyGravity(float dt)
    {
        if (controller != null && controller.isGrounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -3.5f;
        }
        else
        {
            verticalVelocity += gravity * dt;
        }
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
