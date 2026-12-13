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
    public bool IsInWater => activeWaterZones.Count > 0;
    public bool IsCooled => cooledTimer > 0f || activeWaterZones.Count > 0;
    public float CooledTimeRemaining => cooledTimer;
    public float CooledDurationMax => cooledDurationMax;
    public float SunburnedTimeRemaining => sunburnedTimer;
    public float HeatPauseTimeRemaining => heatPauseTimer;
    public float EffectiveExposureMultiplier => ComputeExternalMultiplier();
    public SunExposureSensor Sensor => sensor;
    public int FrostShockwaveTriggerCount { get; private set; }
    public int LastFrostShockwaveHits { get; private set; }
    public SunburnAuraVisualController AuraVisual => auraVisual;
    public ZenithSunburnAudioDriver SunburnAudio => audioDriver;

    public float DamageMultiplier
    {
        get
        {
            if (!IsActive || CurrentTier != SunburnTier.ScorchedEdge) return 1.0f;
            var mods = PlayerInventoryService.GetCombatModifiers();
            return mods.SolarRingTier1ScorchedBoost ? 1.25f : config.scorchedDamageMultiplier;
        }
    }

    public float PostureBreakMultiplier
    {
        get
        {
            if (!IsActive || CurrentTier != SunburnTier.ScorchedEdge) return 1.0f;
            var mods = PlayerInventoryService.GetCombatModifiers();
            return mods.SolarRingTier1ScorchedBoost ? 1.20f : config.scorchedPostureMultiplier;
        }
    }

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
    private readonly HashSet<object> activeWaterZones = new HashSet<object>();

    // Studio-grade diegetic heat VFX (custom URP fiery outline/ember cracks shader + flame wisps + water droplets/cooling sheen + psychoacoustic audio)
    private ParticleSystem scorchParticles;
    private ParticleSystem heatMistParticles;
    private ParticleSystem coolSteamParticles;
    private ParticleSystem cooledAmbientParticles;
    private ParticleSystem waterDripParticles;
    private Light heatRimLight;
    private SunburnAuraVisualController auraVisual;
    private ZenithSunburnAudioDriver audioDriver;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    private void Awake()
    {
        EnsureConfigDefaults();
        sensor = GetComponent<SunExposureSensor>();
        if (sensor == null) sensor = gameObject.AddComponent<SunExposureSensor>();
        playerHealth = GetComponent<PlayerHealth>();
        playerController = GetComponent<PlayerController>();

        audioDriver = GetComponent<ZenithSunburnAudioDriver>() ?? gameObject.AddComponent<ZenithSunburnAudioDriver>();
        audioDriver.EnsureInitialized();

        if (enableDiegeticVfx)
        {
            BuildDiegeticHeatVfx();
            auraVisual = GetComponent<SunburnAuraVisualController>() ?? gameObject.AddComponent<SunburnAuraVisualController>();
            auraVisual.InitializeForPlayer(transform);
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

    public void ResetHeat()
    {
        ResetState();
        heatPauseTimer = 3.0f;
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

            if (exposed)
            {
                // Non-lethal heat burn ONLY while standing in direct sunlight (never burns HP once player reaches shade!)
                if (playerHealth != null && !ironSkinShieldsSun)
                {
                    playerHealth.ApplyHeatBurnDamage(config.sunburnedHpBurnPerSecond * dt, config.sunburnedMinHpFloor);
                }
            }
            else
            {
                // Stepping into shade IMMEDIATELY halts HP burn, cools Sunburn rapidly, and clears Sunburned cleanly!
                sunburnedTimer -= dt * 4.5f;
                SunburnValue = Mathf.Max(0f, SunburnValue - config.shadeCoolPerSecond * 1.85f * dt);
                OnSunburnChanged?.Invoke(SunburnValue);
            }

            if (sunburnedTimer <= 0f || (!exposed && SunburnValue <= config.sunburnedExitValue))
            {
                sunburnedTimer = 0f;
                SunburnValue = Mathf.Min(SunburnValue, config.sunburnedExitValue);
                ReevaluateTierFromValue();
                var exitMods = PlayerInventoryService.GetCombatModifiers();
                if (exitMods.SolarRingTier2SunburnRecovery)
                {
                    cooledDurationMax = Mathf.Max(cooledDurationMax, 3.0f);
                    cooledTimer = Mathf.Max(cooledTimer, 3.0f);
                    playerHealth?.Heal(20f);
                    OnCooledApplied?.Invoke(0f);
                    PlayCoolSteamBurst();
                }
                else if (!exposed)
                {
                    PlayCoolSteamBurst();
                }
                OnSunburnChanged?.Invoke(SunburnValue);
            }

            UpdateDiegeticVfx(dt);
            return;
        }

        float previousValue = SunburnValue;

        if (exposed)
        {
            if (!IsCooled && heatPauseTimer <= 0f && !ironSkinShieldsSun)
            {
                var mods = PlayerInventoryService.GetCombatModifiers();
                float mul = ComputeExternalMultiplier() * mods.SunGainMultiplier;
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

        UpdateDiegeticVfx(dt);
    }

    // =========================================================================
    // Combat & Consumable Hooks (invoked by PlayerController when present)
    // =========================================================================

    public void NotifyPerfectParry()
    {
        if (!IsActive) return;
        var mods = PlayerInventoryService.GetCombatModifiers();
        bool wasScorched = CurrentTier == SunburnTier.ScorchedEdge;
        float coolAmt = config.parryCoolAmount + (mods.JadeFanTier1ParryCool ? 10f : 0f);
        float pauseSec = mods.JadeFanTier1ParryCool ? 2.2f : config.skillPauseDuration;
        ApplySkillCooling(coolAmt, pauseSec);

        if (wasScorched && mods.JadeFanTier2FrostShock)
        {
            TriggerJadeFanFrostShockwave();
        }
    }

    public void NotifyPerfectAvoid()
    {
        if (!IsActive) return;
        var mods = PlayerInventoryService.GetCombatModifiers();
        float coolAmt = config.avoidCoolAmount + (mods.JadeFanTier1ParryCool ? 10f : 0f);
        float pauseSec = mods.JadeFanTier1ParryCool ? 2.2f : config.skillPauseDuration;
        ApplySkillCooling(coolAmt, pauseSec);
    }

    private void TriggerJadeFanFrostShockwave()
    {
        const float radius = 3.5f;
        int hits = 0;
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject go = enemies[i];
            if (!go || !go.activeInHierarchy) continue;
            Vector3 flat = go.transform.position - transform.position;
            flat.y = 0f;
            if (flat.magnitude > radius) continue;

            Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : transform.forward;
            if (go.TryGetComponent(out IBossDamageable combatTarget))
            {
                if (combatTarget is LavaBossController lava && !lava.CanReceiveCombatHit) continue;
                combatTarget.TakeCombatHit(dir, 7.5f, 25f, 28f, true, false, false);
                hits++;
            }
            else if (go.TryGetComponent(out SparringEnemy sparring))
            {
                sparring.TakeHit(dir, 7.5f, false);
                sparring.ApplyBonusStructureDamage(28f, dir);
                hits++;
            }
            else if (go.TryGetComponent(out IDamageable dmg))
            {
                dmg.TakeHit(dir, 7.5f);
                hits++;
            }
        }

        FrostShockwaveTriggerCount++;
        LastFrostShockwaveHits = hits;
        PlayCoolSteamBurst();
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
            if (cooledDurationSec > 0f)
            {
                auraVisual?.TriggerCoolReliefPulse(cooledDurationSec);
            }
            // Silent diegetic thermal steam evaporation on active cooling (zero repetitive shade SFX spam!)
            PlayCoolSteamBurst();
            UpdateDiegeticVfx();
        }
    }

    public void RegisterWaterZone(object token)
    {
        if (token == null) return;
        activeWaterZones.Add(token);
        cooledDurationMax = Mathf.Max(cooledDurationMax, 3.5f);
        cooledTimer = Mathf.Max(cooledTimer, 3.5f);
        auraVisual?.TriggerCoolReliefPulse(3.5f);
        PlayCoolSteamBurst();
        UpdateDiegeticVfx();
    }

    public void UnregisterWaterZone(object token)
    {
        if (token == null) return;
        activeWaterZones.Remove(token);
        UpdateDiegeticVfx();
    }

    public void ApplyWaterWadingCooling(float amount, float lingerCooledSec)
    {
        if (!IsActive) return;
        bool changed = false;
        if (amount > 0f && SunburnValue > 0f)
        {
            SunburnValue = Mathf.Max(0f, SunburnValue - amount);
            sunburnedTimer = 0f;
            changed = true;
        }
        if (lingerCooledSec > 0f)
        {
            cooledDurationMax = Mathf.Max(cooledDurationMax, lingerCooledSec);
            cooledTimer = Mathf.Max(cooledTimer, lingerCooledSec);
        }
        if (changed)
        {
            ReevaluateTierFromValue();
            OnSunburnChanged?.Invoke(SunburnValue);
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
                var mods = PlayerInventoryService.GetCombatModifiers();
                sunburnedTimer = mods.SolarRingTier2SunburnRecovery
                    ? Mathf.Min(config.sunburnedDuration, 2.5f)
                    : config.sunburnedDuration;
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
        if (next == SunburnTier.Sunburned && IsActive)
        {
            audioDriver?.PlayOverheatSnap();
        }
        OnTierChanged?.Invoke(prev, next);
    }

    private void HandleExposureChanged(bool exposed)
    {
        // Silent, organic AAA shade-relief visual clue: when stepping out of sunlight while heated,
        // solar heat-pressure audio simply drops away to calm stillness and subtle evaporating heat vapor
        // rises briefly off hot shoulders (zero annoying repetitive shade SFX!).
        if (!exposed && IsActive && SunburnValue >= 15f)
        {
            PlayCoolSteamBurst();
        }
        UpdateDiegeticVfx();
        OnExposureChanged?.Invoke(exposed);
    }

    private void BuildDiegeticHeatVfx()
    {
        Shader particleShader = Shader.Find("Zenith/URP/SoftParticle")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Sprites/Default");
        Texture2D emberTex = CreateSoftRadialTexture(64, power: 2.8f, wispy: false);
        Texture2D flameTex = Resources.Load<Texture2D>("SunburnVFX/T_VFX_FlameLick");
        Texture2D mistTex = Resources.Load<Texture2D>("SunburnVFX/T_VFX_CoolMistSwirl");
        if (flameTex == null)
        {
            flameTex = CreateSoftRadialTexture(96, power: 1.65f, wispy: true);
            ownedRuntimeAssets.Add(flameTex);
        }
        if (mistTex == null)
        {
            mistTex = CreateSoftRadialTexture(96, power: 1.55f, wispy: true);
            ownedRuntimeAssets.Add(mistTex);
        }
        ownedRuntimeAssets.Add(emberTex);

        // Layer A: Fine glowing floating ember sparks (additive soft circular sparks — ZERO blocky quads!)
        var heatGo = new GameObject("SunburnEmberSparksVFX");
        heatGo.transform.SetParent(transform, false);
        heatGo.transform.localPosition = new Vector3(0f, 0.92f, 0f);
        scorchParticles = heatGo.AddComponent<ParticleSystem>();
        scorchParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = scorchParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 2.0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.072f);
        main.startColor = new Color(1.0f, 0.78f, 0.34f, 0.92f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;

        var em = scorchParticles.emission;
        em.rateOverTime = 0f;

        var shape = scorchParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 5f;
        shape.radius = 0.36f;
        shape.radiusThickness = 0.55f;
        shape.length = 0.75f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colLife = scorchParticles.colorOverLifetime;
        colLife.enabled = true;
        var emberGrad = new Gradient();
        emberGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.96f, 0.76f), 0f),
                new GradientColorKey(new Color(1.0f, 0.52f, 0.12f), 0.45f),
                new GradientColorKey(new Color(0.86f, 0.16f, 0.06f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.16f),
                new GradientAlphaKey(0.70f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        colLife.color = new ParticleSystem.MinMaxGradient(emberGrad);

        var szLife = scorchParticles.sizeOverLifetime;
        szLife.enabled = true;
        szLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 0.08f)));

        var noise = scorchParticles.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = 0.6f;

        var rend = heatGo.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 1.35f;
        rend.sharedMaterial = CreateSoftParticleMaterial(particleShader, emberTex, Color.white, additive: true);

        // Layer B: Whisper-soft rising thermal mirage wisps around torso/shoulders
        var mistGo = new GameObject("SunburnHeatShimmerVFX");
        mistGo.transform.SetParent(transform, false);
        mistGo.transform.localPosition = new Vector3(0f, 1.02f, 0f);
        heatMistParticles = mistGo.AddComponent<ParticleSystem>();
        heatMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var mMain = heatMistParticles.main;
        mMain.loop = true;
        mMain.playOnAwake = false;
        mMain.duration = 2.0f;
        mMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        mMain.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.64f);
        mMain.startRotation = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);
        mMain.startColor = new Color(1.0f, 0.46f, 0.10f, 0.88f);
        mMain.simulationSpace = ParticleSystemSimulationSpace.World;
        mMain.maxParticles = 44;

        var mEm = heatMistParticles.emission;
        mEm.rateOverTime = 0f;

        var mShape = heatMistParticles.shape;
        mShape.shapeType = ParticleSystemShapeType.Circle;
        mShape.radius = 0.36f;
        mShape.rotation = new Vector3(-90f, 0f, 0f);

        var mCol = heatMistParticles.colorOverLifetime;
        mCol.enabled = true;
        var mistGrad = new Gradient();
        mistGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.88f, 0.42f), 0f),
                new GradientColorKey(new Color(1.0f, 0.36f, 0.06f), 0.52f),
                new GradientColorKey(new Color(0.68f, 0.08f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.76f, 0.22f),
                new GradientAlphaKey(0.48f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        mCol.color = new ParticleSystem.MinMaxGradient(mistGrad);

        var mSz = heatMistParticles.sizeOverLifetime;
        mSz.enabled = true;
        mSz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.30f)));

        var mRend = mistGo.GetComponent<ParticleSystemRenderer>();
        mRend.sharedMaterial = CreateSoftParticleMaterial(particleShader, flameTex, Color.white, additive: false, glowBoost: 2.1f);

        // Layer C: Subtle diegetic ember rim point light around player chest
        var lightGo = new GameObject("SunburnHeatRimLight");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.15f, 0.22f);
        heatRimLight = lightGo.AddComponent<Light>();
        heatRimLight.type = LightType.Point;
        heatRimLight.range = 2.4f;
        heatRimLight.intensity = 0f;
        heatRimLight.color = new Color(1.0f, 0.58f, 0.20f, 1f);
        heatRimLight.shadows = LightShadows.None;

        // Layer D: Subtle, grounded neutral white-silver heat-evaporation steam wisps off hot shoulders
        // when stepping into shade (inspired by BotW / RDR2 / Dune — zero neon-cyan glow slop!)
        var coolGo = new GameObject("SunburnCoolSteamVFX");
        coolGo.transform.SetParent(transform, false);
        coolGo.transform.localPosition = new Vector3(0f, 1.18f, 0f);
        coolSteamParticles = coolGo.AddComponent<ParticleSystem>();
        coolSteamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var cMain = coolSteamParticles.main;
        cMain.loop = false;
        cMain.playOnAwake = false;
        cMain.duration = 0.85f;
        cMain.startLifetime = new ParticleSystem.MinMaxCurve(0.60f, 1.05f);
        cMain.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
        cMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        cMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        cMain.startColor = new Color(0.92f, 0.94f, 0.95f, 0.24f);
        cMain.simulationSpace = ParticleSystemSimulationSpace.World;
        var cEm = coolSteamParticles.emission;
        cEm.rateOverTime = 0f;
        cEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 9) });
        var cShape = coolSteamParticles.shape;
        cShape.shapeType = ParticleSystemShapeType.Cone;
        cShape.angle = 18f;
        cShape.radius = 0.34f;
        cShape.rotation = new Vector3(-90f, 0f, 0f);
        var cCol = coolSteamParticles.colorOverLifetime;
        cCol.enabled = true;
        var steamGrad = new Gradient();
        steamGrad.SetKeys(
            new[] { new GradientColorKey(new Color(0.96f, 0.97f, 0.98f), 0f), new GradientColorKey(new Color(0.76f, 0.82f, 0.85f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.28f, 0.24f), new GradientAlphaKey(0.12f, 0.72f), new GradientAlphaKey(0f, 1f) });
        cCol.color = new ParticleSystem.MinMaxGradient(steamGrad);
        var cSz = coolSteamParticles.sizeOverLifetime;
        cSz.enabled = true;
        cSz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.55f, 1.0f), new Keyframe(1f, 1.40f)));
        var cRend = coolGo.GetComponent<ParticleSystemRenderer>();
        cRend.sharedMaterial = CreateSoftParticleMaterial(particleShader, mistTex, Color.white, additive: false, glowBoost: 0.95f);

        // Layer E: Gentle rising evaporation mist while actively cooling hot body in shade OR drenched by Water Jar
        var cooledAmbGo = new GameObject("SunburnCooledMistAuraVFX");
        cooledAmbGo.transform.SetParent(transform, false);
        cooledAmbGo.transform.localPosition = new Vector3(0f, 1.12f, 0f);
        cooledAmbientParticles = cooledAmbGo.AddComponent<ParticleSystem>();
        cooledAmbientParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var caMain = cooledAmbientParticles.main;
        caMain.loop = true;
        caMain.playOnAwake = false;
        caMain.duration = 2.0f;
        caMain.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
        caMain.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.50f);
        caMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        caMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        caMain.startColor = new Color(0.90f, 0.94f, 0.96f, 0.22f);
        caMain.simulationSpace = ParticleSystemSimulationSpace.World;
        caMain.maxParticles = 18;
        var caEm = cooledAmbientParticles.emission;
        caEm.rateOverTime = 0f;
        var caShape = cooledAmbientParticles.shape;
        caShape.shapeType = ParticleSystemShapeType.Circle;
        caShape.radius = 0.34f;
        caShape.rotation = new Vector3(-90f, 0f, 0f);
        var caCol = cooledAmbientParticles.colorOverLifetime;
        caCol.enabled = true;
        var caGrad = new Gradient();
        caGrad.SetKeys(
            new[] { new GradientColorKey(new Color(0.95f, 0.97f, 0.98f), 0f), new GradientColorKey(new Color(0.74f, 0.84f, 0.88f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.24f, 0.25f), new GradientAlphaKey(0.10f, 0.72f), new GradientAlphaKey(0f, 1f) });
        caCol.color = new ParticleSystem.MinMaxGradient(caGrad);
        var caSz = cooledAmbientParticles.sizeOverLifetime;
        caSz.enabled = true;
        caSz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 1.35f)));
        var caRend = cooledAmbGo.GetComponent<ParticleSystemRenderer>();
        caRend.sharedMaterial = CreateSoftParticleMaterial(particleShader, mistTex, Color.white, additive: false, glowBoost: 0.95f);

        // Layer F: Visible cascading crystal-aqua water droplets shedding off body while IN WATER or COOLED!
        var dripGo = new GameObject("SunburnWaterDripVFX");
        dripGo.transform.SetParent(transform, false);
        dripGo.transform.localPosition = new Vector3(0f, 1.22f, 0f);
        waterDripParticles = dripGo.AddComponent<ParticleSystem>();
        waterDripParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var wdMain = waterDripParticles.main;
        wdMain.loop = true;
        wdMain.playOnAwake = false;
        wdMain.duration = 1.5f;
        wdMain.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
        wdMain.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
        wdMain.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.115f);
        wdMain.gravityModifier = 1.35f;
        wdMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.86f, 0.99f, 1.0f, 0.92f),
            new Color(0.32f, 0.88f, 0.98f, 0.86f));
        wdMain.simulationSpace = ParticleSystemSimulationSpace.World;
        wdMain.maxParticles = 36;
        var wdEm = waterDripParticles.emission;
        wdEm.rateOverTime = 0f;
        var wdShape = waterDripParticles.shape;
        wdShape.shapeType = ParticleSystemShapeType.Sphere;
        wdShape.radius = 0.42f;
        var wdCol = waterDripParticles.colorOverLifetime;
        wdCol.enabled = true;
        var wdGrad = new Gradient();
        wdGrad.SetKeys(
            new[] { new GradientColorKey(new Color(0.92f, 1.0f, 1.0f), 0f), new GradientColorKey(new Color(0.34f, 0.88f, 0.98f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.80f, 0.65f), new GradientAlphaKey(0f, 1f) });
        wdCol.color = new ParticleSystem.MinMaxGradient(wdGrad);
        var wdRend = dripGo.GetComponent<ParticleSystemRenderer>();
        wdRend.renderMode = ParticleSystemRenderMode.Stretch;
        wdRend.lengthScale = 2.4f;
        wdRend.velocityScale = 0.08f;
        Texture2D sparkTex = Resources.Load<Texture2D>("SunburnVFX/FX_Spark") ?? emberTex;
        wdRend.sharedMaterial = CreateSoftParticleMaterial(particleShader, sparkTex, Color.white, additive: false, glowBoost: 1.45f);
    }

    private Material CreateSoftParticleMaterial(Shader shader, Texture2D tex, Color tint, bool additive, float glowBoost = 1.25f)
    {
        if (shader == null) return null;
        var mat = new Material(shader);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        else mat.color = tint;
        if (mat.HasProperty("_GlowBoost")) mat.SetFloat("_GlowBoost", glowBoost);
        if (mat.HasProperty("_EdgeFeather")) mat.SetFloat("_EdgeFeather", 1f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3020;
        ownedRuntimeAssets.Add(mat);
        return mat;
    }

    private static Texture2D CreateSoftRadialTexture(int size, float power, bool wispy)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        float invHalf = 2f / size;

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * invHalf - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * invHalf - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float falloff = Mathf.Pow(Mathf.Clamp01(1f - r), power);
                if (wispy)
                {
                    float n = Mathf.PerlinNoise(nx * 2.4f + 5.1f, ny * 2.4f + 3.7f);
                    falloff *= Mathf.Lerp(0.45f, 1.15f, n);
                }
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private void UpdateDiegeticVfx(float dt = 0.016f)
    {
        float stepDt = dt > 0f ? dt : 0.016f;
        bool exposed = IsExposedToSun;
        bool activelyCoolingInShade = IsActive && !exposed && SunburnValue > 4f;
        bool coolAuraActive = IsActive && (IsCooled || activelyCoolingInShade);

        // 1. Update custom URP HLSL Fiery Outline / Molten Ember Cracks / Water-Cooling Sheen overlay shell
        bool waterCooled = IsCooled || IsInWater;
        auraVisual?.UpdateAura(IsActive, SunburnNormalized, CurrentTier, exposed, waterCooled, stepDt);

        // 2. Update Sound-Designer psychoacoustic continuous solar pressure audio
        audioDriver?.UpdateContinuousHeatAudio(IsActive, SunburnNormalized, CurrentTier, exposed, stepDt);

        // 3. Rising cooling vapor in shade/water + cascading crystal water droplets whenever IN WATER or COOLED!
        bool showVapor = IsActive && (waterCooled || (!exposed && SunburnValue > 12f));
        if (cooledAmbientParticles != null)
        {
            var caEm = cooledAmbientParticles.emission;
            if (showVapor)
            {
                caEm.rateOverTime = waterCooled ? 11.0f : 4.0f;
                if (!cooledAmbientParticles.isPlaying) cooledAmbientParticles.Play();
            }
            else
            {
                caEm.rateOverTime = 0f;
                if (cooledAmbientParticles.isPlaying) cooledAmbientParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        if (waterDripParticles != null)
        {
            var wdEm = waterDripParticles.emission;
            if (IsActive && waterCooled)
            {
                wdEm.rateOverTime = IsInWater ? 22f : 14f;
                if (!waterDripParticles.isPlaying) waterDripParticles.Play();
            }
            else
            {
                wdEm.rateOverTime = 0f;
                if (waterDripParticles.isPlaying) waterDripParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (scorchParticles == null) return;
        var em = scorchParticles.emission;
        var main = scorchParticles.main;

        bool activeHeat = IsActive && CurrentTier != SunburnTier.Stable && exposed && !waterCooled;
        if (!activeHeat)
        {
            em.rateOverTime = 0f;
            if (scorchParticles.isPlaying) scorchParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (heatMistParticles != null)
            {
                var mEm = heatMistParticles.emission;
                mEm.rateOverTime = 0f;
                if (heatMistParticles.isPlaying) heatMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (heatRimLight != null)
            {
                // Subtle refreshing crystal-aqua rim light ONLY while actively in water / drenched; 0 in regular shade
                if (IsActive && waterCooled)
                {
                    heatRimLight.color = new Color(0.42f, 0.90f, 1.0f, 1f);
                    heatRimLight.intensity = IsInWater ? 0.95f : 0.65f;
                }
                else
                {
                    heatRimLight.intensity = 0f;
                }
            }
            return;
        }

        if (CurrentTier == SunburnTier.ScorchedEdge)
        {
            em.rateOverTime = 14f;
            main.startColor = new Color(1.0f, 0.76f, 0.30f, 0.90f);
            if (heatMistParticles != null)
            {
                var mEm = heatMistParticles.emission;
                mEm.rateOverTime = 9f;
                if (!heatMistParticles.isPlaying) heatMistParticles.Play();
            }
            if (heatRimLight != null)
            {
                heatRimLight.color = new Color(1.0f, 0.64f, 0.20f);
                heatRimLight.intensity = 0.85f + 0.18f * Mathf.Sin(Time.time * 7f);
            }
        }
        else // Sunburned
        {
            em.rateOverTime = 28f;
            main.startColor = new Color(1.0f, 0.42f, 0.12f, 0.96f);
            if (heatMistParticles != null)
            {
                var mEm = heatMistParticles.emission;
                mEm.rateOverTime = 16f;
                if (!heatMistParticles.isPlaying) heatMistParticles.Play();
            }
            if (heatRimLight != null)
            {
                heatRimLight.color = new Color(1.0f, 0.34f, 0.08f);
                heatRimLight.intensity = 1.65f + 0.38f * Mathf.Sin(Time.time * 12f);
            }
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
