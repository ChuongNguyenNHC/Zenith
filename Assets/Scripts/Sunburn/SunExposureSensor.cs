using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Evaluates whether the player stands in direct sunlight or real shadow by casting a single ray
/// from chest height opposite the active Directional Light's forward vector every 0.10s.
/// Matches real-time URP directional shadows 1:1 (including moving canopies & rotating sundial blades)
/// while cleanly ignoring the player's own colliders and trigger volumes.
/// </summary>
public sealed class SunExposureSensor : MonoBehaviour
{
    [Header("Sunlight Raycast")]
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private LayerMask shadeCasterMask = ~0;
    [SerializeField] private float sampleInterval = 0.10f;
    [SerializeField] private float chestOffsetY = 1.20f;
    [SerializeField] private float maxRayDistance = 120f;

    [Header("Optional Local Sun Multiplier")]
    [SerializeField] private float baseExposureMultiplier = 1.0f;

    public bool IsExposedToSun { get; private set; }
    public float CurrentHotspotMultiplier => hotspotMultiplier;
    public Collider LastShadeBlocker { get; private set; }
    public Light ActiveSunLight => ResolveSunLight();
    public Vector3 LastSampleOrigin { get; private set; }
    public Vector3 LastRayDirection { get; private set; }

    public event Action<bool> OnExposureChanged;

    private Light cachedSunLight;
    private float sampleTimer;
    private float hotspotMultiplier = 1f;
    private readonly HashSet<object> shadeOverrideTokens = new HashSet<object>();
    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    private bool hasSampledOnce;

    public void SetSunLight(Light light)
    {
        sunLightOverride = light;
        cachedSunLight = light;
        EvaluateImmediate();
    }

    public void SetShadeCasterMask(LayerMask mask)
    {
        shadeCasterMask = mask;
    }

    public void SetHotspotMultiplier(float multiplier)
    {
        hotspotMultiplier = Mathf.Max(0f, multiplier);
    }

    public void RegisterShadeOverride(object token)
    {
        if (token == null) return;
        shadeOverrideTokens.Add(token);
        EvaluateImmediate();
    }

    public void UnregisterShadeOverride(object token)
    {
        if (token == null) return;
        shadeOverrideTokens.Remove(token);
        EvaluateImmediate();
    }

    private void OnEnable()
    {
        sampleTimer = 0f;
        EvaluateImmediate();
    }

    private void Update()
    {
        sampleTimer -= Time.deltaTime;
        if (sampleTimer <= 0f)
        {
            sampleTimer = Mathf.Max(0.02f, sampleInterval);
            EvaluateImmediate();
        }
    }

    /// <summary>
    /// Synchronously samples sun exposure right now (useful on spawn, teleport, or PlayMode tests).
    /// </summary>
    public bool EvaluateImmediate()
    {
        bool previous = IsExposedToSun;
        LastShadeBlocker = null;

        if (shadeOverrideTokens.Count > 0)
        {
            SetExposed(false, previous);
            return false;
        }

        Light sun = ResolveSunLight();
        if (sun == null || !sun.enabled || !sun.gameObject.activeInHierarchy)
        {
            SetExposed(false, previous);
            return false;
        }

        // Light shines along sun.transform.forward, so rays toward the sun travel along -sun.transform.forward.
        Vector3 toSun = -sun.transform.forward;
        if (toSun.sqrMagnitude < 0.0001f || toSun.y <= 0.02f)
        {
            // Sun is below horizon -> no direct overhead exposure.
            SetExposed(false, previous);
            return false;
        }

        toSun.Normalize();
        Vector3 origin = transform.position + Vector3.up * chestOffsetY;
        LastSampleOrigin = origin;
        LastRayDirection = toSun;

        int hitCount = Physics.RaycastNonAlloc(
            origin,
            toSun,
            hitBuffer,
            maxRayDistance,
            shadeCasterMask,
            QueryTriggerInteraction.Ignore);

        Collider closestBlocker = null;
        float closestDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (hitBuffer[i].distance < closestDist)
            {
                closestDist = hitBuffer[i].distance;
                closestBlocker = col;
            }
        }

        LastShadeBlocker = closestBlocker;
        bool exposed = closestBlocker == null && baseExposureMultiplier > 0f;
        SetExposed(exposed, previous);
        return exposed;
    }

    private void SetExposed(bool exposed, bool previous)
    {
        IsExposedToSun = exposed;
        if (!hasSampledOnce || exposed != previous)
        {
            hasSampledOnce = true;
            OnExposureChanged?.Invoke(exposed);
        }
    }

    private Light ResolveSunLight()
    {
        if (sunLightOverride != null) return sunLightOverride;
        if (cachedSunLight != null && cachedSunLight.type == LightType.Directional && cachedSunLight.gameObject.activeInHierarchy)
        {
            return cachedSunLight;
        }

        if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
        {
            cachedSunLight = RenderSettings.sun;
            return cachedSunLight;
        }

        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        float bestIntensity = -1f;
        Light best = null;
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l != null && l.type == LightType.Directional && l.enabled && l.intensity > bestIntensity)
            {
                bestIntensity = l.intensity;
                best = l;
            }
        }

        cachedSunLight = best;
        return cachedSunLight;
    }
}
