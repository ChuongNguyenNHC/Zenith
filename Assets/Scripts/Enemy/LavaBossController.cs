using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(BossAudioHooks))]
public sealed class LavaBossController : MonoBehaviour, IBossDamageable, IEnemyAttackSource, IAccessoryStatusTarget
{
    public enum Mode { Approach, Windup, Recovery, Awakening, Staggered, Dead, Charging, GrabLunge, GrabCinematic }
    public enum Move { Haymaker, Sweep, Slam, Rush, Mixup, Eruption, Grab }

    public LavaBossConfig config = new();
    public Animator animator;
    public ParticleSystem embers;
    public BossAoERingVFX effects;
    public Texture2D crackEmissionMap;
    public Light phaseLight;
    public GameObject slamEffect, auraEffect, swingEffect, hitEffect;
    private GameObject activeAura;

    public Mode State { get; private set; }
    public Move CurrentMove { get; private set; }
    public float HP { get; private set; }
    public float Structure { get; private set; }
    public bool PhaseTwo { get; private set; }

    public event System.Action<string> Banner;
    public event System.Action Defeated;
    public event System.Action OnEntranceBeat, OnPhaseTwoAwakeningStart, OnPhaseTwoDetonate, OnStructureBreak, OnBossDefeatedImpact;
    public event System.Action OnGrabWindup;
    public bool CinematicPaused { get; private set; }
    public float CinematicEmissionMultiplier { get; set; } = 1;
    public void SetCinematicPause(bool paused) => CinematicPaused = paused;

    public void PlayEntranceBeat()
    {
        Play("charge fist", true);
        OnEntranceBeat?.Invoke();
    }

    public void CompletePhaseTwoAwakening()
    {
        if (State != Mode.Awakening) return;
        effects.Burst(4.5f, 65);
        if (cam) cam.AddImpactShake(.32f, .24f);
        if (player && Offset.magnitude <= 4.5f) player.ReceiveUnblockableAoE(transform.position, 0, 4);
        OnPhaseTwoDetonate?.Invoke();
        Recover(.9f);
    }

    private PlayerController player;
    private PlayerHealth health;
    private ThirdPersonCamera cam;
    private CharacterController body;
    private AttackWarningSignal warning;
    private BossAudioHooks sounds;
    private float timer, duration, sinceDamage;
    private int swing, sequence;
    private bool lastRushAllowed = true;
    private BossDestructiblePillar[] pillars;
    private Vector3 chargeDirection;
    private bool chargeLocked, chargeHitPlayer;
    private Vector3 grabDirection;
    private float grabCooldownRemaining;
    private bool grabDirectionLocked;
    public Vector3 GrabDirection => grabDirection;
    public float GrabCooldownRemaining => grabCooldownRemaining;
    private float staggerVulnerability;
    public Vector3 ChargeDirection => chargeDirection;
    public bool CanReceiveCombatHit => !CinematicPaused && State != Mode.Dead && State != Mode.Awakening && State != Mode.GrabCinematic && !(health && health.IsDead);
    private string clip;
    private Material[] bossMaterials;
    private float hitFlashTimer;
    private Color hitFlashColor;

    private readonly struct Strike
    {
        public readonly string clip;
        public readonly float delay, damage, force;
        public readonly bool low;
        public Strike(string animation, float windup, float hp, float knockback, bool sweep = false)
        {
            clip = animation;
            delay = windup;
            damage = hp;
            force = knockback;
            low = sweep;
        }
    }

    private static readonly Strike[][] Patterns =
    {
        new[] { new Strike("Atk_P_1", .48f, 16, 5.5f), new Strike("back fist", .34f, 18, 5.5f) },
        new[] { new Strike("front sweep", .58f, 20, 6.5f, true) },
        new[] { new Strike("charge fist", .72f, 26, 8.5f) },
        new[] { new Strike("jumping uppercut", .65f, 22, 7.5f) },
        new[] { new Strike("Atk_P_1", .42f, 16, 5.5f), new Strike("spinning elbow", .32f, 18, 5.5f), new Strike("front sweep", .48f, 22, 6.5f, true) },
        new[] { new Strike("super blast", 1.15f, 34, 10) }
    };

