using System;
using UnityEngine;

/// <summary>
/// Periodic Solar Flare (Liet Nhat) environmental surge for the mountain forest.
/// Cycle (28s default): 19s Calm -> 3s Telegraph (visual/HUD/audio warning) -> 6s Active (x2.5 exposure).
/// Publishes live state to SolarFlareBannerBridge for ZenithGameplayHUD and modulates directional sun light.
/// </summary>
public sealed class SolarFlareController : MonoBehaviour
{
    public const string ExposureSourceId = "solar_flare";

    [Header("Cycle Timings (seconds)")]
    [SerializeField] private float calmDuration = 19.0f;
    [SerializeField] private float telegraphDuration = 3.0f;
    [SerializeField] private float activeDuration = 6.0f;

    [Header("Solar Intensity")]
    [SerializeField] private float flareExposureMultiplier = 2.5f;
    [SerializeField] private float telegraphLightBoost = 0.35f;
    [SerializeField] private float activeLightBoost = 0.85f;
    [SerializeField] private Color activeLightTint = new Color(1.0f, 0.78f, 0.48f, 1f);
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private bool autoRun = true;

    public SolarFlarePhase CurrentPhase { get; private set; } = SolarFlarePhase.Calm;
    public float PhaseTimeRemaining { get; private set; }
    public float CurrentMultiplier => CurrentPhase == SolarFlarePhase.Active ? flareExposureMultiplier : 1.0f;
    public float TotalCycleDuration => Mathf.Max(0.1f, calmDuration + telegraphDuration + activeDuration);

    public event Action<SolarFlarePhase> OnPhaseChanged;

    private Light targetSun;
    private float baseSunIntensity = 1.6f;
    private Color baseSunColor = Color.white;
    private bool capturedSunBaseline;
    private PlayerSunburnController cachedPlayerSunburn;
    private float playerLookupCooldown;

    private void OnEnable()
    {
        ResolveSunBaseline();
        EnterPhase(SolarFlarePhase.Calm, calmDuration);
    }

    private void OnDisable()
    {
        SolarFlareBannerBridge.Clear(this);
        ClearPlayerMultiplier();
        RestoreSunBaseline();
    }

    public void ConfigureTimings(float calmSec, float telegraphSec, float activeSec, float exposureMul = 2.5f)
    {
        calmDuration = Mathf.Max(0.05f, calmSec);
        telegraphDuration = Mathf.Max(0.05f, telegraphSec);
        activeDuration = Mathf.Max(0.05f, activeSec);
        flareExposureMultiplier = Mathf.Max(1.0f, exposureMul);
        EnterPhase(SolarFlarePhase.Calm, calmDuration);
    }

    public void SetAutoRun(bool enabledAuto)
    {
        autoRun = enabledAuto;
    }

    /// <summary>
    /// Escalation hook triggered by Zone 6 Solar Alignment Ritual (2/3 mirrors locked):
    /// nudges a Calm solar cycle straight into Telegraph so the final mirror unfolds under Solar Flare tension.
    /// </summary>
    public void TriggerEscalationSurge(float telegraphSec = 2.5f)
    {
        if (CurrentPhase == SolarFlarePhase.Calm)
        {
            EnterPhase(SolarFlarePhase.Telegraph, Mathf.Max(0.5f, telegraphSec));
        }
    }

    public void SetSunLight(Light light)
    {
        RestoreSunBaseline();
        sunLightOverride = light;
        capturedSunBaseline = false;
        ResolveSunBaseline();
    }

    private void Update()
    {
        if (!autoRun) return;
        Step(Time.deltaTime);
    }

    /// <summary>
    /// Deterministic simulation tick (callable directly in PlayMode tests).
    /// </summary>
    public void Step(float dt)
    {
        if (dt <= 0f) return;

        float remainingDt = dt;
        while (remainingDt > 0f)
        {
            if (remainingDt < PhaseTimeRemaining)
            {
                PhaseTimeRemaining -= remainingDt;
                remainingDt = 0f;
            }
            else
            {
                remainingDt -= PhaseTimeRemaining;
                AdvancePhase();
            }
        }

        UpdateLighting(dt);
        SyncPlayerMultiplier();
        SolarFlareBannerBridge.Publish(this, CurrentPhase, PhaseTimeRemaining);
    }

