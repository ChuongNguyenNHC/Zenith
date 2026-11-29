using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(BossAudioHooks))]
public sealed class LavaBossController : MonoBehaviour, IBossDamageable, IEnemyAttackSource
{
    public enum Mode { Approach, Windup, Recovery, Awakening, Staggered, Dead }
    public enum Move { Haymaker, Sweep, Slam, Rush, Mixup, Eruption }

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
    private bool rushing;
    private bool lastRushAllowed = true;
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
        new[] { new Strike("jumping uppercut", .52f, 22, 7.5f) },
        new[] { new Strike("Atk_P_1", .42f, 16, 5.5f), new Strike("spinning elbow", .32f, 18, 5.5f), new Strike("front sweep", .48f, 22, 6.5f, true) },
        new[] { new Strike("super blast", 1.15f, 34, 10) }
    };

    private Strike Hit => Patterns[(int)CurrentMove][swing];
    private static readonly Move[] First = { Move.Haymaker, Move.Sweep, Move.Slam };
    private static readonly Move[] Second = { Move.Eruption, Move.Mixup, Move.Slam, Move.Sweep, Move.Haymaker };
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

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
        var list = new System.Collections.Generic.List<Material>();
        foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            foreach (var mat in r.materials)
            {
                if (mat) list.Add(mat);
            }
        }
        bossMaterials = list.ToArray();
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        if (player) health = player.GetComponent<PlayerHealth>();
        cam = FindAnyObjectByType<ThirdPersonCamera>();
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

        float dt = Time.deltaTime;
        sinceDamage += dt;
        if (sinceDamage > config.regenDelay && State != Mode.Staggered)
        {
            Structure = Mathf.Max(0, Structure - config.structureRegen * dt);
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
                if (delta.magnitude > 6.5f && lastRushAllowed) rushing = true;
                if (delta.magnitude > config.reach - .25f)
                {
                    animator.speed = rushing ? 1.0f : 0.92f;
                    Play(rushing ? "Run_F" : "Walk_F");
                    body.SimpleMove(delta.normalized * (rushing ? config.rushSpeed : config.walkSpeed));
                }
                else
                {
                    var cycle = PhaseTwo ? Second : First;
                    CurrentMove = rushing ? Move.Rush : cycle[sequence++ % cycle.Length];
                    lastRushAllowed = CurrentMove != Move.Rush;
                    rushing = false;
                    swing = 0;
                    Windup();
                }
                break;

            case Mode.Windup:
                body.SimpleMove(Vector3.zero);
                float progress = Mathf.Clamp01(1f - timer / Mathf.Max(0.01f, duration));
                if (!trailStarted && timer <= .14f)
                {
                    trailStarted = true;
                    StartSwingTrail();
                }
                if (progress < 0.62f && CurrentMove != Move.Eruption)
                {
                    var face = Offset;
                    if (face.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 260f * dt);
                    }
                }
                if (CurrentMove == Move.Eruption) effects.Telegraph(config.eruptionRadius, progress);
                else warning.UpdateVisual(true, progress, Hit.low, Camera.main);
                if (timer <= 0) Impact();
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
        bool useCrackMask = PhaseTwo && crackEmissionMap != null && hitFlashTimer <= 0f;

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

            if (targetEmission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, targetEmission * CinematicEmissionMultiplier);
            }
            else if (!useCrackMask)
            {
                mat.SetColor(EmissionColorId, Color.black);
                mat.DisableKeyword("_EMISSION");
            }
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
        State = Mode.Windup;
        duration = timer = Hit.delay / (PhaseTwo && CurrentMove != Move.Eruption ? config.phaseTwoSpeed : 1f);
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
        timer = seconds;
        animator.speed = 1f;
        Play("Fight_Idle");
    }

    public void TakeHit(Vector3 direction, float force) => TakeCombatHit(direction, force, 28, 10, false, false);

    public void TakeCombatHit(Vector3 direction, float force, float hpDamage, float structureDamage, bool isHeavy, bool isAvoidCounter)
    {
        if (CinematicPaused || State == Mode.Dead || State == Mode.Awakening || (health && health.IsDead)) return;

        float bonus = isAvoidCounter ? 1.25f : 1f;
        HP = Mathf.Max(0, HP - Mathf.Max(0, hpDamage) * bonus * (State == Mode.Staggered ? config.vulnerability : 1f));
        TriggerHitFlash(new Color(1.6f, 0.24f, 0.10f), 0.16f);
        if (hitEffect)
        {
            var rotation = direction.sqrMagnitude > .001f ? Quaternion.LookRotation(direction) : transform.rotation;
            Destroy(Instantiate(hitEffect, transform.position + Vector3.up * 1.35f - rotation * Vector3.forward * .32f, rotation), .9f);
        }
        else effects.EmitBurst(isHeavy ? 18 : 8, 0.45f);

        if (HP <= 0)
        {
            State = Mode.Dead;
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
        AddStructure(structureDamage * bonus);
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

        State = Mode.Staggered;
        ClearWarnings();
        timer = config.breakDuration;
        animator.speed = 0.45f;
        TriggerHitFlash(new Color(2.4f, 1.6f, 0.35f), 0.35f);
        effects.EmitBurst(32, 0.6f);
        if (cam) cam.AddImpactShake(0.20f, 0.16f);
        Play("Hit_B", true);
        sounds.OnStructureBreak.Invoke();
        Banner?.Invoke("bossBreak");
        OnStructureBreak?.Invoke();
    }

    public void TakeParryStagger(Vector3 direction)
    {
        if (CinematicPaused || State != Mode.Windup) return;
        AddStructure(CurrentMove == Move.Slam ? 38 : 28);
        if (State != Mode.Staggered)
        {
            Recover(.95f);
            if (player && player.parryEffect)
                TriggerHitFlash(new Color(.32f, .12f, .018f), .12f);
            else
            {
                TriggerHitFlash(new Color(2.2f, 1.5f, .3f), .24f);
                effects.EmitBurst(20, .5f);
            }
            Play("Hit_F", true);
        }
    }

    public void OpenCounterPunishWindow(float seconds)
    {
        if (State == Mode.Windup) Recover(Mathf.Max(.9f, seconds));
    }

    private void OnDestroy() => warning?.Dispose();
}