    private Strike Hit => Patterns[(int)CurrentMove][swing];
    private static readonly Move[] First = { Move.Haymaker, Move.Sweep, Move.Slam, Move.Rush };
    private static readonly Move[] Second = { Move.Eruption, Move.Grab, Move.Mixup, Move.Slam, Move.Sweep, Move.Haymaker, Move.Rush };
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private void Awake()
    {
        HP = config.maxHP;
        body = GetComponent<CharacterController>();
        if (body) body.minMoveDistance = 0f;
        sounds = GetComponent<BossAudioHooks>();
        warning = new AttackWarningSignal(transform, compact: true);
        if (phaseLight) phaseLight.enabled = false;
        CacheBossMaterials();
    }

    private void CacheBossMaterials()
    {
        if (!animator) return;
        Material phase2NormalTemplate = Resources.Load<Material>("BossVFX/Mat_LavaBoss_Phase2_LitAnchor");
        Material phase2NoNormalTemplate = Resources.Load<Material>("BossVFX/Mat_LavaBoss_Phase2_LitNoNormalAnchor");

        var list = new System.Collections.Generic.List<Material>();
        foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.updateWhenOffscreen = true;
            Material[] srcMats = r.materials;
            if (srcMats == null || srcMats.Length == 0) continue;

            Material[] activeMats = new Material[srcMats.Length];
            for (int i = 0; i < srcMats.Length; i++)
            {
                Material src = srcMats[i];
                Texture bumpTex = src != null && src.HasProperty(BumpMapId) ? src.GetTexture(BumpMapId) : null;
                Material anchor = bumpTex != null
                    ? (phase2NormalTemplate != null ? phase2NormalTemplate : phase2NoNormalTemplate)
                    : (phase2NoNormalTemplate != null ? phase2NoNormalTemplate : phase2NormalTemplate);

                Material targetMat;
                if (anchor != null)
                {
                    targetMat = new Material(anchor);
                    if (src != null)
                    {
                        Texture baseTex = src.HasProperty(BaseMapId) ? src.GetTexture(BaseMapId) : src.mainTexture;
                        if (baseTex != null && targetMat.HasProperty(BaseMapId)) targetMat.SetTexture(BaseMapId, baseTex);
                        if (src.HasProperty(BaseColorId) && targetMat.HasProperty(BaseColorId)) targetMat.SetColor(BaseColorId, src.GetColor(BaseColorId));
                        if (bumpTex != null && targetMat.HasProperty(BumpMapId)) targetMat.SetTexture(BumpMapId, bumpTex);
                        if (src.HasProperty(MetallicId) && targetMat.HasProperty(MetallicId)) targetMat.SetFloat(MetallicId, src.GetFloat(MetallicId));
                        if (src.HasProperty(SmoothnessId) && targetMat.HasProperty(SmoothnessId)) targetMat.SetFloat(SmoothnessId, src.GetFloat(SmoothnessId));
                    }
                    if (crackEmissionMap != null && targetMat.HasProperty(EmissionMapId))
                        targetMat.SetTexture(EmissionMapId, crackEmissionMap);
                }
                else
                {
                    targetMat = src;
                }

                if (targetMat != null)
                {
                    targetMat.EnableKeyword("_EMISSION");
                    if (targetMat.HasProperty(EmissionColorId))
                        targetMat.SetColor(EmissionColorId, Color.black);
                    list.Add(targetMat);
                }
                activeMats[i] = targetMat;
            }
            r.materials = activeMats;
        }
        bossMaterials = list.ToArray();
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        if (player) health = player.GetComponent<PlayerHealth>();
        cam = FindAnyObjectByType<ThirdPersonCamera>();
        pillars = FindObjectsByType<BossDestructiblePillar>();
        if (!CinematicPaused) Play("Fight_Idle");
    }

    private void Play(string name, bool restart = false)
    {
        if (!animator) return;
        if (clip == name && !restart) return;
        clip = name;
        animator.CrossFadeInFixedTime(name, .08f, 0, 0);
    }

    private Vector3 Offset => Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);

    private void Update()
    {
        UpdateEmissionVisuals(Time.unscaledDeltaTime);

        if (CinematicPaused || !player || State == Mode.Dead || (health && health.IsDead) || Time.deltaTime <= 0) return;

        float rawDt = Time.deltaTime;
        if (tempoSlowTimer > 0f)
        {
            tempoSlowTimer = Mathf.Max(0f, tempoSlowTimer - rawDt);
            if (tempoSlowTimer <= 0f) tempoSlowMultiplier = 1f;
        }
        float dt = tempoSlowTimer > 0f ? rawDt * tempoSlowMultiplier : rawDt;
        grabCooldownRemaining = Mathf.Max(0f, grabCooldownRemaining - rawDt);
        sinceDamage += dt;
        if (sinceDamage > config.regenDelay && State != Mode.Staggered)
        {
            Structure = Mathf.Max(0, Structure - config.structureRegen * dt);
        }
        if (tempoSlowTimer > 0f && animator && (State == Mode.Windup || State == Mode.Charging || State == Mode.Approach))
        {
            float baseSpd = PhaseTwo ? config.phaseTwoSpeed : 1f;
            if (animator.speed > baseSpd * tempoSlowMultiplier)
            {
                animator.speed = baseSpd * tempoSlowMultiplier;
            }
        }

        timer -= dt;
        switch (State)
        {
            case Mode.Approach:
                var delta = Offset;
                if (delta.sqrMagnitude > .001f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(delta), 420f * dt);
                }
                if (delta.magnitude >= 4.5f && lastRushAllowed)
                {
                    ForceMove(Move.Rush);
                    break;
                }
                if (delta.magnitude > config.reach - .25f)
                {
                    animator.speed = 0.92f;
                    Play("Walk_F");
                    body.SimpleMove(delta.normalized * config.walkSpeed);
                }
                else
                {
                    var cycle = PhaseTwo ? Second : First;
                    CurrentMove = cycle[sequence++ % cycle.Length];
                    if (CurrentMove == Move.Grab && grabCooldownRemaining > 0f)
                        CurrentMove = cycle[sequence++ % cycle.Length];
                    lastRushAllowed = CurrentMove != Move.Rush;
                    swing = 0;
                    Windup();
                }
                break;

            case Mode.Windup:
                body.SimpleMove(Vector3.zero);
                if (CurrentMove == Move.Grab)
                {
                    UpdateGrabWindup(dt);
                    break;
                }
                float progress = Mathf.Clamp01(1f - timer / Mathf.Max(0.01f, duration));
                if (!trailStarted && timer <= .14f)
                {
                    trailStarted = true;
                    StartSwingTrail();
                }
                if (progress < (CurrentMove == Move.Rush ? .55f : .62f) && CurrentMove != Move.Eruption)
                {
                    var face = Offset;
                    if (face.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 260f * dt);
                    }
                }
                if (CurrentMove == Move.Eruption) effects.Telegraph(config.eruptionRadius, progress);
                else warning.UpdateVisual(true, progress, Hit.low, Camera.main);
                if (CurrentMove == Move.Rush && !chargeLocked && progress >= .55f)
                {
                    chargeDirection = Offset.sqrMagnitude > .001f ? Offset.normalized : transform.forward;
                    chargeLocked = true;
                    transform.rotation = Quaternion.LookRotation(chargeDirection);
                }
                if (timer <= 0)
                {
                    if (CurrentMove == Move.Rush) BeginCharge();
                    else Impact();
                }
                break;

            case Mode.Charging:
                Charge(dt);
                break;

            case Mode.GrabLunge:
                GrabLunge(dt);
                break;

            case Mode.GrabCinematic:
                // The director owns unscaled timing and the paired animations until EndGrab.
                break;

            case Mode.Awakening:
                body.SimpleMove(Vector3.zero);
                if (timer <= 0)
                {
                    CompletePhaseTwoAwakening();
                }
                break;

            case Mode.Recovery:
            case Mode.Staggered:
                body.SimpleMove(Vector3.zero);
                if (timer <= 0)
                {
                    if (State == Mode.Staggered) Structure = 0;
                    animator.speed = 1f;
                    State = Mode.Approach;
                }
                break;
        }
    }

    private void UpdateEmissionVisuals(float dt)
    {
        if (hitFlashTimer > 0f) hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);

        if (phaseLight && PhaseTwo && State != Mode.Dead)
        {
            phaseLight.enabled = true;
            phaseLight.intensity = (3.8f + 1.1f * Mathf.Sin(Time.unscaledTime * 5.5f)) * CinematicEmissionMultiplier;
        }

        if (bossMaterials == null || bossMaterials.Length == 0) return;

        Color basePhaseGlow = PhaseTwo && State != Mode.Dead
            ? new Color(3.2f, 0.52f, 0.045f) * (0.88f + 0.16f * Mathf.Sin(Time.unscaledTime * 4.5f))
            : Color.black;

        Color targetEmission = basePhaseGlow;
        if (hitFlashTimer > 0f)
        {
            float strength = Mathf.Clamp01(hitFlashTimer / 0.22f);
            targetEmission = Color.Lerp(basePhaseGlow, hitFlashColor, strength);
        }

        for (int i = 0; i < bossMaterials.Length; i++)
        {
            var mat = bossMaterials[i];
            if (!mat || !mat.HasProperty(EmissionColorId)) continue;

            if (PhaseTwo && crackEmissionMap && mat.HasProperty(EmissionMapId) && mat.GetTexture(EmissionMapId) != crackEmissionMap)
            {
                mat.SetTexture(EmissionMapId, crackEmissionMap);
            }

            // Keep _EMISSION permanently enabled so Standalone never swaps to a stripped variant in Phase 2.
            mat.SetColor(EmissionColorId, targetEmission.maxColorComponent > 0.01f
                ? targetEmission * CinematicEmissionMultiplier
                : Color.black);
        }
    }

    private void TriggerHitFlash(Color color, float durationSeconds = 0.20f)
    {
        hitFlashColor = color;
        hitFlashTimer = durationSeconds;
    }

    private bool trailStarted;

    private void StartSwingTrail()
    {
        if (swingEffect && (CurrentMove == Move.Slam || CurrentMove == Move.Sweep || CurrentMove == Move.Mixup))
        {
            var bone = animator.GetBoneTransform(Hit.low ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand);
            if (bone)
            {
                var arc = Instantiate(swingEffect, bone.position, transform.rotation);
                arc.transform.SetParent(bone, true);
                Destroy(arc, .55f);
            }
        }
    }

    private void Windup()
    {
        trailStarted = false;
        chargeLocked = false;
        chargeDirection = Vector3.zero;
        State = Mode.Windup;
        if (CurrentMove == Move.Grab)
        {
            duration = timer = Mathf.Max(.01f, config.grabWindup);
            grabCooldownRemaining = Mathf.Max(0f, config.grabCooldown);
            grabDirectionLocked = false;
            grabDirection = transform.forward;
            if (animator) animator.speed = 1f;
            Play("Fight_Idle", true);
            warning.UpdateVisual(true, 0f, false, Camera.main, unblockable: true);
            OnGrabWindup?.Invoke();
            return;
        }
        duration = timer = CurrentMove == Move.Rush ? .65f : Hit.delay / (PhaseTwo && CurrentMove != Move.Eruption ? config.phaseTwoSpeed : 1f);
        animator.speed = PhaseTwo ? config.phaseTwoSpeed : 1f;
        Play(Hit.clip, true);
        if (CurrentMove == Move.Eruption)
        {
            effects.Telegraph(config.eruptionRadius, 0);
            sounds.OnAoECharge.Invoke();
        }
        else
        {
            warning.UpdateVisual(true, 0, Hit.low, Camera.main);
        }
    }

    public void ForceMove(Move move)
    {
        if (State == Mode.Dead || State == Mode.Awakening || State == Mode.GrabCinematic || CinematicPaused) return;
        CurrentMove = move;
        swing = 0;
        lastRushAllowed = move != Move.Rush;
        Windup();
    }

    private void UpdateGrabWindup(float dt)
    {
        float progress = Mathf.Clamp01(1f - timer / Mathf.Max(.01f, duration));
        if (!grabDirectionLocked)
        {
            Vector3 direction = Offset;
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 420f * dt);
            if (progress >= .60f)
            {
                grabDirection = direction.sqrMagnitude > .001f ? direction.normalized : transform.forward;
                grabDirectionLocked = true;
                transform.rotation = Quaternion.LookRotation(grabDirection);
            }
        }
        warning.UpdateVisual(true, progress, false, Camera.main, unblockable: true);
        if (timer > 0f) return;
        State = Mode.GrabLunge;
        timer = Mathf.Max(.01f, config.grabLungeDuration);
        ClearWarnings();
        if (animator) animator.speed = 1f;
        Play("Grab_Start", true);
    }

    private void GrabLunge(float dt)
    {
        float travel = Mathf.Max(0f, config.grabLungeSpeed) * Mathf.Min(dt, Mathf.Max(0f, timer + dt));
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .25f));
        for (int step = 0; step <= steps; step++)
        {
            if (Offset.sqrMagnitude <= config.grabRadius * config.grabRadius)
            {
                // A successful dodge/active weave commits this lunge to a whiff. Guard is
                // deliberately absent: neither a held block nor a timed parry can stop it.
                if (player.CanEvadeGrab)
                {
                    Recover(.95f);
                    return;
                }
                State = Mode.GrabCinematic;
                var director = GetComponent<BossCinematicDirector>();
                if (!director) director = FindAnyObjectByType<BossCinematicDirector>();
                if (!director || !director.PlayGrabSequence()) EndGrab(.95f);
                return;
            }
            if (timer <= 0f || Mathf.Abs(transform.position.x) > 10.2f || Mathf.Abs(transform.position.z) > 10.2f)
            {
                Recover(.95f);
                return;
            }
            if (step < steps)
                body.Move(grabDirection * (travel / steps) + Vector3.down * (9.81f * dt / steps));
        }
        if (embers) embers.Emit(2);
    }

    public void EndGrab(float recovery = .75f)
    {
        CinematicPaused = false;
        if (State == Mode.Dead) return;
        Recover(Mathf.Max(0f, recovery));
        // The director changes Animator states directly, bypassing this component's clip cache.
        Play("Fight_Idle", true);
    }

    private void BeginCharge()
    {
        if (!chargeLocked) chargeDirection = Offset.sqrMagnitude > .001f ? Offset.normalized : transform.forward;
        State = Mode.Charging;
        timer = .68f;
        chargeHitPlayer = false;
        ClearWarnings();
        transform.rotation = Quaternion.LookRotation(chargeDirection);
        animator.speed = 1.35f;
        Play("Run_F", true);
        sounds.OnSwing.Invoke();
    }

    private void Charge(float dt)
    {
        // Sweep in short steps so a low frame rate cannot tunnel through the pillar/player lane.
        float travel = 14.5f * Mathf.Min(dt, Mathf.Max(0, timer + dt));
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .35f));
        for (int step = 0; step < steps; step++)
        {
            foreach (var pillar in pillars)
            {
                if (!pillar || pillar.IsBroken || !pillar.isActiveAndEnabled) continue;
                if (Vector3.ProjectOnPlane(pillar.transform.position - transform.position, Vector3.up).sqrMagnitude > 1.35f * 1.35f) continue;
                if (pillar.TryShatter(chargeDirection))
                {
                    EnterStagger(2.5f, 1.5f);
                    cam?.AddImpactShake(.28f, .24f);
                }
                return;
            }
            if (!chargeHitPlayer && Offset.sqrMagnitude <= 1.45f * 1.45f)
            {
                chargeHitPlayer = true;
                player.ReceiveEnemyAttack(transform, Hit.force, this, AttackHeight.HighMid, Hit.damage);
                if (State != Mode.Charging || (health && health.IsDead)) return;
            }
            if (Mathf.Abs(transform.position.x) > 11.5f || Mathf.Abs(transform.position.z) > 11.5f || timer <= 0)
            {
                Recover(.95f);
                return;
            }
            body.Move(chargeDirection * (travel / steps) + Vector3.down * (9.81f * dt / steps));
        }
        if (embers) embers.Emit(2);
    }

    private void Impact()
    {
        if (slamEffect && (CurrentMove == Move.Eruption || CurrentMove == Move.Slam))
        {
            effects.Clear();
            var impact = Instantiate(slamEffect, transform.position + Vector3.up * .08f, Quaternion.identity);
            float radius = CurrentMove == Move.Eruption ? config.eruptionRadius : 2.8f;
            impact.transform.localScale *= radius / 2.7f;
            Destroy(impact, 2.65f);
        }
        warning.UpdateVisual(false, 0, false, null);
        if (CurrentMove == Move.Eruption)
        {
            if (!slamEffect) effects.Burst(config.eruptionRadius, 70);
            if (cam) cam.AddImpactShake(0.35f, 0.26f);
            sounds.OnAoEExplode.Invoke();
            if (Offset.magnitude <= config.eruptionRadius)
            {
                player.ReceiveUnblockableAoE(transform.position, Hit.damage, Hit.force);
            }
        }
        else
        {
            bool slam = CurrentMove == Move.Slam;
            if (slam)
            {
                if (!slamEffect) effects.Burst(2.8f, 38);
                if (cam) cam.AddImpactShake(0.22f, 0.16f);
                sounds.OnSlamImpact.Invoke();
            }
            sounds.OnSwing.Invoke();
            if (Offset.magnitude <= (slam ? 2.8f : config.reach + .3f) && (slam || Vector3.Dot(transform.forward, Offset.normalized) > .15f))
            {
                player.ReceiveEnemyAttack(transform, Hit.force, this, Hit.low ? AttackHeight.Low : AttackHeight.HighMid, Hit.damage);
            }
        }

        if (State != Mode.Windup) return; // A successful parry or avoid can interrupt synchronously.
        if (++swing < Patterns[(int)CurrentMove].Length) Windup();
        else Recover(CurrentMove == Move.Eruption ? 1.45f : .95f);
    }

    private void Recover(float seconds)
    {
        warning.UpdateVisual(false, 0, false, null);
        State = Mode.Recovery;
        SifuCombatVFX.SetDizzyState(transform, false);
        timer = seconds;
        animator.speed = 1f;
        Play("Fight_Idle");
    }

    public void TakeHit(Vector3 direction, float force) => TakeCombatHit(direction, force, 28, 10, false, false);

    public void TakeCombatHit(Vector3 direction, float force, float hpDamage, float structureDamage, bool isHeavy, bool isAvoidCounter, bool isCritCounter = false)
    {
        if (!CanReceiveCombatHit) return;

        float bonus = isCritCounter ? 1.6f : isAvoidCounter ? 1.25f : 1f;
        HP = Mathf.Max(0, HP - Mathf.Max(0, hpDamage) * bonus * (State == Mode.Staggered ? staggerVulnerability : 1f));
        if (hitEffect)
        {
            var rotation = direction.sqrMagnitude > .001f ? Quaternion.LookRotation(direction) : transform.rotation;
            Destroy(Instantiate(hitEffect, transform.position + Vector3.up * 1.35f - rotation * Vector3.forward * .32f, rotation), .9f);
        }
        else effects.EmitBurst(isHeavy ? 18 : 8, 0.45f);

        if (HP <= 0)
        {
            State = Mode.Dead;
            SifuCombatVFX.SetDizzyState(transform, false);
            if (activeAura) Destroy(activeAura);
            ClearWarnings();
            if (embers) embers.Stop();
            if (phaseLight) phaseLight.enabled = false;
            effects.Burst(3.5f, 75);
            if (cam) cam.AddImpactShake(0.28f, 0.24f);
            animator.speed = 0.35f;
            Play("Hit_B", true);
            // Slight fallen tilt so Boss visibly collapses rather than standing rigid behind Victory UI
            if (animator) animator.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            sounds.OnDefeat.Invoke();
            OnBossDefeatedImpact?.Invoke();
            Defeated?.Invoke();
            return;
        }

        if (!PhaseTwo && HP <= config.maxHP * .5f)
        {
            PhaseTwo = true;
            if (auraEffect) activeAura = Instantiate(auraEffect, transform);
            State = Mode.Awakening;
            ClearWarnings();
            sequence = 0;
            lastRushAllowed = true;
            timer = .95f;
            Structure = 0;
            animator.speed = 1f;
            Play("super blast", true);
            if (embers) embers.Play();
            if (phaseLight) phaseLight.enabled = true;
            effects.EmitBurst(45, 0.9f);
            if (cam) cam.AddImpactShake(0.24f, 0.22f);
            sounds.OnRoar.Invoke();
            sounds.OnPhase2.Invoke();
            Banner?.Invoke("bossPhase");
            OnPhaseTwoAwakeningStart?.Invoke();
            return;
        }

        if (State == Mode.Staggered) return;
        AddStructure(structureDamage * (isAvoidCounter ? 1.25f : 1f));
        if (State == Mode.Staggered) return;

        if (State == Mode.Windup && !PhaseTwo && CurrentMove == Move.Haymaker && swing == 0)
        {
            Recover(.9f);
            Play("Hit_F", true);
        }
    }

    private void ClearWarnings()
    {
        if (effects) effects.Clear();
        warning?.UpdateVisual(false, 0, false, null);
    }

    private void AddStructure(float damage)
    {
        sinceDamage = 0;
        Structure = Mathf.Clamp(Structure + damage, 0, config.maxStructure);
        if (Structure < config.maxStructure) return;

        EnterStagger(config.breakDuration, config.vulnerability);
    }

    private void EnterStagger(float seconds, float vulnerability)
    {
        State = Mode.Staggered;
        Structure = config.maxStructure;
        sinceDamage = 0;
        staggerVulnerability = vulnerability;
        ClearWarnings();
        timer = seconds;
        animator.speed = 0.45f;
        SifuCombatVFX.PlayDizzyImpact(transform);
        SifuCombatVFX.SetDizzyState(transform, true);
        effects.EmitBurst(32, 0.6f);
        if (cam) cam.AddImpactShake(0.20f, 0.16f);
        Play("Hit_B", true);
        sounds.OnStructureBreak.Invoke();
        Banner?.Invoke("bossBreak");
        OnStructureBreak?.Invoke();
    }

    public void TakeParryStagger(Vector3 direction)
    {
        if (CinematicPaused || CurrentMove == Move.Grab || (State != Mode.Windup && State != Mode.Charging)) return;
        AddStructure(CurrentMove == Move.Slam ? 38 : 28);
        if (State != Mode.Staggered)
        {
            Recover(.95f);
            SifuCombatVFX.PlayDizzyImpact(transform);
            if (!(player && player.parryEffect))
            {
                effects.EmitBurst(20, .5f);
            }
            Play("Hit_F", true);
        }
    }

    private float tempoSlowTimer;
    private float tempoSlowMultiplier = 1f;
    public bool IsTempoSlowed => tempoSlowTimer > 0f;
    public float TempoSlowMultiplier => tempoSlowTimer > 0f ? tempoSlowMultiplier : 1f;

    public void ApplyBonusStructureDamage(float amount, Vector3 pushDirection)
    {
        if (!CanReceiveCombatHit || State == Mode.Staggered || amount <= 0f) return;
        AddStructure(amount);
    }

    public void ApplyTempoSlow(float speedMultiplier, float duration)
    {
        if (State == Mode.Dead || duration <= 0f) return;
        tempoSlowMultiplier = Mathf.Clamp(speedMultiplier, 0.25f, 1f);
        tempoSlowTimer = Mathf.Max(tempoSlowTimer, duration);
        if (animator && (State == Mode.Windup || State == Mode.Charging || State == Mode.Approach))
        {
            float baseSpd = PhaseTwo ? config.phaseTwoSpeed : 1f;
            animator.speed = Mathf.Min(animator.speed, baseSpd * tempoSlowMultiplier);
        }
        TriggerHitFlash(new Color(0.22f, 0.72f, 0.96f), Mathf.Min(0.4f, duration));
    }

    public void OpenCounterPunishWindow(float seconds)
    {
        if (State == Mode.Windup || State == Mode.Charging) Recover(Mathf.Max(.9f, seconds));
    }

    private void OnDestroy() => warning?.Dispose();
}