    private void AdvancePhase()
    {
        switch (CurrentPhase)
        {
            case SolarFlarePhase.Calm:
                EnterPhase(SolarFlarePhase.Telegraph, telegraphDuration);
                break;
            case SolarFlarePhase.Telegraph:
                EnterPhase(SolarFlarePhase.Active, activeDuration);
                break;
            default:
                EnterPhase(SolarFlarePhase.Calm, calmDuration);
                break;
        }
    }

    private void EnterPhase(SolarFlarePhase next, float duration)
    {
        bool changed = CurrentPhase != next;
        CurrentPhase = next;
        PhaseTimeRemaining = Mathf.Max(0.01f, duration);

        if (changed)
        {
            if (next == SolarFlarePhase.Telegraph)
            {
                UIAudioHooks.PlayScaled(UISound.PauseOpen, 0.28f);
            }
            else if (next == SolarFlarePhase.Active)
            {
                UIAudioHooks.PlayScaled(UISound.Confirm, 0.28f);
            }
            OnPhaseChanged?.Invoke(next);
        }

        SyncPlayerMultiplier();
        SolarFlareBannerBridge.Publish(this, CurrentPhase, PhaseTimeRemaining);
    }

    private void SyncPlayerMultiplier()
    {
        var controllers = FindObjectsByType<PlayerSunburnController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            var sb = controllers[i];
            if (sb == null) continue;
            if (CurrentPhase == SolarFlarePhase.Active)
            {
                sb.SetExternalExposureMultiplier(ExposureSourceId, flareExposureMultiplier);
            }
            else
            {
                sb.ClearExternalExposureMultiplier(ExposureSourceId);
            }
        }
    }

    private void ClearPlayerMultiplier()
    {
        var controllers = FindObjectsByType<PlayerSunburnController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null)
            {
                controllers[i].ClearExternalExposureMultiplier(ExposureSourceId);
            }
        }
    }

    private void ResolveSunBaseline()
    {
        if (capturedSunBaseline && targetSun != null) return;
        targetSun = sunLightOverride != null ? sunLightOverride : RenderSettings.sun;
        if (targetSun == null)
        {
            Light[] all = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].type == LightType.Directional && all[i].enabled)
                {
                    targetSun = all[i];
                    break;
                }
            }
        }

        if (targetSun != null)
        {
            baseSunIntensity = targetSun.intensity;
            baseSunColor = targetSun.color;
            capturedSunBaseline = true;
        }
    }

    private void UpdateLighting(float dt)
    {
        if (!capturedSunBaseline || targetSun == null) ResolveSunBaseline();
        if (targetSun == null) return;

        float targetIntensity = baseSunIntensity;
        Color targetColor = baseSunColor;

        if (CurrentPhase == SolarFlarePhase.Telegraph)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            targetIntensity = baseSunIntensity + telegraphLightBoost * (0.6f + 0.4f * pulse);
            targetColor = Color.Lerp(baseSunColor, activeLightTint, 0.35f);
        }
        else if (CurrentPhase == SolarFlarePhase.Active)
        {
            targetIntensity = baseSunIntensity + activeLightBoost;
            targetColor = Color.Lerp(baseSunColor, activeLightTint, 0.72f);
        }

        float lerpAlpha = 1f - Mathf.Exp(-6f * Mathf.Max(0.01f, dt));
        targetSun.intensity = Mathf.Lerp(targetSun.intensity, targetIntensity, lerpAlpha);
        targetSun.color = Color.Lerp(targetSun.color, targetColor, lerpAlpha);
    }

    private void RestoreSunBaseline()
    {
        if (capturedSunBaseline && targetSun != null)
        {
            targetSun.intensity = baseSunIntensity;
            targetSun.color = baseSunColor;
        }
    }
}
