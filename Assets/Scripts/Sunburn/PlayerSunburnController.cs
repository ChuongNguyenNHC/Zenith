using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Authoritative player-only Sunburn (Liet Nhat) combat heat state machine.
/// Attached ONLY to the Player in Sunburn-enabled stages (Stage 2 Gym & Stage 2 Sunburn Ridge).
/// Strictly never applied to enemies.
/// </summary>
[RequireComponent(typeof(SunExposureSensor))]
public sealed class PlayerSunburnController : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private SunburnConfig config = default;
    [SerializeField] private bool sunburnActive = true;
    [SerializeField] private bool enableDiegeticVfx = true;

    public SunburnConfig Config => config;
    public bool IsActive => sunburnActive && isActiveAndEnabled;
    public float SunburnValue { get; private set; }
    public float MaxSunburn => Mathf.Max(1f, config.maxSunburn);
    public float SunburnNormalized => Mathf.Clamp01(SunburnValue / MaxSunburn);
    public SunburnTier CurrentTier { get; private set; } = SunburnTier.Stable;

    public bool IsExposedToSun => sensor != null && sensor.IsExposedToSun;
    public bool IsCooled => cooledTimer > 0f;
    public float CooledTimeRemaining => cooledTimer;
    public float CooledDurationMax => cooledDurationMax;
    public float SunburnedTimeRemaining => sunburnedTimer;
    public float HeatPauseTimeRemaining => heatPauseTimer;
    public float EffectiveExposureMultiplier => ComputeExternalMultiplier();
    public SunExposureSensor Sensor => sensor;

    public float DamageMultiplier => IsActive && CurrentTier == SunburnTier.ScorchedEdge
        ? config.scorchedDamageMultiplier
        : 1.0f;

    public float PostureBreakMultiplier => IsActive && CurrentTier == SunburnTier.ScorchedEdge
        ? config.scorchedPostureMultiplier
        : 1.0f;

    public float StructureRecoveryMultiplier
    {
        get
        {
            if (!IsActive) return 1.0f;
            if (CurrentTier == SunburnTier.Sunburned) return 0.0f;
            if (CurrentTier == SunburnTier.ScorchedEdge) return config.scorchedStructureRegenMultiplier;
            return 1.0f;
        }
    }

    public event Action<SunburnTier, SunburnTier> OnTierChanged;
    public event Action<float> OnSunburnChanged;
    public event Action<bool> OnExposureChanged;
    public event Action<float> OnCooledApplied;

    private SunExposureSensor sensor;
    private PlayerHealth playerHealth;
    private PlayerController playerController;

    private float cooledTimer;
    private float cooledDurationMax = 4.0f;
    private float sunburnedTimer;
    private float heatPauseTimer;
    private readonly Dictionary<string, float> externalMultipliers = new Dictionary<string, float>(StringComparer.Ordinal);

    // Lightweight diegetic heat shimmer aura (reuses Ink & Ember URP shaders when available)
    private ParticleSystem scorchParticles;
    private ParticleSystem coolSteamParticles;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    private void Awake()
    {
        EnsureConfigDefaults();
        sensor = GetComponent<SunExposureSensor>();
        if (sensor == null) sensor = gameObject.AddComponent<SunExposureSensor>();
        playerHealth = GetComponent<PlayerHealth>();
        playerController = GetComponent<PlayerController>();

        if (enableDiegeticVfx)
        {
            BuildDiegeticHeatVfx();
        }
    }

    private void OnEnable()
    {
        EnsureConfigDefaults();
        if (sensor != null)
        {
            sensor.OnExposureChanged += HandleExposureChanged;
        }
    }

    private void OnDisable()
    {
        if (sensor != null)
        {
            sensor.OnExposureChanged -= HandleExposureChanged;
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedRuntimeAssets.Count; i++)
        {
            if (ownedRuntimeAssets[i] != null)
            {
                Destroy(ownedRuntimeAssets[i]);
            }
        }
        ownedRuntimeAssets.Clear();
    }

    private void EnsureConfigDefaults()
    {
        if (config.maxSunburn <= 0f)
        {
            config = SunburnConfig.Default;
        }
    }

    public void SetSunburnActive(bool active)
    {
        sunburnActive = active;
        if (!active)
        {
            ResetState();
        }
    }

    public void ResetState()
    {
        SunburnValue = 0f;
        cooledTimer = 0f;
        sunburnedTimer = 0f;
        heatPauseTimer = 0f;
        externalMultipliers.Clear();
        SetTier(SunburnTier.Stable);
        OnSunburnChanged?.Invoke(SunburnValue);
        UpdateDiegeticVfx();
    }

    public void SetSunburnForTests(float value, SunburnTier? forceTier = null)
    {
        EnsureConfigDefaults();
        SunburnValue = Mathf.Clamp(value, 0f, MaxSunburn);
        if (forceTier.HasValue)
        {
            if (forceTier.Value == SunburnTier.Sunburned)
            {
                SunburnValue = MaxSunburn;
                sunburnedTimer = config.sunburnedDuration;
            }
            SetTier(forceTier.Value);
        }
        else
        {
            ReevaluateTierFromValue();
        }
        OnSunburnChanged?.Invoke(SunburnValue);
        UpdateDiegeticVfx();
    }

    private void Update()
    {
        Step(Time.deltaTime);
    }

    /// <summary>
    /// Deterministic simulation tick (also directly callable from tests without sleeping real seconds).
    /// </summary>
    public void Step(float dt)
    {
        if (!IsActive || dt <= 0f) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (playerController != null && playerController.IsCinematicLocked) return;

        if (cooledTimer > 0f)
        {
            cooledTimer = Mathf.Max(0f, cooledTimer - dt);
        }

        if (heatPauseTimer > 0f)
        {
            heatPauseTimer = Mathf.Max(0f, heatPauseTimer - dt);
        }

        bool exposed = IsExposedToSun;
        bool ironSkinShieldsSun = playerController != null && playerController.IsIronSkinActive;

        if (CurrentTier == SunburnTier.Sunburned)
        {
            sunburnedTimer -= dt;

            // Non-lethal heat burn: never kills below config.sunburnedMinHpFloor (1 HP)
            if (playerHealth != null && !ironSkinShieldsSun)
            {
                playerHealth.ApplyHeatBurnDamage(config.sunburnedHpBurnPerSecond * dt, config.sunburnedMinHpFloor);
            }

            // Stepping into shade still accelerates exiting Sunburned cleanly
            if (!exposed)
            {
                sunburnedTimer -= dt * 0.65f;
            }

            if (sunburnedTimer <= 0f)
            {
                sunburnedTimer = 0f;
                SunburnValue = Mathf.Min(SunburnValue, config.sunburnedExitValue);
                ReevaluateTierFromValue();
                OnSunburnChanged?.Invoke(SunburnValue);
            }

            UpdateDiegeticVfx();
            return;
        }

        float previousValue = SunburnValue;

        if (exposed)
        {
            if (!IsCooled && heatPauseTimer <= 0f && !ironSkinShieldsSun)
            {
                float mul = ComputeExternalMultiplier();
                SunburnValue = Mathf.Min(MaxSunburn, SunburnValue + config.baseSunGainPerSecond * mul * dt);
            }
        }
        else
        {
            if (SunburnValue > 0f)
            {
                SunburnValue = Mathf.Max(0f, SunburnValue - config.shadeCoolPerSecond * dt);
            }
        }

        if (!Mathf.Approximately(SunburnValue, previousValue))
        {
            ReevaluateTierFromValue();
            OnSunburnChanged?.Invoke(SunburnValue);
        }

        UpdateDiegeticVfx();
    }

    // =========================================================================
    // Combat & Consumable Hooks (invoked by PlayerController when present)
    // =========================================================================

    public void NotifyPerfectParry()
    {
        if (!IsActive) return;
        ApplySkillCooling(config.parryCoolAmount, config.skillPauseDuration);
    }

    public void NotifyPerfectAvoid()
    {
        if (!IsActive) return;
        ApplySkillCooling(config.avoidCoolAmount, config.skillPauseDuration);
    }

    public void NotifyPassiveBlock()
    {
        if (!IsActive) return;
        if (!IsExposedToSun || IsCooled) return;
        AddDirectHeat(config.passiveBlockSunPenalty);
    }

    public void NotifyConsumableUsed(int slotIndex)
    {
        if (!IsActive) return;
        switch (slotIndex)
        {
            case 0: // Herbal Poultice
                ApplyCooling(config.herbalPoulticeCoolAmount, 0f);
                break;
            case 1: // Focus Tea
                ApplyCooling(0f, config.focusTeaCooledDuration);
                break;
            case 2: // Iron Skin Tonic: pauses solar gain while active (also checked via IsIronSkinActive)
                heatPauseTimer = Mathf.Max(heatPauseTimer, PlayerController.IronSkinDuration);
                break;
        }
    }

    // =========================================================================
    // Provider Boundary API for sunburn-env-mechanics & sunburn-world-map
    // =========================================================================

    public void ApplyCooling(float amount, float cooledDurationSec = 0f)
    {
        if (!IsActive) return;
        bool changed = false;

        if (amount > 0f)
        {
            float prev = SunburnValue;
            SunburnValue = Mathf.Max(0f, SunburnValue - amount);
            if (CurrentTier == SunburnTier.Sunburned && SunburnValue < MaxSunburn - 0.1f)
            {
                sunburnedTimer = 0f;
            }
            changed = !Mathf.Approximately(prev, SunburnValue);
        }

        if (cooledDurationSec > 0f)
        {
            cooledDurationMax = Mathf.Max(cooledDurationMax, cooledDurationSec);
            cooledTimer = Mathf.Max(cooledTimer, cooledDurationSec);
            if (CurrentTier == SunburnTier.Sunburned && amount >= 25f)
            {
                sunburnedTimer = 0f;
            }
        }

        if (changed)
        {
            ReevaluateTierFromValue();
            OnSunburnChanged?.Invoke(SunburnValue);
        }

        if (amount > 0f || cooledDurationSec > 0f)
        {
            OnCooledApplied?.Invoke(amount);
            PlayCoolSteamBurst();
            UpdateDiegeticVfx();
        }
    }

    public void AddDirectHeat(float amount)
    {
        if (!IsActive || amount <= 0f) return;
        if (IsCooled) return;
        if (playerController != null && playerController.IsIronSkinActive) return;

        float prev = SunburnValue;
        SunburnValue = Mathf.Min(MaxSunburn, SunburnValue + amount);
        if (!Mathf.Approximately(prev, SunburnValue))
        {
            ReevaluateTierFromValue();
            OnSunburnChanged?.Invoke(SunburnValue);
            UpdateDiegeticVfx();
        }
    }

    public void SetExternalExposureMultiplier(string sourceId, float multiplier)
    {
        if (string.IsNullOrEmpty(sourceId)) return;
        externalMultipliers[sourceId] = Mathf.Max(0f, multiplier);
    }

    public void ClearExternalExposureMultiplier(string sourceId)
    {
        if (string.IsNullOrEmpty(sourceId)) return;
        externalMultipliers.Remove(sourceId);
    }

    public void RegisterShadeVolume(object token)
    {
        sensor?.RegisterShadeOverride(token);
    }

    public void UnregisterShadeVolume(object token)
    {
        sensor?.UnregisterShadeOverride(token);
    }

    // =========================================================================
    // Internal State & Diegetic VFX
    // =========================================================================

    private void ApplySkillCooling(float amount, float pauseSec)
    {
        heatPauseTimer = Mathf.Max(heatPauseTimer, pauseSec);
        if (SunburnValue > 0f)
        {
            ApplyCooling(amount, 0f);
        }
    }

    private float ComputeExternalMultiplier()
    {
        float mul = sensor != null ? Mathf.Max(0.01f, sensor.CurrentHotspotMultiplier) : 1f;
        foreach (var kv in externalMultipliers)
        {
            mul *= kv.Value;
        }
        return mul;
    }

    private void ReevaluateTierFromValue()
    {
        if (SunburnValue >= MaxSunburn - 0.001f)
        {
            if (CurrentTier != SunburnTier.Sunburned)
            {
                sunburnedTimer = config.sunburnedDuration;
                SetTier(SunburnTier.Sunburned);
            }
            return;
        }

        if (CurrentTier == SunburnTier.Sunburned && sunburnedTimer > 0f)
        {
            return;
        }

        SunburnTier next = SunburnValue >= config.scorchedThreshold
            ? SunburnTier.ScorchedEdge
            : SunburnTier.Stable;
        SetTier(next);
    }

    private void SetTier(SunburnTier next)
    {
        if (CurrentTier == next) return;
        SunburnTier prev = CurrentTier;
        CurrentTier = next;
        OnTierChanged?.Invoke(prev, next);
    }

    private void HandleExposureChanged(bool exposed)
    {
        OnExposureChanged?.Invoke(exposed);
    }

    private void BuildDiegeticHeatVfx()
    {
        Shader particleShader = Shader.Find("Zenith/VFX/ErosionFire");
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null) particleShader = Shader.Find("Sprites/Default");

        // Rising heat ember/shimmer wisps around player shoulders in Scorched Edge / Sunburned
        var heatGo = new GameObject("SunburnHeatVFX");
        heatGo.transform.SetParent(transform, false);
        heatGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        scorchParticles = heatGo.AddComponent<ParticleSystem>();
        scorchParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = scorchParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new Color(1.0f, 0.62f, 0.16f, 0.72f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var em = scorchParticles.emission;
        em.rateOverTime = 0f;
        var shape = scorchParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.42f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var rend = heatGo.GetComponent<ParticleSystemRenderer>();
        if (particleShader != null)
        {
            var mat = new Material(particleShader);
            mat.color = new Color(1.0f, 0.56f, 0.14f, 0.8f);
            rend.sharedMaterial = mat;
            ownedRuntimeAssets.Add(mat);
        }

        // Cool jade-mist steam burst when water/parry/item cools Sunburn
        var coolGo = new GameObject("SunburnCoolSteamVFX");
        coolGo.transform.SetParent(transform, false);
        coolGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
        coolSteamParticles = coolGo.AddComponent<ParticleSystem>();
        coolSteamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var cMain = coolSteamParticles.main;
        cMain.loop = false;
        cMain.playOnAwake = false;
        cMain.duration = 0.55f;
        cMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        cMain.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
        cMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        cMain.startColor = new Color(0.46f, 0.90f, 0.84f, 0.65f);
        cMain.simulationSpace = ParticleSystemSimulationSpace.World;
        var cEm = coolSteamParticles.emission;
        cEm.rateOverTime = 0f;
        cEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
        var cShape = coolSteamParticles.shape;
        cShape.shapeType = ParticleSystemShapeType.Sphere;
        cShape.radius = 0.48f;
        var cRend = coolGo.GetComponent<ParticleSystemRenderer>();
        Shader mistShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (mistShader != null)
        {
            var cMat = new Material(mistShader);
            cMat.color = new Color(0.46f, 0.92f, 0.86f, 0.68f);
            cRend.sharedMaterial = cMat;
            ownedRuntimeAssets.Add(cMat);
        }
    }

    private void UpdateDiegeticVfx()
    {
        if (scorchParticles == null) return;
        var em = scorchParticles.emission;
        var main = scorchParticles.main;

        if (!IsActive || CurrentTier == SunburnTier.Stable)
        {
            em.rateOverTime = 0f;
            if (scorchParticles.isPlaying) scorchParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        if (CurrentTier == SunburnTier.ScorchedEdge)
        {
            em.rateOverTime = 12f;
            main.startColor = new Color(1.0f, 0.72f, 0.22f, 0.72f);
        }
        else // Sunburned
        {
            em.rateOverTime = 26f;
            main.startColor = new Color(1.0f, 0.34f, 0.12f, 0.88f);
        }

        if (!scorchParticles.isPlaying) scorchParticles.Play();
    }

    private void PlayCoolSteamBurst()
    {
        if (coolSteamParticles == null) return;
        coolSteamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        coolSteamParticles.Play();
    }
}
